using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Engine;

namespace CodeBrix.WebPlatform.PlayTest.Evidence;

/// <summary>What the evidence observer knows of one test.</summary>
internal sealed class TestRecord
{
    /// <summary>The runner's unique ID of the test.</summary>
    public string Id { get; init; }

    /// <summary>The test's display name.</summary>
    public string DisplayName { get; init; }

    /// <summary>The test's namespace.</summary>
    public string Namespace { get; init; }

    /// <summary>The test class's name.</summary>
    public string ClassName { get; init; }

    /// <summary>The test method's name.</summary>
    public string Method { get; init; }

    /// <summary>The browser of a browser case, or null.</summary>
    public string Browser { get; init; }

    /// <summary>The row's arguments, as text.</summary>
    public string[] Arguments { get; init; }

    /// <summary>The test's folder, relative to the run's evidence folder, '/'-separated.</summary>
    public string Directory { get; init; }

    /// <summary>When the test started.</summary>
    public DateTimeOffset StartedAt { get; init; }

    /// <summary>When its body started, or null.</summary>
    public DateTimeOffset? BodyStartedAt { get; set; }

    /// <summary>When it finished, or null.</summary>
    public DateTimeOffset? FinishedAt { get; set; }

    /// <summary>passed, failed, skipped, notrun, unknown, or running.</summary>
    public string Outcome { get; set; } = "running";

    /// <summary>The run time in milliseconds, or null.</summary>
    public double? DurationMilliseconds { get; set; }

    /// <summary>The failure messages, or null.</summary>
    public string[] Errors { get; set; }

    /// <summary>Why the test has no screenshots, or null.</summary>
    public string ScreenshotNote { get; set; }

    /// <summary>The folder of the failure artifacts (full path), or null.</summary>
    public string FailureArtifacts { get; set; }

    /// <summary>Captures that could not be made.</summary>
    public List<string> RecordingErrors { get; } = new List<string>();

    /// <summary>The recorded screenshots.</summary>
    public List<RecordedScreenshot> Screenshots { get; } = new List<RecordedScreenshot>();

    /// <summary>True between the start and the end of the body.</summary>
    [JsonIgnore]
    public bool InBody { get; set; }

    /// <summary>The test's scope, once its body started.</summary>
    [JsonIgnore]
    public TestScope Scope { get; set; }

    /// <summary>The number of step screenshots so far.</summary>
    [JsonIgnore]
    public int Steps { get; set; }
}

/// <summary>One recorded screenshot of the index.</summary>
internal sealed class RecordedScreenshot
{
    /// <summary>start, step or final.</summary>
    public string Kind { get; init; }

    /// <summary>The step number (steps only).</summary>
    public int? Step { get; init; }

    /// <summary>The file, relative to the run's folder, '/'-separated.</summary>
    public string Path { get; init; }

    /// <summary>When it was captured.</summary>
    public DateTimeOffset CapturedAt { get; init; }

    /// <summary>The operation it follows ("page.click"), or a description for start and final.</summary>
    public string Operation { get; init; }

    /// <summary>What the operation acted on, or null.</summary>
    public string Target { get; init; }

    /// <summary>The page's number within the test (1 for its first page).</summary>
    public int Page { get; init; }

    /// <summary>The page's address at the capture.</summary>
    public string Url { get; init; }

    /// <summary>The browser.</summary>
    public string Browser { get; init; }

    /// <summary>The viewport width.</summary>
    public int Width { get; init; }

    /// <summary>The viewport height.</summary>
    public int Height { get; init; }

    /// <summary>The page's colour scheme.</summary>
    public string ColorScheme { get; init; }
}

/// <summary>The screenshot recording's index file (screenshot-index.json).</summary>
internal sealed class RecordingIndex
{
    /// <summary>The schema version.</summary>
    public int SchemaVersion { get; init; } = 1;

    /// <summary>The run's id.</summary>
    public string RunId { get; init; }

