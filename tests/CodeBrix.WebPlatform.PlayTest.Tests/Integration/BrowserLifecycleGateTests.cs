using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Browsers;
using CodeBrix.WebPlatform.PlayTest.Internal;
using CodeBrix.WebPlatform.PlayTest.Protocols;
using CodeBrix.WebPlatform.PlayTest.Tests.Support;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Integration;

/// <summary>
/// THE PHASE 2 GATE, one case per browser: launch headless, open a page on a loopback listener, read
/// its title, close; then nothing of the launch may remain (process, launch folder, browser temporary
/// folder). The same after forced failures. A missing browser FAILS these tests (never skips).
/// Filter with <c>--filter-trait "Category=Integration"</c>.
/// </summary>
[Trait("Category", "Integration")]
public class BrowserLifecycleGateTests
{
    private static readonly TimeSpan NavigationTimeout = TimeSpan.FromSeconds(20);

    [Theory]
    [InlineData(Browser.Chrome)]
    [InlineData(Browser.Edge)]
    [InlineData(Browser.Firefox)]
    public async Task LaunchAsync_opens_a_page_reads_its_title_and_leaves_nothing_behind(Browser browser)
    {
        //Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        using var site = SmokeSite.Start();
        string title = null;
        BrowserTeardownReport report;

        //Act
        var backend = await BrowserBackends.LaunchAsync(browser, new BrowserLaunchOptions(), cancellationToken);
        try
        {
            var context = await backend.CreateContextAsync(cancellationToken);
            var page = await backend.CreatePageAsync(context, cancellationToken);
            await backend.NavigateAsync(page, site.Url, NavigationTimeout, cancellationToken);
            title = await backend.GetTitleAsync(page, cancellationToken);
            await backend.ClosePageAsync(page, cancellationToken);
            await backend.CloseContextAsync(context, cancellationToken);
        }
        finally
        {
            report = await backend.CloseAsync();
        }

        //Assert
        title.Should().Be(SmokeSite.Title);
        backend.ProductVersion.Should().NotBeNullOrEmpty();
        report.Steps.Should().Contain("closed through the protocol");
        AssertNothingLeft(backend, report);
    }

    [Theory]
    [InlineData(Browser.Chrome)]
    [InlineData(Browser.Edge)]
    [InlineData(Browser.Firefox)]
    public async Task CloseAsync_cleans_up_after_the_browser_is_killed_mid_session(Browser browser)
    {
        //Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        using var site = SmokeSite.Start();
        var backend = await BrowserBackends.LaunchAsync(browser, new BrowserLaunchOptions(), cancellationToken);
        BrowserTeardownReport report;
        Func<Task> pendingNavigation;
        Func<Task> laterCall;
        try
        {
            var context = await backend.CreateContextAsync(cancellationToken);
            var page = await backend.CreatePageAsync(context, cancellationToken);
            await backend.NavigateAsync(page, site.Url, NavigationTimeout, cancellationToken);
            // A navigation that the listener never answers stays pending at the protocol level.
            var hanging = backend.NavigateAsync(page, site.HangingUrl, TimeSpan.FromSeconds(60), cancellationToken);
            await Task.Delay(500, cancellationToken);

            //Act
            ProcessTable.Current.TryKill(backend.Process.MainProcess).Should().BeTrue();
            pendingNavigation = () => hanging.WaitAsync(TimeSpan.FromSeconds(15), cancellationToken);
            laterCall = () => backend.GetTitleAsync(page, cancellationToken);

            //Assert
            var failure = (await pendingNavigation.Should().ThrowAsync<PlayTestException>()).And;
            TestContext.Current.TestOutputHelper?.WriteLine("pending call failed with: " + failure.Message);
            failure.Message.Should().Contain("exited unexpectedly");
            await laterCall.Should().ThrowAsync<PlayTestException>();
        }
        finally
        {
            report = await backend.CloseAsync();
        }
        AssertNothingLeft(backend, report);
    }

