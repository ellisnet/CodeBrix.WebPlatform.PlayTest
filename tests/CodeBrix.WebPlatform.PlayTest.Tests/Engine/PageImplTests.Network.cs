using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Tests.Support;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Engine;

/// <summary>The page's network waits (glob, regular expression, predicate, time limit) and GotoAsync's Referer.</summary>
public partial class PageImplTests
{
    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task WaitForRequestAsync_and_WaitForResponseAsync_take_a_regex_or_a_predicate(Browser browser)
    {
        //Arrange
        var (context, page) = await BrowserTest.OpenAsync(browser, "/network", "Network");
        await using var owner = context;
        var request = page.WaitForRequestAsync(new Regex("/api/network/headers$"));
        var response = page.WaitForResponseAsync(r => r.Url.EndsWith("/api/network/headers", StringComparison.Ordinal) && r.Status == 200);

        //Act
        await page.GetByTestId("call-headers").ClickAsync();

        //Assert
        (await request).Url.Should().EndWith("/api/network/headers");
        (await response).Request.Should().BeSameAs(await request);
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task WaitForResponseAsync_times_out_with_the_familiar_message(Browser browser)
    {
        //Arrange
        var (context, page) = await BrowserTest.NewPageAsync(browser);
        await using var owner = context;

        //Act
        Func<Task> act = () => page.WaitForResponseAsync("**/never", new() { Timeout = 300 });

        //Assert
        (await act.Should().ThrowAsync<TimeoutException>()).Which.Message.Should().Contain("Timeout 300ms exceeded").And.Contain("\"response\"");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task A_request_wait_ends_when_the_page_closes(Browser browser)
    {
        //Arrange
        var (context, page) = await BrowserTest.NewPageAsync(browser);
        await using var owner = context;
        var waiting = page.WaitForRequestAsync("**/never");

        //Act
        await page.CloseAsync();

        //Assert
        await FluentActions.Awaiting(() => waiting).Should().ThrowAsync<PlayTestException>().WithMessage("*closed*");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task GotoAsync_sends_the_Referer_it_is_given(Browser browser)
    {
        //Arrange
        var (context, page) = await BrowserTest.NewPageAsync(browser);
        await using var owner = context;
        const string referer = "http://referrer.example/from/here?query=1";

        //Act
        var response = await page.GotoAsync(await BrowserTest.SiteUrlAsync("/api/test/request-headers"), new() { Referer = referer });
        var seen = (await response.JsonAsync()).Value;
        var after = await BrowserContextImplTests.HeadersTheServerSawAsync(page);

        //Assert
        seen.GetProperty("referer").GetString().Should().Be(referer);
        after.TryGetProperty("referer", out _).Should().BeFalse();
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task GotoAsync_refuses_a_Referer_that_differs_from_the_extra_header(Browser browser)
    {
        //Arrange
        var (context, page) = await BrowserTest.NewPageAsync(browser);
        await using var owner = context;
        await page.SetExtraHTTPHeadersAsync(new Dictionary<string, string> { ["Referer"] = "http://one.example/" });

        //Act
        Func<Task> act = async () => await page.GotoAsync(await BrowserTest.SiteUrlAsync("/api/network/fast"), new() { Referer = "http://two.example/" });

        //Assert
        await act.Should().ThrowAsync<PlayTestException>().WithMessage("\"referer\" is already specified as extra HTTP header");
    }
}
