using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Evidence;
using CodeBrix.WebPlatform.PlayTest.Tests.Engine;
using CodeBrix.WebPlatform.PlayTest.Tests.Runner;
using CodeBrix.WebPlatform.PlayTest.Tests.Support;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Evidence;

/// <summary>
/// The library's evidence observer, driven the way the runner adapter drives it (the library's own suite does not use
/// the adapter): failure artifacts for a failed body, and the --screenshotfolder recording. The recording test runs
/// alone (the runner-state collection), because it installs the observer for the process.
/// </summary>
[Trait("Category", "Integration")]
[Collection(RunnerStateCollection.Name)]
public class EvidenceObserverTests
{
    private static PlayTestCaseInfo Case(string method, Browser? browser)
        => new PlayTestCaseInfo(Guid.NewGuid().ToString("N"), method + (browser != null ? " [" + browser + "]" : ""), typeof(EvidenceObserverTests),
            typeof(EvidenceObserverTests).GetMethod(method), browser != null, browser != null ? new object[] { browser } : null, null, null, browser, null);

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task TestBodyFinishedAsync_of_a_failed_body_writes_a_screenshot_of_each_page_and_the_report(Browser browser)
    {
        //Arrange
        var root = Directory.CreateTempSubdirectory("playtest-artifacts-");
        var observer = new EvidenceObserver { ArtifactsRoot = root.FullName };
        var test = Case(nameof(TestBodyFinishedAsync_of_a_failed_body_writes_a_screenshot_of_each_page_and_the_report), browser);
        PlayTestRun.SetCurrentCase(browser, null);
        CodeBrix.WebPlatform.PlayTest.Engine.BrowserContextImpl context = null;
        try
        {
            await observer.RunStartingAsync(typeof(EvidenceObserverTests).Assembly, new PlayTestOptions().ResolvePreferences());
            await observer.TestStartingAsync(test);
            (context, var page) = await BrowserTest.OpenAsync(browser, "/actions", "Actions");
            var second = await context.NewPageAsync();
            await second.GotoAsync(await BrowserTest.SiteUrlAsync("/forms"));
            await observer.TestBodyStartingAsync(test);
            await page.GetByTestId("increment").ClickAsync();

            //Act
            var folder = await observer.TestBodyFinishedAsync(test, "failed", new[] { "Expected the count to be 2, but found 1." });
            await observer.TestFinishedAsync(test, "failed", new[] { "Expected the count to be 2, but found 1." });

            //Assert
            folder.Should().StartWith(root.FullName);
            folder.Should().EndWith(Path.Combine("Evidence", "EvidenceObserverTests", nameof(TestBodyFinishedAsync_of_a_failed_body_writes_a_screenshot_of_each_page_and_the_report), browser.ToString(), "test-case-1"));
            PageImplTests.PngSize(await File.ReadAllBytesAsync(Path.Combine(folder, "page-1.png"), TestContext.Current.CancellationToken)).Should().Be((1920, 1080));
            PageImplTests.PngSize(await File.ReadAllBytesAsync(Path.Combine(folder, "page-2.png"), TestContext.Current.CancellationToken)).Should().Be((1920, 1080));
            var report = await File.ReadAllTextAsync(Path.Combine(folder, "failure.txt"), TestContext.Current.CancellationToken);
            report.Should().Contain("Expected the count to be 2, but found 1.");
            report.Should().Contain("Browser:   " + browser);
            report.Should().Contain("/actions");
            report.Should().Contain("/forms");
            report.Should().Contain("Action locator.click");
            report.Should().Contain("Network ");
            report.Should().Contain("EVENT STREAM OF CONTEXT " + context.Number);
            report.Should().NotContainEquivalentOf("playwright");
        }
        finally
        {
            PlayTestRun.SetCurrentCase(null, null);
            if (context != null)
            {
                await context.CloseAsync();
            }
            root.Delete(true);
        }
    }

    [Fact]
    public async Task TestBodyFinishedAsync_of_a_passed_body_writes_nothing()
    {
        //Arrange
        var root = Directory.CreateTempSubdirectory("playtest-artifacts-");
        var observer = new EvidenceObserver { ArtifactsRoot = root.FullName };
        var test = Case(nameof(TestBodyFinishedAsync_of_a_passed_body_writes_nothing), Browser.Chrome);
        PlayTestRun.SetCurrentCase(Browser.Chrome, null);
        CodeBrix.WebPlatform.PlayTest.Engine.BrowserContextImpl context = null;
        try
        {
            await observer.TestStartingAsync(test);
            (context, _) = await BrowserTest.OpenAsync(Browser.Chrome, "/", "Home");
            await observer.TestBodyStartingAsync(test);

            //Act
            var folder = await observer.TestBodyFinishedAsync(test, "passed", Array.Empty<string>());
            await observer.TestFinishedAsync(test, "passed", null);

            //Assert
            folder.Should().BeNull();
            Directory.EnumerateFileSystemEntries(root.FullName).Should().BeEmpty();
        }
        finally
        {
            PlayTestRun.SetCurrentCase(null, null);
            if (context != null)
            {
                await context.CloseAsync();
            }
            root.Delete(true);
        }
    }

