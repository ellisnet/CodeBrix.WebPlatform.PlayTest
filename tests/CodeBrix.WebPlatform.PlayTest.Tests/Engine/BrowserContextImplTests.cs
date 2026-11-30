using System;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Engine;
using CodeBrix.WebPlatform.PlayTest.Internal;
using CodeBrix.WebPlatform.PlayTest.Tests.Support;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Engine;

[Trait("Category", "Integration")]
public partial class BrowserContextImplTests
{
    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task Two_contexts_do_not_share_storage(Browser browser)
    {
        //Arrange
        var url = await BrowserTest.SiteUrlAsync("/");
        var (first, firstPage) = await BrowserTest.NewPageAsync(browser);
        var (second, secondPage) = await BrowserTest.NewPageAsync(browser);
        await using var a = first;
        await using var b = second;
        await firstPage.GotoAsync(url);
        await secondPage.GotoAsync(url);

        //Act
        await firstPage.EvaluateAsync("() => { localStorage.setItem('playtest.isolation', 'first'); document.cookie = 'isolation=first; path=/'; }");
        var storageInFirst = await firstPage.EvaluateAsync<string>("localStorage.getItem('playtest.isolation')");
        var storageInSecond = await secondPage.EvaluateAsync<string>("localStorage.getItem('playtest.isolation')");
        var cookiesInSecond = await secondPage.EvaluateAsync<string>("document.cookie");

        //Assert
        storageInFirst.Should().Be("first");
        storageInSecond.Should().BeNull();
        cookiesInSecond.Should().NotContain("isolation=first");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task NewPageAsync_lists_the_page_and_raises_Page(Browser browser)
    {
        //Arrange
        await using var context = await BrowserTest.NewContextAsync(browser);
        IPage raised = null;
        context.Page += (_, page) => raised = page;

        //Act
        var page = await context.NewPageAsync();
        await context.BrowserImpl.Dispatcher.DrainAsync();

        //Assert
        context.Pages.Should().ContainSingle().Which.Should().BeSameAs(page);
        raised.Should().BeSameAs(page);
        page.Context.Should().BeSameAs(context);
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task CloseAsync_closes_its_pages_raises_events_and_twice_is_harmless(Browser browser)
    {
        //Arrange
        var context = await BrowserTest.NewContextAsync(browser);
        var page = await context.NewPageAsync();
        bool contextClosed = false, pageClosed = false, pageCloseInContext = false;
        context.Close += (_, _) => contextClosed = true;
        context.PageClose += (_, _) => pageCloseInContext = true;
        page.Close += (_, _) => pageClosed = true;

        //Act
        await context.CloseAsync();
        await context.CloseAsync();
        await context.BrowserImpl.Dispatcher.DrainAsync();

        //Assert
        context.IsClosed.Should().BeTrue();
        page.IsClosed.Should().BeTrue();
        context.Pages.Should().BeEmpty();
        contextClosed.Should().BeTrue();
        pageClosed.Should().BeTrue();
        pageCloseInContext.Should().BeTrue();
        context.Browser.Contexts.Should().NotContain(context);
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task Operations_after_close_fail_with_the_target_closed_message(Browser browser)
    {
        //Arrange
        var context = await BrowserTest.NewContextAsync(browser);
        var page = await context.NewPageAsync();
        await context.CloseAsync(new BrowserContextCloseOptions { Reason = "Closed by the test." });

        //Act
        Func<Task> newPage = () => context.NewPageAsync();
        Func<Task> goTo = () => page.GotoAsync("about:blank");

        //Assert
        (await newPage.Should().ThrowAsync<PlayTestException>()).Which.Message.Should().Be("Closed by the test.");
        (await goTo.Should().ThrowAsync<PlayTestException>()).Which.Message.Should().Be("Closed by the test.");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task SetDefaultNavigationTimeout_limits_the_pages_navigation(Browser browser)
    {
        //Arrange
        var slow = await BrowserTest.SiteUrlAsync("/api/network/slow?ms=4000");
        var (context, page) = await BrowserTest.NewPageAsync(browser);
        await using var owner = context;
        context.SetDefaultNavigationTimeout(600);
        var clock = Stopwatch.StartNew();

        //Act
        Func<Task> act = () => page.GotoAsync(slow);

        //Assert
        (await act.Should().ThrowAsync<TimeoutException>()).Which.Message.Should().StartWith("Timeout 600ms exceeded.");
        clock.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(3.5));
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task SetDefaultTimeout_is_the_fallback_and_the_page_setting_wins(Browser browser)
    {
        //Arrange
        var (context, page) = await BrowserTest.NewPageAsync(browser);
        await using var owner = context;

        //Act
        context.SetDefaultTimeout(1234);
        var fromContext = page.Timeouts.NavigationTimeout(null);
        page.SetDefaultTimeout(2345);
        var fromPage = page.Timeouts.NavigationTimeout(null);
        page.SetDefaultNavigationTimeout(3456);
        var fromPageNavigation = page.Timeouts.NavigationTimeout(null);

        //Assert
        fromContext.Should().Be(1234);
        fromPage.Should().Be(2345);
        fromPageNavigation.Should().Be(3456);
        page.Timeouts.ActionTimeout(null).Should().Be(2345);
    }
}
