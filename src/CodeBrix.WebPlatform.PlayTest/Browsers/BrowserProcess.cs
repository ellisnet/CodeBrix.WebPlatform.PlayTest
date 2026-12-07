using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Internal;

namespace CodeBrix.WebPlatform.PlayTest.Browsers;

/// <summary>What a teardown did and what (if anything) it could not remove.</summary>
internal sealed class BrowserTeardownReport
{
    /// <summary>Creates the report.</summary>
    public BrowserTeardownReport(IReadOnlyList<string> steps, IReadOnlyList<string> leftovers)
    {
        Steps = steps;
        Leftovers = leftovers;
    }

    /// <summary>The steps taken, in order.</summary>
    public IReadOnlyList<string> Steps { get; }

    /// <summary>Anything of the launch still present afterwards (empty when clean).</summary>
    public IReadOnlyList<string> Leftovers { get; }

    /// <summary>True when nothing of the launch remains.</summary>
    public bool IsClean => Leftovers.Count == 0;

    /// <inheritdoc/>
    public override string ToString() => string.Join("; ", Steps) + (IsClean ? "" : " | LEFT: " + string.Join("; ", Leftovers));
}

/// <summary>
/// One launched browser process, from start to a clean end (the proven recipes of phase 1).
/// <para>
/// Start: a fresh <see cref="LaunchFolder"/> with its ownership marker; Firefox's preferences written
/// into the profile; the REAL binary started with the proven flags; stderr kept (last lines) for
/// failure messages; the automation address read from the profile (<c>DevToolsActivePort</c> /
/// <c>WebDriverBiDiServer.json</c>, the stderr line as a fallback) within the launch timeout.
/// </para>
/// <para>
/// While it runs, every process of the launch is RECORDED by id and start time (descendants, and
/// anything whose command line names the launch folder, such as Chromium's crashpad handlers that are
/// re-parented to PID 1 at once), and the marker is kept current.
/// </para>
/// <para>
/// Teardown (<see cref="TeardownAsync"/>, also run by <see cref="DisposeAsync"/>): graceful close
/// through the protocol first, then kill only recorded processes whose id AND start time still match,
/// then remove the Chromium singleton folder THIS launch created, then delete the launch folder. The
/// same, synchronously and without the protocol, from the exit hooks (<see cref="EmergencyTeardown"/>).
/// </para>
/// </summary>
internal sealed class BrowserProcess : IAsyncDisposable
{
    private const int StderrKeep = 200;
    private static readonly Regex ChromiumListening = new Regex(@"DevTools listening on (ws://\S+)", RegexOptions.CultureInvariant);
    private static readonly Regex FirefoxListening = new Regex(@"WebDriver BiDi listening on (ws://\S+)", RegexOptions.CultureInvariant);

    private readonly object gate = new object();
    private readonly Dictionary<int, ProcessIdentity> recorded = new Dictionary<int, ProcessIdentity>();
    private readonly Queue<string> stderrTail = new Queue<string>();
    private readonly CancellationTokenSource recorderStop = new CancellationTokenSource();
    private readonly TaskCompletionSource<int> exited = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly Stopwatch launchClock = new Stopwatch();
    private readonly ProcessTable table = ProcessTable.Current;
    private Process process;
    private Task recorderTask = Task.CompletedTask;
    private Task<BrowserTeardownReport> teardownTask;
    private volatile bool tearingDown;
    private string stderrEndpoint;
    private string singletonCookie;
    private IReadOnlyCollection<string> lockFilesBefore = Array.Empty<string>();
    private readonly List<string> ownedLockFiles = new List<string>();

    private BrowserProcess(BrowserInstallation installation, BrowserLaunchOptions options, LaunchFolder folder)
    {
        Installation = installation;
        Options = options;
        Folder = folder;
    }

    /// <summary>The browser.</summary>
    public Browser Browser => Installation.Browser;

    /// <summary>The installation launched.</summary>
    public BrowserInstallation Installation { get; }

    /// <summary>The launch options.</summary>
    public BrowserLaunchOptions Options { get; }

    /// <summary>The launch's own temporary folder.</summary>
    public LaunchFolder Folder { get; }

    /// <summary>The command-line arguments used.</summary>
    public IReadOnlyList<string> Arguments { get; private set; } = Array.Empty<string>();

