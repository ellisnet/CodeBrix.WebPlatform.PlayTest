using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Tests.Support;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Engine;

/// <summary>The context's network settings: extra HTTP headers (option and later), offline (option and later).</summary>
public partial class BrowserContextImplTests
{
    /// <summary>The request headers the fixture's backend received for a navigation of the page.</summary>
    internal static async Task<JsonElement> HeadersTheServerSawAsync(IPage page)
    {
        var response = await page.GotoAsync(await BrowserTest.SiteUrlAsync("/api/test/request-headers"));
        return (await response.JsonAsync()).Value;
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task ExtraHTTPHeaders_option_reaches_the_server_with_every_request(Browser browser)
    {
        //Arrange
        var (context, page) = await BrowserTest.NewPageAsync(browser, new BrowserNewContextOptions
        {
            ExtraHTTPHeaders = new Dictionary<string, string> { ["X-PlayTest-Extra"] = "from the context" },
        });
        await using var owner = context;

        //Act
        var seen = await HeadersTheServerSawAsync(page);
        var request = await page.RunAndWaitForRequestAsync(() => page.ReloadAsync(), "**/api/test/request-headers");

        //Assert
        seen.GetProperty("x-playtest-extra").GetString().Should().Be("from the context");
        (await request.AllHeadersAsync())["x-playtest-extra"].Should().Be("from the context");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task SetExtraHTTPHeadersAsync_reaches_pages_already_open_and_a_page_header_wins(Browser browser)
    {
        //Arrange
        var (context, page) = await BrowserTest.NewPageAsync(browser);
        await using var owner = context;
        var second = await context.NewPageAsync();

        //Act
        await context.SetExtraHTTPHeadersAsync(new Dictionary<string, string> { ["X-PlayTest-Extra"] = "context", ["X-PlayTest-Context"] = "yes" });
        await page.SetExtraHTTPHeadersAsync(new Dictionary<string, string> { ["x-playtest-extra"] = "page" });
        var first = await HeadersTheServerSawAsync(page);
        var other = await HeadersTheServerSawAsync(second);

        //Assert
        first.GetProperty("x-playtest-extra").GetString().Should().Be("page");
        first.GetProperty("x-playtest-context").GetString().Should().Be("yes");
        other.GetProperty("x-playtest-extra").GetString().Should().Be("context");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task Offline_option_and_SetOfflineAsync_take_the_context_off_and_on_the_network(Browser browser)
    {
        //Arrange
        var url = await BrowserTest.SiteUrlAsync("/api/network/fast");
        var (context, page) = await BrowserTest.NewPageAsync(browser, new BrowserNewContextOptions { Offline = true });
        await using var owner = context;

        //Act
        Func<Task> offline = () => page.GotoAsync(url);
        await offline.Should().ThrowAsync<PlayTestException>();
        var onLineWhileOff = await page.EvaluateAsync<bool>("() => navigator.onLine");
        await context.SetOfflineAsync(false);
        var response = await page.GotoAsync(url);
        await context.SetOfflineAsync(true);

        //Assert
        onLineWhileOff.Should().BeFalse();
        response.Status.Should().Be(200);
        (await page.EvaluateAsync<bool>("() => navigator.onLine")).Should().BeFalse();
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task An_extra_header_without_a_value_is_refused(Browser browser)
    {
        //Arrange
        var context = await BrowserTest.NewContextAsync(browser);
        await using var owner = context;

        //Act
        Func<Task> act = () => context.SetExtraHTTPHeadersAsync(new Dictionary<string, string> { ["X-Empty"] = null });

        //Assert
        await act.Should().ThrowAsync<ArgumentException>();
    }
}
