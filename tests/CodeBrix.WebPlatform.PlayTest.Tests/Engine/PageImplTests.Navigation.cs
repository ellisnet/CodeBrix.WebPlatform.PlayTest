using System;
using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Tests.Support;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Engine;

[Trait("Category", "Integration")]
public partial class PageImplTests
{
    public static TheoryData<Browser, WaitUntilState> BrowsersAndWaitStates()
    {
        var data = new TheoryData<Browser, WaitUntilState>();
        foreach (var browser in new[] { Browser.Chrome, Browser.Edge, Browser.Firefox })
        {
            foreach (var state in new[] { WaitUntilState.Load, WaitUntilState.DOMContentLoaded, WaitUntilState.NetworkIdle, WaitUntilState.Commit })
            {
                data.Add(browser, state);
            }
        }
        return data;
    }

    public static TheoryData<Browser, string, string> BrowsersAndRoutes()
    {
        var data = new TheoryData<Browser, string, string>();
        foreach (var browser in new[] { Browser.Chrome, Browser.Edge, Browser.Firefox })
        {
            data.Add(browser, "/", "Home");
            data.Add(browser, "/locators", "Locators");
            data.Add(browser, "/forms", "Forms");
            data.Add(browser, "/environment", "Environment");
            data.Add(browser, "/popup-target?from=link", "Popup target");
            data.Add(browser, "/no-such-page", "Page not found");
        }
        return data;
    }

    [Theory]
    [MemberData(nameof(BrowsersAndWaitStates))]
    public async Task GotoAsync_returns_the_document_response_for_each_wait_state(Browser browser, WaitUntilState state)
    {
        //Arrange
        var url = await BrowserTest.SiteUrlAsync("/");
        var (context, page) = await BrowserTest.NewPageAsync(browser);
        await using var owner = context;

        //Act
        var response = await page.GotoAsync(url, new PageGotoOptions { WaitUntil = state });

        //Assert
        response.Should().NotBeNull();
        response.Status.Should().Be(200);
        response.Ok.Should().BeTrue();
        response.Url.Should().Be(url);
        page.Url.Should().Be(url);
    }