    /// <summary>The main process (the one PlayTest started).</summary>
    public ProcessIdentity MainProcess { get; private set; }

    /// <summary>The automation endpoint (Chromium browser endpoint, or BiDi <c>/session</c>).</summary>
    public Uri Endpoint { get; private set; }

    /// <summary>Firefox's multi-instance lock files that did not exist before this launch.</summary>
    public IReadOnlyList<string> OwnedTempFiles
    {
        get
        {
            lock (gate)
            {
                return ownedLockFiles.ToArray();
            }
        }
    }

    /// <summary>Chromium's process-singleton folder of this launch, once known.</summary>
    public string SingletonDirectory { get; private set; }

    /// <summary>"Chrome 158.0.8127.88".</summary>
    public string Label => Installation.DisplayName;

    /// <summary>When the launch started.</summary>
    public DateTimeOffset StartedUtc { get; private set; }

    /// <summary>The time left of <see cref="BrowserLaunchOptions.LaunchTimeout"/>.</summary>
    public TimeSpan RemainingLaunchTime
    {
        get
        {
            var left = Options.LaunchTimeout - launchClock.Elapsed;
            return left > TimeSpan.Zero ? left : TimeSpan.Zero;
        }
    }

    /// <summary>True once the main process has exited.</summary>
    public bool HasExited => exited.Task.IsCompleted;

    /// <summary>
    /// True when the operating system says the main process is gone, whether or not .NET has raised its exit
    /// event yet. The event arrives on the thread pool, and a saturated pool - the whole suite running in
    /// parallel - delays it, so a caller that must know NOW asks the system instead of waiting for the event.
    /// </summary>
    public bool MainProcessGone => HasExited || (MainProcess.Pid != 0 && !table.IsRunning(MainProcess));

    /// <summary>Completes with the exit code when the main process exits.</summary>
    public Task<int> Exited => exited.Task;

    /// <summary>True once a teardown has begun (an exit is then expected).</summary>
    public bool IsTearingDown => tearingDown;

    /// <summary>
    /// Called (on a pool thread) when the main process exits while no teardown is running: the browser
    /// crashed or was killed. The back end uses it to fail every pending protocol call at once.
    /// </summary>
    public Action<BrowserProcess, int> UnexpectedExit { get; set; }

    /// <summary>The report of the teardown, once it has run.</summary>
    public BrowserTeardownReport TeardownReport { get; private set; }

    /// <summary>Every process recorded for this launch.</summary>
    public IReadOnlyList<ProcessIdentity> RecordedProcesses
    {
        get
        {
            lock (gate)
            {
                return recorded.Values.ToArray();
            }
        }
    }

