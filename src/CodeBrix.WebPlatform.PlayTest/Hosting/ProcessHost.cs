using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Internal;

namespace CodeBrix.WebPlatform.PlayTest.Hosting;

/// <summary>
/// The separate-program mode: the backend runs as a program of its own, started here on an address given to it, and
/// stopped at disposal with every process it started. Its process tree is recorded while it runs (a
/// <c>dotnet run</c> starts the backend as a child, which outlives a killed parent), and only recorded processes are
/// killed, each identified by its id AND start time (<see cref="ProcessTable"/>).
/// </summary>
internal sealed class ProcessHost : IApplicationHost
{
    private const int TailLines = 60;
    private static readonly TimeSpan GracePeriod = TimeSpan.FromSeconds(5);
    private const int TailLinesInMessages = 20;

    private static readonly object LiveGate = new object();
    private static readonly HashSet<ProcessHost> Live = new HashSet<ProcessHost>();
    private static bool exitHookInstalled;

    private readonly object gate = new object();
    private readonly Queue<string> tail = new Queue<string>();
    private readonly Dictionary<int, ProcessIdentity> recorded = new Dictionary<int, ProcessIdentity>();
    private readonly CancellationTokenSource recorderStop = new CancellationTokenSource();
    private readonly ProcessTable table = ProcessTable.Current;
    private readonly PlayTestProcessStartInfo startInfo;
    private Process process;
    private Task recorderTask;
    private Task stopTask;

    private ProcessHost(PlayTestProcessStartInfo startInfo, Uri baseAddress, string environmentName)
    {
        this.startInfo = startInfo;
        BaseAddress = baseAddress;
        EnvironmentName = environmentName;
        Description = "the backend program " + Path.GetFileName(startInfo.FileName ?? "") + " (" + startInfo + ")";
    }

    /// <inheritdoc/>
    public PlayTestHostingMode Mode => PlayTestHostingMode.SeparateProcess;

    /// <inheritdoc/>
    public Uri BaseAddress { get; }

    /// <inheritdoc/>
    public string EnvironmentName { get; }

    /// <inheritdoc/>
    public IServiceProvider Services => null;

    /// <inheritdoc/>
    public string Description { get; }

    /// <summary>The program's process (the root of the recorded tree).</summary>
    public ProcessIdentity MainProcess { get; private set; }

    /// <summary>Every process of the program recorded so far.</summary>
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

    /// <summary>The last lines the program wrote (stdout and stderr together).</summary>
    public IReadOnlyList<string> OutputTail
    {
        get
        {
            lock (tail)
            {
                return tail.ToArray();
            }
        }
    }

    /// <summary>
    /// Checks the built frontend, starts the program on its address and waits until the address answers.
    /// </summary>
    /// <param name="startInfo">How to start it (a private copy is not needed: it is read here only).</param>
    /// <param name="options">The application's options.</param>
    /// <param name="environmentName">The hosting environment.</param>
    /// <returns>The running host.</returns>
    /// <exception cref="PlayTestException">The frontend is not built, the address is taken, or the program did not
    /// start answering; the message carries the program's last output lines.</exception>
    public static async Task<ProcessHost> StartAsync(PlayTestProcessStartInfo startInfo, PlayTestOptions options, string environmentName)
    {
        ArgumentNullException.ThrowIfNull(startInfo);
        if (string.IsNullOrWhiteSpace(startInfo.FileName))
        {
            throw new ArgumentException("PlayTestProcessStartInfo.FileName names no program.", nameof(startInfo));
        }
        float timeout = startInfo.StartTimeout ?? PlayTestProcessStartInfo.DefaultStartTimeout;
        if (!float.IsFinite(timeout) || timeout <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(startInfo), "PlayTestProcessStartInfo.StartTimeout must be a positive number of milliseconds.");
        }
        var baseAddress = startInfo.Url != null
            ? HttpProbe.ToBaseAddress(startInfo.Url, nameof(startInfo))
            : HttpProbe.LoopbackAddress(options.Port > 0 ? options.Port.Value : HttpProbe.FreeLoopbackPort());

        if (options.EnsureFrontendBuilt != null)
        {
            await options.EnsureFrontendBuilt().ConfigureAwait(false);
        }
        var host = new ProcessHost(startInfo, baseAddress, environmentName);
        if (startInfo.CheckFrontendBuilt)
        {
            var contentRoot = Path.GetFullPath(startInfo.ContentRoot ?? startInfo.WorkingDirectory ?? Directory.GetCurrentDirectory());
            var problem = BuiltFrontendCheck.FindProblem(contentRoot);
            if (problem != null)
            {
                throw new PlayTestException(BuiltFrontendCheck.RefusalMessage(problem, contentRoot, host.Description));
            }
        }
        if (await HttpProbe.IsListeningAsync(baseAddress).ConfigureAwait(false))
        {
            throw new PlayTestException("Cannot start " + host.Description + " at " + baseAddress + ": another program already listens "
                                        + "there. Choose another address (or leave it unset for a free port), or test the running site with "
                                        + "PlayTestApplication.AttachAsync.");
        }