    /// <summary>running, completed or incomplete.</summary>
    public string Status { get; set; } = "running";

    /// <summary>When the run started.</summary>
    public DateTimeOffset StartedAt { get; init; }

    /// <summary>When the run finished, or null.</summary>
    public DateTimeOffset? FinishedAt { get; set; }

    /// <summary>The test project's root namespace.</summary>
    public string RootNamespace { get; init; }

    /// <summary>The test assembly.</summary>
    public object TestAssembly { get; init; }

    /// <summary>The PlayTest assembly.</summary>
    public object PlayTestAssembly { get; init; }

    /// <summary>The machine.</summary>
    public object System { get; init; }

    /// <summary>The run's resolved preferences, each with its source.</summary>
    public object Preferences { get; init; }

    /// <summary>The tests, in the order they started.</summary>
    public List<TestRecord> Tests { get; } = new List<TestRecord>();
}

/// <summary>
/// The library's own run observer (installed in <see cref="PlayTestRunnerHooks.Observer"/>), fed by the runner
/// adapter: FAILURE ARTIFACTS for every failed test (a screenshot of each open page of the test and a text report with
/// the errors and the event stream of its contexts: actions with their call logs, page lifecycle, console messages,
/// network requests) under <c>TestResults/PlayTest</c>, and, with <c>--screenshotfolder</c>, the SCREENSHOT
/// RECORDING of the whole run (the desktop package's layout and index).
/// </summary>
internal sealed class EvidenceObserver : IPlayTestRunObserver
{
    /// <summary>The folder of the failure artifacts, relative to the working directory.</summary>
    public static readonly string DefaultArtifactsFolder = System.IO.Path.Combine("TestResults", "PlayTest");

    /// <summary>The longest one evidence capture may take.</summary>
    public static readonly TimeSpan CaptureLimit = TimeSpan.FromSeconds(10);

    /// <summary>How many event-stream entries of each context a failure report shows (the most recent).</summary>
    public const int ReportEntries = 300;

    private static readonly JsonSerializerOptions IndexJson = new JsonSerializerOptions
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private static readonly AsyncLocal<int> OperationDepth = new AsyncLocal<int>();

    private readonly object gate = new object();
    private readonly SemaphoreSlim indexWrite = new SemaphoreSlim(1, 1);
    private readonly Dictionary<string, TestRecord> running = new Dictionary<string, TestRecord>(StringComparer.Ordinal);
    private TestPaths paths;
    private RecordingIndex index;
    private string folder;

    /// <summary>The observer the library installs.</summary>
    public static EvidenceObserver Instance { get; } = new EvidenceObserver();

    /// <summary>The folder the failure artifacts go to; null for <see cref="DefaultArtifactsFolder"/> under the working directory.</summary>
    public string ArtifactsRoot { get; set; }

    /// <summary>The folder the run records into, or null when it does not record.</summary>
    public string RecordingFolder => folder;