    /// <summary>Starts a browser and waits for its automation endpoint.</summary>
    /// <param name="installation">The browser to start.</param>
    /// <param name="options">The options.</param>
    /// <param name="cancellationToken">Cancels the launch (everything started is torn down).</param>
    /// <returns>The running browser.</returns>
    /// <exception cref="PlayTestException">The browser could not be started; the message carries its last error output.</exception>
    public static async Task<BrowserProcess> StartAsync(BrowserInstallation installation, BrowserLaunchOptions options, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(installation);
        options ??= new BrowserLaunchOptions();
        var root = options.TemporaryRoot ?? LaunchFolder.DefaultRoot;
        LeftoverSweeper.EnsureSwept(root);
        var folder = LaunchFolder.Create(installation.Browser, root, installation.ExecutablePath);
        var browser = new BrowserProcess(installation, options, folder);
        try
        {
            browser.Start();
            await browser.DiscoverEndpointAsync(cancellationToken).ConfigureAwait(false);
            // By now the helper processes (zygotes, GPU, network, crashpad / Firefox's forkserver) exist: record
            // them at once, so the marker is complete even if the test process is killed right after the launch.
            browser.RecordNow();
            return browser;
        }
        catch (Exception ex)
        {
            await browser.DisposeAsync().ConfigureAwait(false);
            if (ex is OperationCanceledException && cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            if (ex is PlayTestException)
            {
                throw;
            }
            throw new PlayTestException(browser.FailureMessage("could not be started: " + ex.Message), ex);
        }
    }

    /// <summary>The last lines the browser wrote to stderr / stdout.</summary>
    /// <param name="maxLines">How many.</param>
    /// <returns>The lines.</returns>
    public IReadOnlyList<string> GetErrorOutputTail(int maxLines = 20)
    {
        lock (stderrTail)
        {
            return stderrTail.Skip(Math.Max(0, stderrTail.Count - maxLines)).ToArray();
        }
    }

    /// <summary>A failure message: what happened, the executable, the arguments, the last error output.</summary>
    /// <param name="what">What happened, after the browser's name ("could not be started: ...").</param>
    /// <returns>The message.</returns>
    public string FailureMessage(string what)
    {
        var text = new StringBuilder();
        text.Append(Label).Append(' ').Append(what.TrimEnd('.')).Append('.');
        text.AppendLine().Append("Executable: ").Append(Installation.ExecutablePath);
        text.AppendLine().Append("Arguments: ").Append(string.Join(" ", Arguments));
        var tail = GetErrorOutputTail(15);
        if (tail.Count > 0)
        {
            text.AppendLine().Append("Last lines of its error output:");
            foreach (var line in tail)
            {
                text.AppendLine().Append("  ").Append(line);
            }
        }
        return text.ToString();
    }

    /// <summary>
    /// Ends the launch: <paramref name="gracefulClose"/> first (the protocol's browser close, given
    /// the close timeout), then the recorded processes, the singleton folder, the launch folder. Runs
    /// once; later calls return the same report.
    /// </summary>
    /// <param name="gracefulClose">The protocol close, or null to go straight to killing.</param>
    /// <returns>The report.</returns>
    public Task<BrowserTeardownReport> TeardownAsync(Func<TimeSpan, Task> gracefulClose)
    {
        lock (gate)
        {
            if (teardownTask == null)
            {
                tearingDown = true;
                teardownTask = TeardownCoreAsync(gracefulClose);
            }
            return teardownTask;
        }
    }

    /// <summary>Tears down without a graceful close.</summary>
    /// <returns>The work.</returns>
    public async ValueTask DisposeAsync() => await TeardownAsync(null).ConfigureAwait(false);

    /// <summary>
    /// The exit-hook teardown: synchronous, no protocol; kills the recorded processes and removes the
    /// folders. Safe to run alongside a normal teardown.
    /// </summary>
    /// <param name="reason">Why (for the report).</param>
    public void EmergencyTeardown(string reason)
    {
        tearingDown = true;
        try
        {
            recorderStop.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }
        var steps = new List<string> { "emergency teardown: " + reason };
        RecordNow();
        KillSurvivors(steps, TimeSpan.FromSeconds(2));
        RemoveFolders(steps);
        TeardownReport ??= new BrowserTeardownReport(steps, GetLeftovers());
        ShutdownHooks.Unregister(this);
    }

    /// <summary>Everything of this launch still present: running recorded processes, processes naming the launch folder, the folders.</summary>
    /// <returns>Empty when nothing remains.</returns>
    public IReadOnlyList<string> GetLeftovers()
    {
        var leftovers = new List<string>();
        var known = new HashSet<int>();
        foreach (var identity in RecordedProcesses)
        {
            if (table.IsRunning(identity))
            {
                known.Add(identity.Pid);
                leftovers.Add("process " + identity.Pid + " still runs: " + (table.DescribeCommandLine(identity.Pid) ?? "?"));
            }
        }
        foreach (var identity in table.FindRelated(MainProcess, Folder.FullPath))
        {
            if (known.Add(identity.Pid))
            {
                leftovers.Add("process " + identity.Pid + " still runs: " + (table.DescribeCommandLine(identity.Pid) ?? "?"));
            }
        }
        if (Directory.Exists(Folder.FullPath))
        {
            leftovers.Add("launch folder remains: " + Folder.FullPath);
        }
        if (SingletonDirectory != null && Directory.Exists(SingletonDirectory))
        {
            leftovers.Add("browser temporary folder remains: " + SingletonDirectory);
        }
        string[] owned;
        lock (gate)
        {
            owned = ownedLockFiles.ToArray();
        }
        foreach (var path in owned)
        {
            if (File.Exists(path) && !table.IsFileOpen(path))
            {
                leftovers.Add("browser temporary file remains: " + path);
            }
        }
        return leftovers;
    }

    // ------------------------------------------------------------------ start

    private void Start()
    {
        StartedUtc = DateTimeOffset.UtcNow;
        launchClock.Start();
        List<string> arguments;
        if (Browser == Browser.Firefox)
        {
            File.WriteAllText(Path.Combine(Folder.ProfileDirectory, "user.js"), FirefoxProfile.BuildUserJs(Options, Folder.DownloadDirectory));
            arguments = FirefoxProfile.BuildArguments(Options, Folder.ProfileDirectory);
        }
        else
        {
            arguments = ChromiumArguments.Build(Options, Folder.ProfileDirectory, Browser);
        }
        Arguments = arguments;

        var start = new ProcessStartInfo(Installation.ExecutablePath)
        {
            UseShellExecute = false,
            RedirectStandardError = true,
            RedirectStandardOutput = true,
            RedirectStandardInput = true,
            WorkingDirectory = Folder.FullPath,
        };
        foreach (var argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }
        if (Browser == Browser.Firefox)
        {
            start.Environment["MOZ_CRASHREPORTER_DISABLE"] = "1";
            lockFilesBefore = FirefoxLockFiles.Snapshot();
        }
        foreach (var pair in Options.Environment)
        {
            start.Environment[pair.Key] = pair.Value;
        }

        process = new Process { StartInfo = start, EnableRaisingEvents = true };
        process.ErrorDataReceived += (_, e) => OnOutput(e.Data, null);
        process.OutputDataReceived += (_, e) => OnOutput(e.Data, "[stdout] ");
        process.Exited += OnExited;
        ShutdownHooks.Register(this);
        if (!process.Start())
        {
            throw new PlayTestException(FailureMessage("could not be started (the process did not start)"));
        }
        var identity = table.Identify(process.Id) ?? new ProcessIdentity(process.Id, null);
        MainProcess = identity;
        Record(new[] { identity });
        process.BeginErrorReadLine();
        process.BeginOutputReadLine();
        try
        {
            process.StandardInput.Close();
        }
        catch (IOException)
        {
        }
        recorderTask = Task.Run(RecordLoopAsync);
    }

    private async Task DiscoverEndpointAsync(CancellationToken cancellationToken)
    {
        bool chromium = Browser != Browser.Firefox;
        var portFile = Path.Combine(Folder.ProfileDirectory, chromium ? "DevToolsActivePort" : "WebDriverBiDiServer.json");
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var endpoint = chromium ? ReadDevToolsActivePort(portFile) : ReadBiDiServerFile(portFile);
            if (endpoint == null && stderrEndpoint != null)
            {
                endpoint = chromium ? stderrEndpoint : stderrEndpoint.TrimEnd('/') + "/session";
            }
            if (endpoint != null)
            {
                Endpoint = new Uri(endpoint);
                break;
            }
            if (HasExited)
            {
                // Let the last stderr lines arrive before the message is built.
                await Task.Delay(100, CancellationToken.None).ConfigureAwait(false);
                throw new PlayTestException(FailureMessage("exited with code " + exited.Task.Result.ToString(CultureInfo.InvariantCulture) + " before it opened its automation endpoint"));
            }
            if (RemainingLaunchTime == TimeSpan.Zero)
            {
                throw new PlayTestException(FailureMessage("did not open its automation endpoint within " + Options.LaunchTimeout.TotalSeconds.ToString(CultureInfo.InvariantCulture) + " s"));
            }
            await Task.Delay(25, cancellationToken).ConfigureAwait(false);
        }
        if (chromium)
        {
            CaptureSingleton();
        }
        else
        {
            CaptureLockFiles();
        }
    }

