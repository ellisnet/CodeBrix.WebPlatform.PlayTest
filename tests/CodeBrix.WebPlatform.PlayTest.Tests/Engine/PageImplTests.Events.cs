using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Engine;
using CodeBrix.WebPlatform.PlayTest.Tests.Support;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Engine;

public partial class PageImplTests
{
    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task Load_and_DOMContentLoaded_events_fire_for_a_navigation(Browser browser)
    {
        //Arrange
        var (context, page) = await BrowserTest.NewPageAsync(browser);
        await using var owner = context;
        var seen = new ConcurrentQueue<string>();
        page.DOMContentLoaded += (_, p) => seen.Enqueue("page domcontentloaded");
        page.Load += (_, p) => seen.Enqueue("page load");
        context.PageLoad += (_, p) => seen.Enqueue("context pageload");

        //Act
        await page.GotoAsync(await BrowserTest.SiteUrlAsync("/"));
        await context.BrowserImpl.Dispatcher.DrainAsync();

        //Assert
        seen.Should().Contain("page domcontentloaded");
        seen.Should().Contain("page load");
        seen.Should().Contain("context pageload");
        seen.ToList().IndexOf("page domcontentloaded").Should().BeLessThan(seen.ToList().IndexOf("page load"));
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task CloseAsync_twice_is_harmless_and_raises_Close_once(Browser browser)
    {
        //Arrange
        var (context, page) = await BrowserTest.NewPageAsync(browser);
        await using var owner = context;
        int closed = 0;
        page.Close += (_, _) => System.Threading.Interlocked.Increment(ref closed);

        //Act
        await page.CloseAsync();
        await page.CloseAsync();
        await page.DisposeAsync();
        await context.BrowserImpl.Dispatcher.DrainAsync();

        //Assert
        closed.Should().Be(1);
        page.IsClosed.Should().BeTrue();
        context.Pages.Should().BeEmpty();
        context.IsClosed.Should().BeFalse();
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task Operations_after_page_close_fail_with_the_target_closed_message(Browser browser)
    {
        //Arrange
        var (context, page) = await BrowserTest.NewPageAsync(browser);
        await using var owner = context;
        await page.CloseAsync();

        //Act
        Func<Task> goTo = () => page.GotoAsync("about:blank");
        Func<Task> evaluate = () => page.EvaluateAsync("1");
        Func<Task> viewport = () => page.SetViewportSizeAsync(800, 600);

        //Assert
        (await goTo.Should().ThrowAsync<PlayTestException>()).Which.Message.Should().Be("Target page, context or browser has been closed");
        (await evaluate.Should().ThrowAsync<PlayTestException>()).Which.Message.Should().Be("Target page, context or browser has been closed");
        (await viewport.Should().ThrowAsync<PlayTestException>()).Which.Message.Should().Be("Target page, context or browser has been closed");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task Page_closed_by_the_application_is_reported_closed(Browser browser)
    {
        //Arrange
        var (context, page) = await BrowserTest.NewPageAsync(browser);
        await using var owner = context;
        var closed = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        page.Close += (_, _) => closed.TrySetResult(true);
        await page.GotoAsync(await BrowserTest.SiteUrlAsync("/"));

        //Act
        await ((PageImpl)page).ContextImpl.BrowserImpl.Backend.ClosePageAsync(((PageImpl)page).BackendPage, TestContext.Current.CancellationToken);
        await closed.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        //Assert
        page.IsClosed.Should().BeTrue();
        context.Pages.Should().BeEmpty();
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task Event_stream_records_actions_their_outcome_and_the_page_lifecycle(Browser browser)
    {
        //Arrange
        var url = await BrowserTest.SiteUrlAsync("/");
        var (context, page) = await BrowserTest.NewPageAsync(browser);
        await using var owner = context;

        //Act
        await page.GotoAsync(url);
        await page.TitleAsync();
        try
        {
            await page.EvaluateAsync("() => { throw new Error('recorded failure'); }");
        }
        catch (PlayTestException)
        {
            // Expected: the failure is recorded.
        }
        var entries = context.Events.Snapshot();

        //Assert
        var goTo = entries.Single(e => e.Kind == EventKind.Action && e.Name == "page.goto");
        goTo.Target.Should().Be(url);
        goTo.Page.Should().Be(page.Label);
        goTo.Result.Should().Be("200 " + url);
        goTo.End.Should().NotBeNull();
        goTo.Error.Should().BeNull();
        entries.Should().Contain(e => e.Kind == EventKind.Step && e.Parent == goTo.Sequence && e.Name.StartsWith("navigating to \"" + url));
        entries.Should().Contain(e => e.Kind == EventKind.Lifecycle && e.Name == "\"load\" event fired" && e.Sequence > goTo.Sequence);
        entries.Should().Contain(e => e.Kind == EventKind.Action && e.Name == "page.title" && e.Result == "ok");
        entries.Single(e => e.Kind == EventKind.Action && e.Name == "page.evaluate").Error.Should().Contain("recorded failure");
        entries.Should().Contain(e => e.Kind == EventKind.Action && e.Name == "browserContext.newPage" && e.Result == page.Label);
    }
}