        try
        {
            host.Start();
            bool answered = await HttpProbe.WaitUntilAnswersAsync(baseAddress, TimeSpan.FromMilliseconds(timeout), () => !host.HasExited)
                .ConfigureAwait(false);
            if (!answered)
            {
                if (host.HasExited)
                {
                    // Let the last output lines arrive before the message is built.
                    host.process.WaitForExit(2000);
                    throw new PlayTestException(host.FailureMessage("exited with code " + host.process.ExitCode.ToString(CultureInfo.InvariantCulture)
                                                                    + " before " + baseAddress + " answered"));
                }
                throw new PlayTestException(host.FailureMessage("did not answer at " + baseAddress + " within "
                                                                + timeout.ToString("0.##", CultureInfo.InvariantCulture) + " ms"));
            }
            host.RecordNow();
            return host;
        }
        catch
        {
            await host.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    /// <summary>True once the program's main process has exited.</summary>
    public bool HasExited
    {
        get
        {
            try
            {
                return process == null || process.HasExited;
            }
            catch (InvalidOperationException)
            {
                return true;
            }
        }
    }

    /// <summary>The recorded processes still running (empty after a clean stop).</summary>
    /// <returns>A line per process.</returns>
    public IReadOnlyList<string> GetLeftovers()
        => RecordedProcesses.Where(table.IsRunning)
            .Select(p => "process " + p.Pid.ToString(CultureInfo.InvariantCulture) + " still runs: " + (table.DescribeCommandLine(p.Pid) ?? "?"))
            .ToList();

    /// <summary>Stops the program and every process it started. Runs once; later calls wait for the first.</summary>
    /// <returns>The work.</returns>
    public ValueTask DisposeAsync()
    {
        lock (gate)
        {
            stopTask ??= Task.Run(Stop);
            return new ValueTask(stopTask);
        }
    }

    private void Start()
    {
        var start = new ProcessStartInfo(startInfo.FileName)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true,
            WorkingDirectory = startInfo.WorkingDirectory ?? "",
        };
        foreach (var argument in startInfo.Arguments)
        {
            start.ArgumentList.Add(argument);
        }
        var url = BaseAddress.GetLeftPart(UriPartial.Authority);
        if (startInfo.PassUrlsArgument)
        {
            start.ArgumentList.Add("--urls");
            start.ArgumentList.Add(url);
        }
        foreach (var pair in startInfo.Environment)
        {
            start.Environment[pair.Key] = pair.Value;
        }
        start.Environment["ASPNETCORE_URLS"] = url;
        if (!startInfo.Environment.ContainsKey("ASPNETCORE_ENVIRONMENT"))
        {
            start.Environment["ASPNETCORE_ENVIRONMENT"] = EnvironmentName;
        }

        process = new Process { StartInfo = start, EnableRaisingEvents = true };
        process.OutputDataReceived += (_, e) => OnOutput(e.Data);
        process.ErrorDataReceived += (_, e) => OnOutput(e.Data);
        RegisterLive(this);
        try
        {
            if (!process.Start())
            {
                throw new PlayTestException(FailureMessage("could not be started"));
            }
        }
        catch (Win32Exception ex)
        {
            throw new PlayTestException(FailureMessage("could not be started: " + ex.Message), ex);
        }
        var identity = table.Identify(process.Id) ?? new ProcessIdentity(process.Id, null);
        MainProcess = identity;
        lock (gate)
        {
            recorded[identity.Pid] = identity;
        }
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        try
        {
            process.StandardInput.Close();
        }
        catch (IOException)
        {
        }
        recorderTask = Task.Run(RecordLoopAsync);
    }

    private void OnOutput(string line)
    {
        if (line == null)
        {
            return;
        }
        lock (tail)
        {
            tail.Enqueue(line);
            while (tail.Count > TailLines)
            {
                tail.Dequeue();
            }
        }
    }

    private string FailureMessage(string what)
    {
        var text = new StringBuilder();
        text.Append("The backend program ").Append(what).Append('.');
        text.AppendLine().Append("Command: ").Append(startInfo);
        if (startInfo.PassUrlsArgument)
        {
            text.Append(" --urls ").Append(BaseAddress.GetLeftPart(UriPartial.Authority));
        }
        text.AppendLine().Append("Working folder: ").Append(Path.GetFullPath(startInfo.WorkingDirectory ?? Directory.GetCurrentDirectory()));
        var lines = OutputTail;
        if (lines.Count == 0)
        {
            text.AppendLine().Append("It wrote no output.");
        }
        else
        {
            text.AppendLine().Append("Last lines of its output:");
            foreach (var line in lines.Skip(Math.Max(0, lines.Count - TailLinesInMessages)))
            {
                text.AppendLine().Append("  ").Append(line);
            }
        }
        return text.ToString();
    }