    private void CaptureLockFiles()
    {
        var created = FirefoxLockFiles.CreatedSince(lockFilesBefore);
        if (created.Count == 0)
        {
            return;
        }
        string[] snapshot;
        lock (gate)
        {
            foreach (var path in created)
            {
                if (!ownedLockFiles.Contains(path))
                {
                    ownedLockFiles.Add(path);
                }
            }
            snapshot = ownedLockFiles.ToArray();
        }
        Folder.UpdateMarker(m => m.TempFiles = snapshot.ToList());
    }

    private void CaptureSingleton()
    {
        var (directory, cookie) = ChromiumSingleton.Read(Folder.ProfileDirectory);
        if (directory != null && SingletonDirectory == null)
        {
            SingletonDirectory = directory;
            Folder.UpdateMarker(m =>
            {
                m.SingletonDirectory = directory;
                m.SingletonCookie = cookie;
            });
            lock (gate)
            {
                singletonCookie = cookie;
            }
        }
    }

    private static string ReadDevToolsActivePort(string path)
    {
        try
        {
            if (!File.Exists(path))
            {
                return null;
            }
            var lines = File.ReadAllLines(path);
            if (lines.Length >= 2 && int.TryParse(lines[0], NumberStyles.None, CultureInfo.InvariantCulture, out var port) && port > 0 && lines[1].StartsWith('/'))
            {
                return "ws://127.0.0.1:" + port.ToString(CultureInfo.InvariantCulture) + lines[1].Trim();
            }
        }
        catch (IOException)
        {
            // Being written; try again.
        }
        return null;
    }

