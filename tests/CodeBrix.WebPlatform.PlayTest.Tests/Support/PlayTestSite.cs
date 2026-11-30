extern alias PlayTestSiteBackend;

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;
using SiteProgram = PlayTestSiteBackend::PlayTestSite.Api.Program;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Support;

/// <summary>
/// The FIXTURE APPLICATION (tests/CodeBrix.WebPlatform.PlayTest.Tests.Site) for the library's browser tests,
/// started once per test process on first use: its frontend is built first when frontend-built is missing or
/// older than its sources (the site's own build program, about 45 s cold), then its backend is hosted INSIDE the
/// test process by the library's own launch layer (<see cref="PlayTestApplication.LaunchAsync{TEntryPoint}"/>, the
/// project reference makes the backend project's folder the content root) on a dynamic loopback port, and stopped
/// in order at the end of the run (<see cref="TestSession"/>). No child process is involved, so nothing of it can
/// outlive the test process, and the backend's state is readable through <see cref="Services"/>.
/// </summary>
internal sealed class PlayTestSite
{
    private const string BuildCommand = "dotnet run --project build/PlayTestSite.BuildFrontend -- build";

    private static readonly Lazy<Task<PlayTestSite>> Started = new Lazy<Task<PlayTestSite>>(StartAsync, LazyThreadSafetyMode.ExecutionAndPublication);
    private static readonly TimeSpan BuildTimeout = TimeSpan.FromMinutes(15);

    private readonly PlayTestApplication application;

    private PlayTestSite(PlayTestApplication application)
    {
        this.application = application;
        BaseUrl = application.BaseUrl.TrimEnd('/');
    }

    /// <summary>The site's address, such as http://127.0.0.1:41235 (no trailing slash).</summary>
    public string BaseUrl { get; }

    /// <summary>The backend's service provider (its state is the singleton PlayTestSite.Api.State.SiteState).</summary>
    public IServiceProvider Services => application.Services;

    /// <summary>True once the site was started in this process.</summary>
    public static bool IsStarted => Started.IsValueCreated && Started.Value.IsCompletedSuccessfully;

    /// <summary>The running site (started on first call).</summary>
    /// <returns>The site.</returns>
    public static Task<PlayTestSite> GetAsync() => Started.Value;

    /// <summary>An address on the site.</summary>
    /// <param name="path">The path, starting with '/'.</param>
    /// <returns>The absolute URL.</returns>
    public string Url(string path) => BaseUrl + path;

    /// <summary>Stops the site if it was started (the backend's host shuts down in order).</summary>
    /// <returns>The work.</returns>
    public static async Task StopAsync()
    {
        if (!Started.IsValueCreated)
        {
            return;
        }
        PlayTestSite site;
        try
        {
            site = await Started.Value.ConfigureAwait(false);
        }
        catch
        {
            return;
        }
        await site.application.DisposeAsync().ConfigureAwait(false);
    }

    private static async Task<PlayTestSite> StartAsync()
    {
        var root = SiteRoot();
        var project = Path.Combine(root, "backend", "PlayTestSite.Api");
        var options = new PlayTestOptions
        {
            // The browser tests launch their own shared browsers; the application only hosts the backend.
            EnsureFrontendBuilt = () => EnsureFrontendBuiltAsync(root, project),
            ConfigureWebHost = builder => builder.ConfigureLogging(logging => logging.SetMinimumLevel(LogLevel.Warning)),
        };
        return new PlayTestSite(await PlayTestApplication.LaunchAsync<SiteProgram>(options).ConfigureAwait(false));
    }

    private static async Task EnsureFrontendBuiltAsync(string root, string project)
    {
        var index = Path.Combine(project, "frontend-built", "index.html");
        var inputs = FrontendInputs(root).Concat(BackendInputs(project));
        if (File.Exists(index) && Newest(inputs) <= File.GetLastWriteTimeUtc(index))
        {
            return;
        }
        await RunAsync("dotnet", "run --project build/PlayTestSite.BuildFrontend -- build", root, BuildCommand).ConfigureAwait(false);
        if (!File.Exists(index))
        {
            throw new InvalidOperationException("The fixture's frontend build finished but " + index + " is missing. Build it by hand in "
                                                + root + " with: " + BuildCommand);
        }
    }

    private static IEnumerable<string> FrontendInputs(string root)
    {
        var frontend = Path.Combine(root, "frontend");
        foreach (var name in new[] { "Cargo.toml", "Cargo.lock", "Dioxus.toml", "index.html", "tailwind.css" })
        {
            yield return Path.Combine(frontend, name);
        }
        foreach (var file in Directory.EnumerateFiles(Path.Combine(frontend, "src"), "*.rs", SearchOption.AllDirectories))
        {
            if (!file.Contains(Path.DirectorySeparatorChar + "generated" + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            {
                yield return file;
            }
        }
        foreach (var file in Directory.EnumerateFiles(Path.Combine(frontend, "assets"), "*.svg", SearchOption.TopDirectoryOnly))
        {
            yield return file;
        }
        yield return Path.Combine(root, "build", "PlayTestSite.BuildFrontend", "Program.cs");
    }

    private static IEnumerable<string> BackendInputs(string project)
    {
        yield return Path.Combine(project, "PlayTestSite.Api.csproj");
        foreach (var file in Directory.EnumerateFiles(project, "*.cs", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(project, file);
            if (!relative.StartsWith("bin" + Path.DirectorySeparatorChar, StringComparison.Ordinal)
                && !relative.StartsWith("obj" + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            {
                yield return file;
            }
        }
    }

    private static DateTime Newest(IEnumerable<string> files)
        => files.Where(File.Exists).Select(File.GetLastWriteTimeUtc).DefaultIfEmpty(DateTime.MinValue).Max();

    private static async Task RunAsync(string program, string arguments, string workingDirectory, string commandForMessage)
    {
        var log = new StringBuilder();
        var info = new ProcessStartInfo(program, arguments)
        {
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        using var process = new Process { StartInfo = info };
        process.OutputDataReceived += (_, e) =>
        {
            lock (log)
            {
                log.AppendLine(e.Data);
            }
        };
        process.ErrorDataReceived += (_, e) =>
        {
            lock (log)
            {
                log.AppendLine(e.Data);
            }
        };
        process.Start();
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        using var limit = new CancellationTokenSource(BuildTimeout);
        try
        {
            await process.WaitForExitAsync(limit.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            throw new InvalidOperationException("Building the fixture application took longer than " + BuildTimeout.TotalMinutes
                                                + " minutes. Build it by hand in " + workingDirectory + " with: " + commandForMessage);
        }
        if (process.ExitCode != 0)
        {
            string tail;
            lock (log)
            {
                var lines = log.ToString().Split('\n');
                tail = string.Join("\n", lines.Skip(Math.Max(0, lines.Length - 40)));
            }
            throw new InvalidOperationException("Building the fixture application failed (exit code " + process.ExitCode + "). Build it by hand in "
                                                + workingDirectory + " with: " + commandForMessage + Environment.NewLine + tail);
        }
    }

    private static string SiteRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null && !File.Exists(Path.Combine(directory.FullName, "CodeBrix.WebPlatform.PlayTest.slnx")))
        {
            directory = directory.Parent;
        }
        if (directory == null)
        {
            throw new InvalidOperationException("The repository root (CodeBrix.WebPlatform.PlayTest.slnx) was not found above " + AppContext.BaseDirectory);
        }
        return Path.Combine(directory.FullName, "tests", "CodeBrix.WebPlatform.PlayTest.Tests.Site");
    }
}