    [Fact]
    public async Task Recording_writes_start_step_and_final_screenshots_and_the_index()
    {
        //Arrange
        var folder = Directory.CreateTempSubdirectory("playtest-recording-");
        var root = Directory.CreateTempSubdirectory("playtest-artifacts-");
        var observer = new EvidenceObserver { ArtifactsRoot = root.FullName };
        var method = nameof(Recording_writes_start_step_and_final_screenshots_and_the_index);
        // A plain test (not a browser case): its scope is made at the start of its body, and its page, made before
        // the body (as InitializeAsync would), is the test's because the test acts on it.
        var test = Case(method, null);
        PlayTestRunnerHooks.Observer = observer;
        CodeBrix.WebPlatform.PlayTest.Engine.BrowserContextImpl context = null;
        try
        {
            await observer.RunStartingAsync(typeof(EvidenceObserverTests).Assembly, new PlayTestOptions { ScreenshotFolder = folder.FullName }.ResolvePreferences());
            await PlayTestRunnerHooks.TestStartingAsync(test);
            (context, var page) = await BrowserTest.OpenAsync(Browser.Chrome, "/actions", "Actions");
            await PlayTestRunnerHooks.TestBodyStartingAsync(test);

            //Act
            await page.GetByTestId("increment").ClickAsync();
            await Assertions.Expect(page.GetByTestId("counter-value")).ToHaveTextAsync("Count: 1");
            var artifacts = await PlayTestRunnerHooks.TestBodyFinishedAsync(test, "passed", null);
            await PlayTestRunnerHooks.TestFinishedAsync(test, "passed", null);
            await PlayTestRunnerHooks.RunFinishedAsync();

            //Assert
            artifacts.Should().BeNull();
            var testFolder = Path.Combine(folder.FullName, "Evidence", "EvidenceObserverTests", method);
            Directory.GetFiles(testFolder).Select(Path.GetFileName).OrderBy(n => n, StringComparer.Ordinal).Should()
                .Equal("screenshot-1.png", "screenshot-2.png", "screenshot-final.png", "screenshot-start.png");
            PageImplTests.PngSize(await File.ReadAllBytesAsync(Path.Combine(testFolder, "screenshot-start.png"), TestContext.Current.CancellationToken)).Should().Be((1920, 1080));
            using var index = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(folder.FullName, "screenshot-index.json"), TestContext.Current.CancellationToken));
            index.RootElement.GetProperty("status").GetString().Should().Be("completed");
            index.RootElement.GetProperty("rootNamespace").GetString().Should().Be("CodeBrix.WebPlatform.PlayTest.Tests");
            var entry = index.RootElement.GetProperty("tests").EnumerateArray().Single();
            entry.GetProperty("outcome").GetString().Should().Be("passed");
            entry.GetProperty("directory").GetString().Should().Be("Evidence/EvidenceObserverTests/" + method);
            var shots = entry.GetProperty("screenshots").EnumerateArray().ToList();
            shots.Select(s => s.GetProperty("kind").GetString()).Should().Equal("start", "step", "step", "final");
            shots[1].GetProperty("operation").GetString().Should().Be("locator.click");
            shots[2].GetProperty("operation").GetString().Should().StartWith("expect.");
            shots[1].GetProperty("url").GetString().Should().EndWith("/actions");
            Directory.GetFiles(folder.FullName, "*.tmp").Should().BeEmpty();
            Directory.EnumerateFileSystemEntries(root.FullName).Should().BeEmpty();
        }
        finally
        {
            PlayTestRunnerHooks.Observer = EvidenceObserver.Instance;
            PlayTestRun.SetCurrentCase(null, null);
            if (context != null)
            {
                await context.CloseAsync();
            }
            folder.Delete(true);
            root.Delete(true);
        }
    }

    [Fact]
    public async Task RunStartingAsync_refuses_a_recording_folder_that_is_not_empty()
    {
        //Arrange
        var folder = Directory.CreateTempSubdirectory("playtest-recording-");
        await File.WriteAllTextAsync(Path.Combine(folder.FullName, "old.txt"), "x", TestContext.Current.CancellationToken);
        try
        {
            //Act
            Func<Task> act = () => new EvidenceObserver().RunStartingAsync(typeof(EvidenceObserverTests).Assembly,
                new PlayTestOptions { ScreenshotFolder = folder.FullName }.ResolvePreferences());

            //Assert
            (await act.Should().ThrowAsync<ArgumentException>()).WithMessage("--screenshotfolder must be empty*");
        }
        finally
        {
            folder.Delete(true);
        }
    }
}