    private static string ReadBiDiServerFile(string path)
    {
        try
        {
            if (!File.Exists(path))
            {
                return null;
            }
            using var document = JsonDocument.Parse(File.ReadAllText(path));
            var host = document.RootElement.GetProperty("ws_host").GetString();
            var port = document.RootElement.GetProperty("ws_port").GetInt32();
            if (string.IsNullOrEmpty(host) || port <= 0)
            {
                return null;
            }
            if (host.Contains(':', StringComparison.Ordinal) && !host.StartsWith('['))
            {
                host = "[" + host + "]";
            }
            return "ws://" + host + ":" + port.ToString(CultureInfo.InvariantCulture) + "/session";
        }
        catch (Exception ex) when (ex is IOException || ex is JsonException || ex is KeyNotFoundException || ex is InvalidOperationException)
        {
            // Being written; try again.
            return null;
        }
    }

    private void OnOutput(string line, string prefix)
    {
        if (line == null)
        {
            return;
        }
        lock (stderrTail)
        {
            stderrTail.Enqueue(prefix == null ? line : prefix + line);
            while (stderrTail.Count > StderrKeep)
            {
                stderrTail.Dequeue();
            }
        }
        if (stderrEndpoint == null)
        {
            var match = (Browser == Browser.Firefox ? FirefoxListening : ChromiumListening).Match(line);
            if (match.Success)
            {
                stderrEndpoint = match.Groups[1].Value;
            }
        }
    }

    private void OnExited(object sender, EventArgs e)
    {
        int code;
        try
        {
            code = process.ExitCode;
        }
        catch (InvalidOperationException)
        {
            code = -1;
        }
        exited.TrySetResult(code);
        if (!tearingDown)
        {
            var handler = UnexpectedExit;
            if (handler != null)
            {
                try
                {
                    handler(this, code);
                }
                catch (Exception ex) when (ex is not OutOfMemoryException)
                {
                    // A faulty handler must not break the exit notification.
                }
            }
        }
    }

    // ------------------------------------------------------------------ recording

