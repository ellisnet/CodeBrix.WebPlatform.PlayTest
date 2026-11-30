extern alias PlayTestSiteBackend;

using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;
using Xunit;
using SiteProgram = PlayTestSiteBackend::PlayTestSite.Api.Program;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Hosting;

/// <summary>
/// The fixture application as the Hosting tests meet it: its backend project (referenced by this test project, so
/// in-process hosting finds its folder as the content root through the test output's MvcTestingAppManifest.json), its
/// built output beside the tests, and small helpers to read its pages and call its API.
/// </summary>
internal static class HostingSite
{
    /// <summary>The site's request marker: every POST needs it.</summary>
    public const string RequestMarkerHeader = "X-Requested-With";

    /// <summary>The marker's value.</summary>
    public const string RequestMarker = "PlayTestSite";

    /// <summary>How long a test waits for the site's WebAssembly to render.</summary>
    public static readonly TimeSpan RenderTimeout = TimeSpan.FromSeconds(20);

    /// <summary>The test's own expression that reads an element's text by test id.</summary>
    public const string TextByTestId = "id => { const e = document.querySelector('[data-testid=\"' + id + '\"]'); return e ? e.textContent : null; }";

    /// <summary>The backend's assembly name.</summary>
    public static string AssemblyName => typeof(SiteProgram).Assembly.GetName().Name;

    /// <summary>The backend PROJECT's folder (its content root when hosted in process), from the test output's manifest.</summary>
    public static string ProjectFolder
    {
        get
        {
            var manifest = Path.Combine(AppContext.BaseDirectory, "MvcTestingAppManifest.json");
            using var document = JsonDocument.Parse(File.ReadAllText(manifest));
            return document.RootElement.EnumerateObject()
                .Where(p => p.Name.StartsWith(AssemblyName + ",", StringComparison.Ordinal))
                .Select(p => p.Value.GetString())
                .Single();
        }
    }

    /// <summary>The backend's project file.</summary>
    public static string ProjectFile => Path.Combine(ProjectFolder, AssemblyName + ".csproj");

    /// <summary>The backend's assembly as copied into the test output (with its deps.json, runtimeconfig and frontend-built).</summary>
    public static string BuiltAssembly => Path.Combine(AppContext.BaseDirectory, AssemblyName + ".dll");

    /// <summary>The built frontend the backend project serves.</summary>
    public static string BuiltFrontendFolder => Path.Combine(ProjectFolder, "frontend-built");

    /// <summary>Options with the backend's own log output quietened (warnings and errors only).</summary>
    /// <returns>The options.</returns>
    public static PlayTestOptions QuietOptions() => new PlayTestOptions
    {
        ConfigureWebHost = builder => builder.ConfigureLogging(logging => logging.SetMinimumLevel(LogLevel.Warning)),
    };

    /// <summary>Hosts the fixture backend in this process.</summary>
    /// <param name="options">Options, or null for <see cref="QuietOptions"/>.</param>
    /// <returns>The application.</returns>
    public static Task<PlayTestApplication> LaunchAsync(PlayTestOptions options = null)
        => PlayTestApplication.LaunchAsync<SiteProgram>(options ?? QuietOptions());

    /// <summary>Opens a page of the site and waits for its rendered title.</summary>
    /// <param name="page">The page.</param>
    /// <param name="path">The address, relative to the application's base.</param>
    /// <param name="pageName">The page's name in its title ("Home" for "Home - PlayTest Site").</param>
    /// <returns>The status of the document response.</returns>
    public static async Task<int> OpenAsync(IPage page, string path, string pageName)
    {
        var response = await page.GotoAsync(path);
        await WaitForTitleAsync(page, pageName + " - PlayTest Site");
        return response.Status;
    }

    /// <summary>Waits until the page's title is the given one (the site's WebAssembly sets it).</summary>
    /// <param name="page">The page.</param>
    /// <param name="title">The title.</param>
    /// <returns>The work.</returns>
    public static async Task WaitForTitleAsync(IPage page, string title)
    {
        var clock = Stopwatch.StartNew();
        string last = null;
        while (clock.Elapsed < RenderTimeout)
        {
            last = await page.TitleAsync();
            if (last == title)
            {
                return;
            }
            await Task.Delay(50, TestContext.Current.CancellationToken);
        }
        throw new TimeoutException("The page's title did not become \"" + title + "\" within " + RenderTimeout.TotalSeconds + " s; it was \"" + last + "\".");
    }

    /// <summary>The page heading's text.</summary>
    /// <param name="page">The page.</param>
    /// <returns>The text, or null when there is no heading.</returns>
    public static Task<string> HeadingAsync(IPage page) => page.EvaluateAsync<string>(TextByTestId, "page-heading");

    /// <summary>A client for the site's API (no cookies kept).</summary>
    /// <param name="application">The application.</param>
    /// <returns>The client, based at the application's address.</returns>
    public static HttpClient ApiClient(PlayTestApplication application)
        => new HttpClient(new SocketsHttpHandler { UseProxy = false, UseCookies = false }) { BaseAddress = new Uri(application.BaseUrl) };

    /// <summary>Posts JSON to the site with the request marker.</summary>
    /// <param name="client">The client.</param>
    /// <param name="path">The API path.</param>
    /// <param name="json">The body.</param>
    /// <returns>The response.</returns>
    public static Task<HttpResponseMessage> PostAsync(HttpClient client, string path, string json)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
        request.Headers.Add(RequestMarkerHeader, RequestMarker);
        return client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    /// <summary>A temporary folder of the test, removed by disposing the result.</summary>
    /// <returns>The folder.</returns>
    public static TemporaryFolder NewTemporaryFolder() => new TemporaryFolder();

    /// <summary>Copies a folder's files and sub-folders.</summary>
    /// <param name="source">The folder to copy.</param>
    /// <param name="target">Where to (created).</param>
    public static void CopyFolder(string source, string target)
    {
        Directory.CreateDirectory(target);
        foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            var destination = Path.Combine(target, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(destination));
            File.Copy(file, destination, true);
        }
    }

    /// <summary>A folder under the system temp folder that is deleted at disposal.</summary>
    internal sealed class TemporaryFolder : IDisposable
    {
        /// <summary>Creates the folder.</summary>
        public TemporaryFolder()
        {
            FullPath = Path.Combine(Path.GetTempPath(), "codebrix-playtest-hosting-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(FullPath);
        }

        /// <summary>The folder's full path.</summary>
        public string FullPath { get; }

        /// <summary>A path inside the folder (its parent folders created).</summary>
        /// <param name="relative">The relative path, with '/' separators.</param>
        /// <returns>The full path.</returns>
        public string Folder(string relative)
        {
            var path = Path.Combine(FullPath, relative.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(path);
            return path;
        }

        /// <summary>Deletes the folder.</summary>
        public void Dispose()
        {
            try
            {
                Directory.Delete(FullPath, true);
            }
            catch (DirectoryNotFoundException)
            {
            }
        }
    }
}