    private async Task RecordLoopAsync()
    {
        var token = recorderStop.Token;
        while (!token.IsCancellationRequested)
        {
            RecordNow();
            try
            {
                await Task.Delay(500, token).ConfigureAwait(false);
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
            var found = table.FindRelated(MainProcess, null);
            lock (gate)
            {
                foreach (var identity in found)
                {
                    recorded[identity.Pid] = identity;
                }
            }
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
        {
            // A process that went away while it was read: the next round records the rest.
        }
    }

    private async Task Stop()
    {
        try
        {
            recorderStop.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }
        if (recorderTask != null)
        {
            await recorderTask.ConfigureAwait(false);
        }
        // First as a service manager stops a server: SIGTERM, so ASP.NET Core shuts down in order and the runtime
        // removes its own files; whatever still runs after the grace period is killed.
        RecordNow();
        if (RequestStop())
        {
            var graceDeadline = DateTime.UtcNow + GracePeriod;
            while (DateTime.UtcNow < graceDeadline && RecordedProcesses.Any(table.IsRunning))
            {
                await Task.Delay(50).ConfigureAwait(false);
            }
        }
        KillAll();
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(10);
        while (DateTime.UtcNow < deadline && RecordedProcesses.Any(table.IsRunning))
        {
            await Task.Delay(50).ConfigureAwait(false);
        }
        if (process != null)
        {
            try
            {
                process.WaitForExit(2000);
            }
            catch (InvalidOperationException)
            {
            }
            process.Dispose();
        }
        recorderStop.Dispose();
        UnregisterLive(this);
    }

    /// <summary>
    /// Asks every recorded process that still runs to stop (SIGTERM, deepest first), on Linux and macOS. Windows has
    /// no such request for a console program: there the processes are killed at once.
    /// </summary>
    /// <returns>True when a request was sent.</returns>
    private bool RequestStop()
    {
        if (!OperatingSystem.IsLinux() && !OperatingSystem.IsMacOS())
        {
            return false;
        }
        bool sent = false;
        foreach (var identity in RecordedProcesses.Reverse())
        {
            // Checked right before the signal, so a process id reused by another program is never signalled.
            if (table.IsRunning(identity) && NativeMethods.kill(identity.Pid, NativeMethods.SignalTerminate) == 0)
            {
                sent = true;
            }
        }
        return sent;
    }

    /// <summary>Kills the program's tree: the root with its current descendants, then every recorded process still running.</summary>
    private void KillAll()
    {
        RecordNow();
        if (process != null && table.IsRunning(MainProcess))
        {
            try
            {
                process.Kill(entireProcessTree: true);
            }
            catch (Exception ex) when (ex is InvalidOperationException || ex is Win32Exception || ex is NotSupportedException)
            {
                // Exited meanwhile.
            }
        }
        foreach (var identity in RecordedProcesses)
        {
            table.TryKill(identity);
        }
    }

    private static void RegisterLive(ProcessHost host)
    {
        lock (LiveGate)
        {
            if (!exitHookInstalled)
            {
                // A test process that ends without disposing the application still stops the programs it started.
                AppDomain.CurrentDomain.ProcessExit += (_, _) => KillAllLive();
                Console.CancelKeyPress += (_, _) => KillAllLive();
                exitHookInstalled = true;
            }
            Live.Add(host);
        }
    }

    private static void UnregisterLive(ProcessHost host)
    {
        lock (LiveGate)
        {
            Live.Remove(host);
        }
    }

    private static void KillAllLive()
    {
        ProcessHost[] all;
        lock (LiveGate)
        {
            all = Live.ToArray();
            Live.Clear();
        }
        foreach (var host in all)
        {
            try
            {
                host.KillAll();
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                // Best effort at exit.
            }
        }
    }

    /// <summary>The one system call of the launch layer: sending a signal to a process (Linux and macOS).</summary>
    private static class NativeMethods
    {
        /// <summary>SIGTERM: the request to stop.</summary>
        public const int SignalTerminate = 15;

        /// <summary>The C library's <c>kill</c>.</summary>
        /// <param name="pid">The process.</param>
        /// <param name="signal">The signal.</param>
        /// <returns>0 when sent.</returns>
        [DllImport("libc", SetLastError = true)]
        public static extern int kill(int pid, int signal);
    }
}