    /// <inheritdoc/>
    public async Task RunStartingAsync(Assembly testAssembly, PlayTestPreferences preferences)
    {
        string root = TestPaths.RootNamespaceOf(testAssembly);
        lock (gate)
        {
            paths = new TestPaths(root);
        }
        if (preferences?.ScreenshotFolder == null)
        {
            return;
        }
        var target = PlayTestRunnerHooks.ValidateScreenshotFolder(preferences.ScreenshotFolder);
        var run = new RecordingIndex
        {
            RunId = Guid.NewGuid().ToString("N"),
            StartedAt = DateTimeOffset.Now,
            RootNamespace = root,
            TestAssembly = AssemblyInfo(testAssembly),
            PlayTestAssembly = AssemblyInfo(typeof(EvidenceObserver).Assembly),
            System = new
            {
                OperatingSystem = RuntimeInformation.OSDescription,
                OSArchitecture = RuntimeInformation.OSArchitecture.ToString(),
                ProcessArchitecture = RuntimeInformation.ProcessArchitecture.ToString(),
                Runtime = RuntimeInformation.FrameworkDescription,
                Environment.MachineName,
                ProcessId = Environment.ProcessId,
                TimeZone = TimeZoneInfo.Local.Id,
            },
            Preferences = new
            {
                Browser = preferences.Browser + " (" + preferences.BrowserSource + ")",
                Orientation = preferences.Orientation + " (" + preferences.OrientationSource + ")",
                Theme = preferences.Theme + " (" + preferences.ThemeSource + ")",
                Headless = preferences.Headless + " (" + preferences.HeadlessSource + ")",
                Audible = preferences.Audible + " (" + preferences.AudibleSource + ")",
                SlowMo = preferences.SlowMo.ToString(CultureInfo.InvariantCulture) + " (" + preferences.SlowMoSource + ")",
            },
        };
        // Exclusive creation: two test processes can never record into one folder.
        await using (var stream = new FileStream(System.IO.Path.Combine(target, "screenshot-index.json"), FileMode.CreateNew, FileAccess.Write, FileShare.Read))
        {
            await JsonSerializer.SerializeAsync(stream, run, IndexJson).ConfigureAwait(false);
        }
        lock (gate)
        {
            index = run;
            folder = target;
        }
    }

    /// <inheritdoc/>
    public async Task TestStartingAsync(PlayTestCaseInfo test)
    {
        var record = Start(test);
        if (folder != null)
        {
            System.IO.Directory.CreateDirectory(System.IO.Path.Combine(folder, record.Directory.Replace('/', System.IO.Path.DirectorySeparatorChar)));
            lock (gate)
            {
                index?.Tests.Add(record);
            }
            await SaveIndexAsync().ConfigureAwait(false);
        }
    }

    /// <inheritdoc/>
    public async Task TestBodyStartingAsync(PlayTestCaseInfo test)
    {
        var scope = PlayTestRun.CurrentScope;
        TestRecord record;
        lock (gate)
        {
            running.TryGetValue(test.UniqueId, out record);
        }
        record ??= Start(test);
        record.BodyStartedAt = DateTimeOffset.Now;
        if (scope == null)
        {
            return;
        }
        record.Scope = scope;
        scope.Record = record;
        // Contexts a fixture or the test's set-up made since the test started belong to it.
        TestScopes.ClaimMadeSince(scope, record.StartedAt);
        record.InBody = true;
        if (folder != null)
        {
            foreach (var page in scope.OpenPages())
            {
                await CaptureAsync(record, page, "start", "Test start", null).ConfigureAwait(false);
            }
        }
    }

    /// <inheritdoc/>
    public async Task<string> TestBodyFinishedAsync(PlayTestCaseInfo test, string outcome, string[] errorMessages)
    {
        TestRecord record;
        lock (gate)
        {
            running.TryGetValue(test.UniqueId, out record);
        }
        if (record == null)
        {
            return null;
        }
        record.InBody = false;
        var scope = record.Scope;
        var pages = scope?.OpenPages() ?? Array.Empty<PageImpl>();
        if (folder != null)
        {
            foreach (var page in pages)
            {
                await CaptureAsync(record, page, "final", "Test final state", null).ConfigureAwait(false);
            }
        }
        string artifacts = null;
        // A test that never had a context of PlayTest's (a test of something else) gets no artifacts: nothing to show.
        if (string.Equals(outcome, "failed", StringComparison.OrdinalIgnoreCase) && scope != null && scope.OpenContexts().Count > 0)
        {
            artifacts = await WriteFailureArtifactsAsync(record, scope, pages, errorMessages).ConfigureAwait(false);
            record.FailureArtifacts = artifacts;
        }
        if (scope != null && ReferenceEquals(scope.Record, record))
        {
            scope.Record = null;
        }
        return artifacts;
    }