    [Theory]
    [MemberData(nameof(BrowsersAndRoutes))]
    public async Task GotoAsync_loads_each_kind_of_fixture_route(Browser browser, string path, string pageName)
    {
        //Arrange
        var url = await BrowserTest.SiteUrlAsync(path);
        var (context, page) = await BrowserTest.NewPageAsync(browser);
        await using var owner = context;

        //Act
        var response = await page.GotoAsync(url);
        await BrowserTest.WaitForTitleAsync(page, pageName + " - PlayTest Site");

        //Assert
        response.Status.Should().Be(200);
        response.Url.Should().Be(url);
        // The fixture's router drops a query it has read (popup-target), so compare the path only.
        page.Url.Should().StartWith(url.Split('?')[0]);
        (await page.TitleAsync()).Should().Be(pageName + " - PlayTest Site");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task GotoAsync_to_an_api_error_returns_the_response(Browser browser)
    {
        //Arrange
        var missing = await BrowserTest.SiteUrlAsync("/api/network/missing");
        var failing = await BrowserTest.SiteUrlAsync("/api/network/fail");
        var (context, page) = await BrowserTest.NewPageAsync(browser);
        await using var owner = context;

        //Act
        var notFound = await page.GotoAsync(missing);
        var serverError = await page.GotoAsync(failing);

        //Assert
        notFound.Status.Should().Be(404);
        notFound.Ok.Should().BeFalse();
        notFound.Url.Should().Be(missing);
        serverError.Status.Should().Be(500);
        serverError.Ok.Should().BeFalse();
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task GotoAsync_to_an_error_status_with_an_empty_body_returns_the_response(Browser browser)
    {
        //Arrange
        var unauthorised = await BrowserTest.SiteUrlAsync("/api/auth/me");
        var missingFile = await BrowserTest.SiteUrlAsync("/favicon.ico");
        var (context, page) = await BrowserTest.NewPageAsync(browser);
        await using var owner = context;

        //Act
        var notSignedIn = await page.GotoAsync(unauthorised);
        var noFile = await page.GotoAsync(missingFile);

        //Assert
        notSignedIn.Status.Should().Be(401);
        notSignedIn.Ok.Should().BeFalse();
        noFile.Status.Should().Be(404);
        page.Url.Should().Be(missingFile);
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task GotoAsync_waits_for_a_slow_response(Browser browser)
    {
        //Arrange
        var slow = await BrowserTest.SiteUrlAsync("/api/network/slow?ms=1200");
        var (context, page) = await BrowserTest.NewPageAsync(browser);
        await using var owner = context;
        var clock = Stopwatch.StartNew();

        //Act
        var response = await page.GotoAsync(slow);

        //Assert
        clock.Elapsed.Should().BeGreaterThan(TimeSpan.FromMilliseconds(1100));
        response.Status.Should().Be(200);
        (await page.EvaluateAsync<string>("document.body.textContent")).Should().Contain("1200");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task GotoAsync_to_the_slow_page_then_networkidle_sees_its_late_data(Browser browser)
    {
        //Arrange
        var url = await BrowserTest.SiteUrlAsync("/slow");
        var (context, page) = await BrowserTest.NewPageAsync(browser);
        await using var owner = context;

        //Act
        await page.GotoAsync(url);
        var text = await BrowserTest.WaitForTextAsync(page, "slow-done", "Slow page loaded");
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);

        //Assert
        text.Should().Be("Slow page loaded");
        (await BrowserTest.WaitForTextAsync(page, "slow-data")).Should().Be("Data: loaded after 1500 ms");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task WaitForURLAsync_follows_the_redirecting_route(Browser browser)
    {
        //Arrange
        var url = await BrowserTest.SiteUrlAsync("/redirect");
        var target = await BrowserTest.SiteUrlAsync("/redirected");
        var (context, page) = await BrowserTest.NewPageAsync(browser);
        await using var owner = context;
        await page.GotoAsync(url);

        //Act
        await page.WaitForURLAsync("**/redirected");

        //Assert
        page.Url.Should().Be(target);
        (await BrowserTest.WaitForTextAsync(page, "redirected-message")).Should().Be("You were sent here by the redirecting page.");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task WaitForURLAsync_accepts_a_pattern_and_a_predicate(Browser browser)
    {
        //Arrange
        var url = await BrowserTest.SiteUrlAsync("/redirect");
        var (context, page) = await BrowserTest.NewPageAsync(browser);
        await using var owner = context;
        await page.GotoAsync(url);

        //Act
        await page.WaitForURLAsync(new Regex("/redirected$"));
        await page.WaitForURLAsync(address => address.EndsWith("/redirected", StringComparison.Ordinal), new PageWaitForURLOptions { WaitUntil = WaitUntilState.Commit });

        //Assert
        page.Url.Should().EndWith("/redirected");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task WaitForURLAsync_times_out_with_a_message_naming_the_url(Browser browser)
    {
        //Arrange
        var url = await BrowserTest.SiteUrlAsync("/");
        var (context, page) = await BrowserTest.NewPageAsync(browser);
        await using var owner = context;
        await page.GotoAsync(url);

        //Act
        Func<Task> act = () => page.WaitForURLAsync("**/never-there", new PageWaitForURLOptions { Timeout = 300 });

        //Assert
        var thrown = await act.Should().ThrowAsync<TimeoutException>();
        thrown.Which.Message.Should().StartWith("Timeout 300ms exceeded.");
        thrown.Which.Message.Should().Contain("**/never-there");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task ReloadAsync_loads_the_document_again(Browser browser)
    {
        //Arrange
        var url = await BrowserTest.SiteUrlAsync("/environment");
        var (context, page) = await BrowserTest.NewPageAsync(browser);
        await using var owner = context;
        await page.GotoAsync(url);
        await page.EvaluateAsync("() => { window.playTestMarker = 'before reload'; }");

        //Act
        var response = await page.ReloadAsync();
        var marker = await page.EvaluateAsync<string>("typeof window.playTestMarker === 'undefined' ? null : window.playTestMarker");

        //Assert
        // Firefox revalidates the cached document on a reload and its protocol reports the server's 304; the response
        // is the stored document's, as on Chrome and Edge (the ControlGallery comparison asserts 200).
        response.Status.Should().Be(200);
        response.StatusText.Should().Be("OK");
        response.Url.Should().Be(url);
        marker.Should().BeNull();
        page.Url.Should().Be(url);
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task GoBackAsync_and_GoForwardAsync_move_through_the_documents(Browser browser)
    {
        //Arrange
        var first = await BrowserTest.SiteUrlAsync("/forms");
        var second = await BrowserTest.SiteUrlAsync("/environment");
        var (context, page) = await BrowserTest.NewPageAsync(browser);
        await using var owner = context;
        await page.GotoAsync(first);
        await page.GotoAsync(second);

        //Act
        var back = await page.GoBackAsync();
        var urlAfterBack = page.Url;
        var forward = await page.GoForwardAsync();

        //Assert
        back.Status.Should().Be(200);
        back.Url.Should().Be(first);
        urlAfterBack.Should().Be(first);
        forward.Url.Should().Be(second);
        page.Url.Should().Be(second);
        await BrowserTest.WaitForTitleAsync(page, "Environment - PlayTest Site");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task GoBackAsync_without_history_returns_null(Browser browser)
    {
        //Arrange
        var (context, page) = await BrowserTest.NewPageAsync(browser);
        await using var owner = context;

        //Act
        var back = await page.GoBackAsync();
        var forward = await page.GoForwardAsync();

        //Assert
        back.Should().BeNull();
        forward.Should().BeNull();
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task GotoAsync_times_out_with_a_readable_message(Browser browser)
    {
        //Arrange
        var slow = await BrowserTest.SiteUrlAsync("/api/network/slow?ms=5000");
        var (context, page) = await BrowserTest.NewPageAsync(browser);
        await using var owner = context;

        //Act
        Func<Task> act = () => page.GotoAsync(slow, new PageGotoOptions { Timeout = 500 });

        //Assert
        var thrown = await act.Should().ThrowAsync<TimeoutException>();
        thrown.Which.Message.Should().StartWith("Timeout 500ms exceeded.");
        thrown.Which.Message.Should().Contain("Call log:");
        thrown.Which.Message.Should().Contain("navigating to \"" + slow + "\", waiting until \"load\"");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task GotoAsync_to_a_refused_address_fails(Browser browser)
    {
        //Arrange
        var refused = SmokeSite.RefusedUrl();
        var (context, page) = await BrowserTest.NewPageAsync(browser);
        await using var owner = context;

        //Act
        Func<Task> act = () => page.GotoAsync(refused, new PageGotoOptions { Timeout = 10000 });

        //Assert
        (await act.Should().ThrowAsync<PlayTestException>()).Which.Message.Should().Contain(refused);
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task GotoAsync_resolves_a_relative_address_against_the_base_url(Browser browser)
    {
        //Arrange
        var site = await PlayTestSite.GetAsync();
        var (context, page) = await BrowserTest.NewPageAsync(browser, new BrowserNewContextOptions { BaseURL = site.BaseUrl + "/" });
        await using var owner = context;

        //Act
        var response = await page.GotoAsync("/environment");

        //Assert
        response.Url.Should().Be(site.Url("/environment"));
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task WaitForLoadStateAsync_returns_at_once_for_a_reached_state(Browser browser)
    {
        //Arrange
        var url = await BrowserTest.SiteUrlAsync("/");
        var (context, page) = await BrowserTest.NewPageAsync(browser);
        await using var owner = context;
        await page.GotoAsync(url);

        //Act
        await page.WaitForLoadStateAsync();
        await page.WaitForLoadStateAsync(LoadState.DOMContentLoaded);
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);

        //Assert
        page.Url.Should().Be(url);
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task TitleAsync_and_Url_of_a_new_page_are_blank(Browser browser)
    {
        //Arrange
        var (context, page) = await BrowserTest.NewPageAsync(browser);
        await using var owner = context;

        //Act
        var title = await page.TitleAsync();

        //Assert
        title.Should().BeEmpty();
        page.Url.Should().Be("about:blank");
    }
}