    private async Task RecordLoopAsync()
    {
        var token = recorderStop.Token;
        var clock = Stopwatch.StartNew();
        while (!token.IsCancellationRequested)
        {
            RecordNow();
            try
            {
                // Often while the browser starts its helpers, then calmly.
                await Task.Delay(clock.Elapsed < TimeSpan.FromSeconds(10) ? 250 : 1000, token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    private void RecordNow()
    {
        if (!table.CanFindRelatedProcesses || MainProcess.Pid == 0)
        {
            return;
        }
        try
        {
            Record(table.FindRelated(MainProcess, Folder.FullPath));
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
        {
            // Try again on the next tick.
        }
    }

    private void Record(IEnumerable<ProcessIdentity> identities)
    {
        bool grew = false;
        lock (gate)
        {
            foreach (var identity in identities)
            {
                if (identity.StartToken == null)
                {
                    continue;
                }
                if (!recorded.TryGetValue(identity.Pid, out var existing) || !existing.Equals(identity))
                {
                    // A changed start time under the same id is a different process: keep the newest record.
                    recorded[identity.Pid] = identity;
                    grew = true;
                }
            }
        }
        if (grew)
        {
            var snapshot = RecordedProcesses;
            Folder.UpdateMarker(m => m.Processes = snapshot.Select(p => new MarkerProcess { Pid = p.Pid, Start = p.StartToken }).ToList());
        }
    }

    // ------------------------------------------------------------------ teardown

    private async Task<BrowserTeardownReport> TeardownCoreAsync(Func<TimeSpan, Task> gracefulClose)
    {
        var steps = new List<string>();
        RecordNow();
        bool started = process != null && MainProcess.Pid != 0;
        if (started && gracefulClose != null && !HasExited)
        {
            try
            {
                await gracefulClose(Options.CloseTimeout).WaitAsync(Options.CloseTimeout + TimeSpan.FromSeconds(1)).ConfigureAwait(false);
                steps.Add("closed through the protocol");
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                steps.Add("protocol close failed: " + ex.Message);
            }
            try
            {
                var code = await exited.Task.WaitAsync(TimeSpan.FromSeconds(10)).ConfigureAwait(false);
                steps.Add("main process exited (code " + code.ToString(CultureInfo.InvariantCulture) + ")");
            }
            catch (TimeoutException)
            {
                steps.Add("main process did not exit within 10 s");
            }
        }
        else if (started && HasExited)
        {
            steps.Add("main process had already exited (code " + exited.Task.Result.ToString(CultureInfo.InvariantCulture) + ")");
        }

        RecordNow();
        recorderStop.Cancel();
        try
        {
            await recorderTask.ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
        }

        if (started)
        {
            KillSurvivors(steps, TimeSpan.FromSeconds(5));
            try
            {
                process.WaitForExit(2000);
            }
            catch (InvalidOperationException)
            {
            }
        }
        RemoveFolders(steps);
        try
        {
            process?.Dispose();
        }
        catch (InvalidOperationException)
        {
        }
        ShutdownHooks.Unregister(this);
        var report = new BrowserTeardownReport(steps, GetLeftovers());
        TeardownReport = report;
        return report;
    }

    private void KillSurvivors(List<string> steps, TimeSpan patience)
    {
        var clock = Stopwatch.StartNew();
        var killed = new List<int>();
        // Give children a moment to follow a main process that has just exited.
        while (clock.Elapsed < TimeSpan.FromMilliseconds(1500) && Survivors().Count > 0 && HasExited)
        {
            Thread.Sleep(50);
        }
        while (true)
        {
            var survivors = Survivors();
            if (survivors.Count == 0)
            {
                break;
            }
            if (clock.Elapsed > patience)
            {
                steps.Add("could not end: " + string.Join(", ", survivors.Select(s => s.Pid)));
                break;
            }
            if (table.KillsTreeThroughRootHandle && table.IsRunning(MainProcess))
            {
                // Windows and macOS: .NET walks the tree from our own process handle, which also reaches a
                // child started since the last snapshot. Linux says no to this and kills its recorded set only.
                try
                {
                    process.Kill(entireProcessTree: true);
                }
                catch (Exception ex) when (ex is InvalidOperationException || ex is System.ComponentModel.Win32Exception || ex is NotSupportedException)
                {
                    // Already gone.
                }
            }
            foreach (var survivor in survivors)
            {
                if (table.TryKill(survivor))
                {
                    killed.Add(survivor.Pid);
                }
            }
            Thread.Sleep(100);
        }
        if (killed.Count > 0)
        {
            steps.Add("killed recorded processes: " + string.Join(", ", killed.Distinct()));
        }
        else
        {
            steps.Add("no process left to kill");
        }
    }

    private List<ProcessIdentity> Survivors()
    {
        RecordNow();
        return RecordedProcesses.Where(table.IsRunning).ToList();
    }

    private void RemoveFolders(List<string> steps)
    {
        if (Browser == Browser.Firefox)
        {
            CaptureLockFiles();
            string[] owned;
            lock (gate)
            {
                owned = ownedLockFiles.ToArray();
            }
            foreach (var path in owned)
            {
                steps.Add(FirefoxLockFiles.RemoveIfOrphaned(path, table));
            }
        }
        else
        {
            // The profile's links outlive a killed browser, so the folder can still be identified now.
            CaptureSingleton();
            string cookie;
            lock (gate)
            {
                cookie = singletonCookie;
            }
            ChromiumSingleton.TryRemove(SingletonDirectory, cookie, StartedUtc, out var outcome);
            steps.Add(outcome);
        }
        var error = Folder.Remove();
        steps.Add(error == null ? "launch folder removed" : "launch folder LEFT: " + error);
    }
}