    /// <inheritdoc/>
    public async Task TestFinishedAsync(PlayTestCaseInfo test, string outcome, string[] errorMessages)
    {
        TestRecord record;
        lock (gate)
        {
            running.TryGetValue(test.UniqueId, out record);
            running.Remove(test.UniqueId);
        }
        if (record == null)
        {
            return;
        }
        var finished = DateTimeOffset.Now;
        record.Outcome = outcome;
        record.Errors = errorMessages != null && errorMessages.Length > 0 ? errorMessages : null;
        record.FinishedAt = finished;
        record.DurationMilliseconds = (finished - record.StartedAt).TotalMilliseconds;
        if (folder != null)
        {
            if (record.Screenshots.Count == 0)
            {
                record.ScreenshotNote = record.BodyStartedAt == null
                    ? "Test body did not run (for example, skipped or its set-up failed)."
                    : "The test had no open page of PlayTest's during its body.";
            }
            await SaveIndexAsync().ConfigureAwait(false);
        }
    }

    /// <inheritdoc/>
    public async Task RunFinishedAsync()
    {
        if (folder == null)
        {
            return;
        }
        lock (gate)
        {
            if (index != null)
            {
                index.Status = running.Count == 0 ? "completed" : "incomplete";
                index.FinishedAt = DateTimeOffset.Now;
            }
        }
        await SaveIndexAsync().ConfigureAwait(false);
        lock (gate)
        {
            index = null;
            folder = null;
        }
    }

    /// <summary>
    /// Called by every public page operation before it runs: marks it in the asynchronous flow (so nested operations
    /// are not counted twice) and lets the current test claim the page's context.
    /// </summary>
    /// <param name="page">The page.</param>
    /// <returns>True for an outermost operation.</returns>
    internal static bool OperationStarting(PageImpl page)
    {
        int depth = OperationDepth.Value;
        OperationDepth.Value = depth + 1;
        if (depth == 0)
        {
            TestScopes.Claim(page.ContextImpl);
        }
        return depth == 0;
    }

    /// <summary>After an outermost page operation: one recorded screenshot of the page, when the run records.</summary>
    /// <param name="page">The page.</param>
    /// <param name="operation">The operation ("page.click").</param>
    /// <param name="target">What it acted on, or null.</param>
    /// <returns>The work (it never fails).</returns>
    internal static Task OperationFinishedAsync(PageImpl page, string operation, string target)
    {
        var observer = PlayTestRunnerHooks.Observer as EvidenceObserver;
        var record = PlayTestRun.CurrentScope?.Record;
        if (observer == null || observer.folder == null || record == null || !record.InBody || page.IsClosed)
        {
            return Task.CompletedTask;
        }
        return observer.CaptureAsync(record, page, "step", operation, target);
    }

    private TestRecord Start(PlayTestCaseInfo test)
    {
        string path;
        lock (gate)
        {
            paths ??= new TestPaths(TestPaths.RootNamespaceOf(PlayTestRun.TestAssembly));
            path = paths.Next(test);
        }
        var record = new TestRecord
        {
            Id = test.UniqueId,
            DisplayName = test.DisplayName,
            Namespace = test.TestClass?.Namespace,
            ClassName = test.TestClass?.Name,
            Method = test.TestMethod?.Name,
            Browser = test.Browser?.ToString(),
            Arguments = test.Arguments.Select(FormatArgument).ToArray(),
            Directory = path,
            StartedAt = DateTimeOffset.Now,
        };
        lock (gate)
        {
            running[test.UniqueId] = record;
        }
        return record;
    }