    [Theory]
    [InlineData(Browser.Chrome)]
    [InlineData(Browser.Edge)]
    [InlineData(Browser.Firefox)]
    public async Task DisposeAsync_cleans_up_after_an_exception_in_the_test(Browser browser)
    {
        //Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        var refused = SmokeSite.RefusedUrl();
        IBrowserBackend launched = null;

        //Act
        Func<Task> act = async () =>
        {
            await using var backend = await BrowserBackends.LaunchAsync(browser, new BrowserLaunchOptions(), cancellationToken);
            launched = backend;
            var context = await backend.CreateContextAsync(cancellationToken);
            var page = await backend.CreatePageAsync(context, cancellationToken);
            await backend.NavigateAsync(page, refused, NavigationTimeout, cancellationToken);
        };

        //Assert
        var thrown = (await act.Should().ThrowAsync<PlayTestException>()).And;
        TestContext.Current.TestOutputHelper?.WriteLine("navigation failed with: " + thrown.Message);
        thrown.Message.Should().Contain(refused);
        launched.Should().NotBeNull();
        AssertNothingLeft(launched, launched.Process.TeardownReport);
    }

    [Theory]
    [InlineData(Browser.Chrome)]
    [InlineData(Browser.Edge)]
    [InlineData(Browser.Firefox)]
    public async Task EmergencyTeardown_kills_the_launch_without_the_protocol(Browser browser)
    {
        //Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        var backend = await BrowserBackends.LaunchAsync(browser, new BrowserLaunchOptions(), cancellationToken);
        try
        {
            //Act
            backend.Process.EmergencyTeardown("test of the exit hook");

            //Assert
            // The teardown's own steps say WHY something was left (which file was still held, which process
            // could not be ended), so a failure here does not need a second run to be readable.
            backend.Process.GetLeftovers().Should().BeEmpty(backend.Process.TeardownReport?.ToString());
            backend.IsConnected.Should().BeFalse();
        }
        finally
        {
            await backend.CloseAsync();
        }
        AssertNothingLeft(backend, backend.Process.TeardownReport);
    }

    [Theory]
    [InlineData(Browser.Chrome)]
    [InlineData(Browser.Firefox)]
    public async Task Sweep_ends_a_launch_whose_owner_process_is_gone(Browser browser)
    {
        //Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        var root = Path.Combine(Path.GetTempPath(), "codebrix-playtest-tests-" + Guid.NewGuid().ToString("N"));
        var backend = await BrowserBackends.LaunchAsync(browser, new BrowserLaunchOptions { TemporaryRoot = root }, cancellationToken);
        try
        {
            // Pretend the owner was hard-killed: same id, a start time that no running process has.
            backend.Process.Folder.UpdateMarker(m => m.OwnerStart = "1");
            var recorded = backend.Process.RecordedProcesses.ToArray();

            //Act
            var sweep = LeftoverSweeper.Sweep(root, ProcessTable.Current);

            //Assert
            sweep.Should().ContainSingle().Which.Should().StartWith("swept");
            recorded.Where(ProcessTable.Current.IsRunning).Should().BeEmpty();
            Directory.Exists(backend.Process.Folder.FullPath).Should().BeFalse();
        }
        finally
        {
            await backend.CloseAsync();
            LaunchFolder.DeleteDirectory(root, 10);
        }
        AssertNothingLeft(backend, backend.Process.TeardownReport);
    }

    private static void AssertNothingLeft(IBrowserBackend backend, BrowserTeardownReport report)
    {
        var process = backend.Process;
        report.Should().NotBeNull();
        TestContext.Current.TestOutputHelper?.WriteLine(backend.Installation + " | recorded " + process.RecordedProcesses.Count
            + " processes | singleton " + (process.SingletonDirectory ?? "none") + " | temp files " + string.Join(",", process.OwnedTempFiles) + " | teardown: " + report);
        report.Leftovers.Should().BeEmpty(report.ToString());
        process.GetLeftovers().Should().BeEmpty();
        process.RecordedProcesses.Where(ProcessTable.Current.IsRunning).Should().BeEmpty();
        Directory.Exists(process.Folder.FullPath).Should().BeFalse();
        if (ProcessTable.Current.CanFindRelatedProcesses)
        {
            // The recorder saw the browser's helper processes, not only the main one. True wherever the
            // system's table can see descendants (Linux, Windows); the portable table (macOS) records only
            // the root, so there the claim is not the launch layer's to make.
            process.RecordedProcesses.Count.Should().BeGreaterThan(1);
        }
        if (backend.Browser != Browser.Firefox && OperatingSystem.IsLinux())
        {
            process.SingletonDirectory.Should().NotBeNull();
            Directory.Exists(process.SingletonDirectory).Should().BeFalse();
        }
        ShutdownHooks.IsRegistered(process).Should().BeFalse();
    }
}