    private async Task CaptureAsync(TestRecord record, PageImpl page, string kind, string operation, string target)
    {
        string currentFolder = folder;
        if (currentFolder == null)
        {
            return;
        }
        int pageNumber = record.Scope?.NumberOf(page) ?? 1;
        string name;
        int? step = null;
        lock (gate)
        {
            if (kind == "step")
            {
                step = ++record.Steps;
                name = "screenshot-" + step.Value.ToString(CultureInfo.InvariantCulture) + ".png";
            }
            else
            {
                name = "screenshot-" + kind + (pageNumber > 1 ? "-page-" + pageNumber.ToString(CultureInfo.InvariantCulture) : "") + ".png";
            }
        }
        string relative = record.Directory + "/" + name;
        try
        {
            using var limit = new CancellationTokenSource(CaptureLimit);
            var bytes = await page.CaptureEvidenceAsync(limit.Token).ConfigureAwait(false);
            var absolute = System.IO.Path.Combine(currentFolder, relative.Replace('/', System.IO.Path.DirectorySeparatorChar));
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(absolute) ?? currentFolder);
            await using (var stream = new FileStream(absolute, FileMode.CreateNew, FileAccess.Write, FileShare.Read))
            {
                await stream.WriteAsync(bytes, CancellationToken.None).ConfigureAwait(false);
            }
            var settings = page.Settings;
            lock (gate)
            {
                record.Screenshots.Add(new RecordedScreenshot
                {
                    Kind = kind,
                    Step = step,
                    Path = relative,
                    CapturedAt = DateTimeOffset.Now,
                    Operation = operation,
                    Target = target,
                    Page = pageNumber,
                    Url = page.Url,
                    Browser = page.ContextImpl.BrowserImpl.Kind.ToString(),
                    Width = settings.ViewportWidth,
                    Height = settings.ViewportHeight,
                    ColorScheme = settings.Scheme?.ToString(),
                });
            }
        }
        catch (Exception ex) when (ex is PlayTestException || ex is IOException || ex is OperationCanceledException || ex is UnauthorizedAccessException)
        {
            // A recording that cannot capture (the page went away mid-operation) notes it and never fails the test.
            lock (gate)
            {
                record.RecordingErrors.Add(operation + ": " + ex.Message);
            }
        }
        await SaveIndexAsync().ConfigureAwait(false);
    }

    private async Task<string> WriteFailureArtifactsAsync(TestRecord record, TestScope scope, IReadOnlyList<PageImpl> pages, string[] errorMessages)
    {
        try
        {
            var root = System.IO.Path.GetFullPath(ArtifactsRoot ?? DefaultArtifactsFolder);
            var target = System.IO.Path.Combine(root, record.Directory.Replace('/', System.IO.Path.DirectorySeparatorChar));
            for (int n = 2; System.IO.Directory.Exists(target) && System.IO.Directory.EnumerateFileSystemEntries(target).Any(); n++)
            {
                target = System.IO.Path.Combine(root, record.Directory.Replace('/', System.IO.Path.DirectorySeparatorChar) + "-" + n.ToString(CultureInfo.InvariantCulture));
            }
            System.IO.Directory.CreateDirectory(target);
            var report = new StringBuilder();
            report.AppendLine("PlayTest failure artifacts");
            report.AppendLine("==========================");
            report.AppendLine("Test:      " + record.DisplayName);
            report.AppendLine("Class:     " + (string.IsNullOrEmpty(record.Namespace) ? "" : record.Namespace + ".") + record.ClassName);
            report.AppendLine("Method:    " + record.Method);
            if (record.Browser != null)
            {
                report.AppendLine("Browser:   " + record.Browser);
            }
            report.AppendLine("Written:   " + DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss.fff zzz", CultureInfo.InvariantCulture));
            report.AppendLine();
            report.AppendLine("ERRORS");
            foreach (var message in errorMessages ?? Array.Empty<string>())
            {
                foreach (var line in (message ?? "").Split('\n'))
                {
                    report.AppendLine("  " + line.TrimEnd('\r'));
                }
            }
            report.AppendLine();
            report.AppendLine("PAGES (" + pages.Count.ToString(CultureInfo.InvariantCulture) + " open)");
            if (scope == null)
            {
                report.AppendLine("  The test ran outside a PlayTest scope, so its pages are not known.");
            }
            else if (pages.Count == 0)
            {
                report.AppendLine("  The test had no open page when its body ended.");
            }
            foreach (var page in pages)
            {
                int number = scope.NumberOf(page);
                string file = "page-" + number.ToString(CultureInfo.InvariantCulture) + ".png";
                string line = "  " + file + "  " + page.Label + " of context " + page.ContextImpl.Number.ToString(CultureInfo.InvariantCulture)
                              + " (" + page.ContextImpl.BrowserImpl.Kind + ")  " + page.Url;
                try
                {
                    using var limit = new CancellationTokenSource(CaptureLimit);
                    var bytes = await page.CaptureEvidenceAsync(limit.Token).ConfigureAwait(false);
                    await File.WriteAllBytesAsync(System.IO.Path.Combine(target, file), bytes, CancellationToken.None).ConfigureAwait(false);
                }
                catch (Exception ex) when (ex is PlayTestException || ex is IOException || ex is OperationCanceledException)
                {
                    line += Environment.NewLine + "      no screenshot: " + ex.Message;
                }
                report.AppendLine(line);
            }
            foreach (var context in scope?.OpenContexts() ?? Array.Empty<BrowserContextImpl>())
            {
                var entries = context.Events.Snapshot();
                report.AppendLine();
                report.AppendLine("EVENT STREAM OF CONTEXT " + context.Number.ToString(CultureInfo.InvariantCulture) + " (" + context.BrowserImpl.Kind
                                  + "; the last " + Math.Min(entries.Count, ReportEntries).ToString(CultureInfo.InvariantCulture) + " of "
                                  + entries.Count.ToString(CultureInfo.InvariantCulture) + " entries: actions and their steps, page lifecycle, console, network)");
                foreach (var entry in entries.Skip(Math.Max(0, entries.Count - ReportEntries)))
                {
                    string indent = entry.Kind == EventKind.Step ? "      " : "  ";
                    report.AppendLine(indent + entry.Start.ToLocalTime().ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture) + " " + entry);
                }
            }
            await File.WriteAllTextAsync(System.IO.Path.Combine(target, "failure.txt"), report.ToString(), CancellationToken.None).ConfigureAwait(false);
            return target;
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
        {
            // The artifacts are a help, never a second failure.
            return null;
        }
    }

    private async Task SaveIndexAsync()
    {
        string currentFolder;
        string text;
        lock (gate)
        {
            if (index == null || folder == null)
            {
                return;
            }
            currentFolder = folder;
            // Every change to the index and its records is made under the same lock.
            text = JsonSerializer.Serialize(index, IndexJson);
        }
        await indexWrite.WaitAsync().ConfigureAwait(false);
        try
        {
            var temporary = System.IO.Path.Combine(currentFolder, ".screenshot-index-" + Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                await File.WriteAllTextAsync(temporary, text, CancellationToken.None).ConfigureAwait(false);
                File.Move(temporary, System.IO.Path.Combine(currentFolder, "screenshot-index.json"), overwrite: true);
            }
            finally
            {
                if (File.Exists(temporary))
                {
                    File.Delete(temporary);
                }
            }
        }
        catch (IOException)
        {
            // The next save writes the whole index again.
        }
        finally
        {
            indexWrite.Release();
        }
    }

    private static object AssemblyInfo(Assembly assembly) => assembly == null ? null : new
    {
        Name = assembly.GetName().Name,
        Version = assembly.GetName().Version?.ToString(),
        InformationalVersion = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion,
        assembly.Location,
    };

    private static string FormatArgument(object value)
    {
        try
        {
            return value is IFormattable formattable ? formattable.ToString(null, CultureInfo.InvariantCulture) : value?.ToString() ?? "null";
        }
        catch (Exception)
        {
            return "<ToString unavailable>";
        }
    }
}
