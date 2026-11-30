using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Engine;
using CodeBrix.WebPlatform.PlayTest.Tests.Support;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Network;

/// <summary>Requests as the page and the context report them: method, URL, headers, body, resource type, navigation, redirects, the recent list.</summary>
[Trait("Category", "Integration")]
public class RequestImplTests
{
    internal static Task<(BrowserContextImpl Context, PageImpl Page)> NetworkAsync(Browser browser, BrowserNewContextOptions options = null)
        => BrowserTest.OpenAsync(browser, "/network", "Network", options);

    internal static Task ClickFastAsync(IPage page) => page.GetByTestId("call-fast").ClickAsync();

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task Request_event_reports_a_fetch_with_its_method_url_type_and_headers(Browser browser)
    {
        //Arrange
        var (context, page) = await NetworkAsync(browser);
        await using var owner = context;

        //Act
        var request = await page.RunAndWaitForRequestAsync(() => ClickFastAsync(page), "**/api/network/fast");

        //Assert
        request.Method.Should().Be("GET");
        request.Url.Should().Be(await BrowserTest.SiteUrlAsync("/api/network/fast"));
        request.ResourceType.Should().Be("fetch");
        request.IsNavigationRequest.Should().BeFalse();
        request.Headers["accept"].Should().Be("application/json");
        request.PostData.Should().BeNull();
        request.PostDataBuffer.Should().BeNull();
        request.PostDataJSON().Should().BeNull();
        request.Failure.Should().BeNull();
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task PostData_and_PostDataJSON_carry_the_body_of_a_post(Browser browser)
    {
        //Arrange
        var (context, page) = await NetworkAsync(browser);
        await using var owner = context;
        await page.GetByTestId("echo-text").FillAsync("hello network");

        //Act
        var request = await page.RunAndWaitForRequestAsync(() => page.GetByTestId("call-echo").ClickAsync(), "**/api/network/echo");

        //Assert
        request.Method.Should().Be("POST");
        request.PostData.Should().Be("{\"text\":\"hello network\"}");
        System.Text.Encoding.UTF8.GetString(request.PostDataBuffer).Should().Be(request.PostData);
        request.PostDataJSON().Value.GetProperty("text").GetString().Should().Be("hello network");
        (await request.HeaderValueAsync("X-Requested-With")).Should().Be("PlayTestSite");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task A_navigation_is_a_document_request_that_is_a_navigation_request(Browser browser)
    {
        //Arrange
        var (context, page) = await BrowserTest.NewPageAsync(browser);
        await using var owner = context;
        var url = await BrowserTest.SiteUrlAsync("/network");

        //Act
        var request = await page.RunAndWaitForRequestAsync(() => page.GotoAsync(url), "**/network");

        //Assert
        request.IsNavigationRequest.Should().BeTrue();
        request.ResourceType.Should().Be("document");
        request.Url.Should().Be(url);
        (await request.ResponseAsync()).Status.Should().Be(200);
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task Context_and_page_events_report_the_same_request_through_its_life(Browser browser)
    {
        //Arrange
        var (context, page) = await NetworkAsync(browser);
        await using var owner = context;
        var seen = new ConcurrentQueue<string>();
        IRequest fromContext = null;
        context.Request += (_, r) => { if (r.Url.EndsWith("/api/network/fast", StringComparison.Ordinal)) { fromContext = r; seen.Enqueue("context request"); } };
        page.Request += (_, r) => { if (r.Url.EndsWith("/api/network/fast", StringComparison.Ordinal)) { seen.Enqueue("page request"); } };
        context.Response += (_, r) => { if (r.Url.EndsWith("/api/network/fast", StringComparison.Ordinal)) { seen.Enqueue("context response"); } };
        page.Response += (_, r) => { if (r.Url.EndsWith("/api/network/fast", StringComparison.Ordinal)) { seen.Enqueue("page response"); } };
        context.RequestFinished += (_, r) => { if (r.Url.EndsWith("/api/network/fast", StringComparison.Ordinal)) { seen.Enqueue("context finished"); } };

        //Act
        var finished = await page.RunAndWaitForRequestFinishedAsync(() => ClickFastAsync(page), new() { Predicate = r => r.Url.EndsWith("/api/network/fast", StringComparison.Ordinal) });
        await context.BrowserImpl.Dispatcher.DrainAsync();

        //Assert
        finished.Should().BeSameAs(fromContext);
        seen.ToArray().Should().Equal("context request", "page request", "context response", "page response", "context finished");
        finished.ExistingResponse.Should().BeSameAs(await finished.ResponseAsync());
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task A_redirect_links_the_requests_of_the_chain(Browser browser)
    {
        //Arrange
        var (context, page) = await BrowserTest.NewPageAsync(browser);
        await using var owner = context;
        var start = await BrowserTest.SiteUrlAsync("/api/test/redirect?to=/api/network/fast");

        //Act
        var response = await page.GotoAsync(start);

        //Assert
        response.Url.Should().Be(await BrowserTest.SiteUrlAsync("/api/network/fast"));
        var first = response.Request.RedirectedFrom;
        first.Should().NotBeNull();
        first.Url.Should().Be(start);
        first.RedirectedTo.Should().BeSameAs(response.Request);
        response.Request.RedirectedTo.Should().BeNull();
        var redirect = await first.ResponseAsync();
        redirect.Status.Should().Be(302);
        (await redirect.HeaderValueAsync("location")).Should().Be("/api/network/fast");
        Func<Task> body = () => redirect.BodyAsync();
        await body.Should().ThrowAsync<PlayTestException>().WithMessage("Response body is unavailable for redirect responses");
        (await response.JsonAsync()).Value.GetProperty("message").GetString().Should().Be("fast");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task AllHeadersAsync_has_the_headers_the_browser_sent_also_those_it_adds(Browser browser)
    {
        //Arrange
        var (context, page) = await NetworkAsync(browser);
        await using var owner = context;

        //Act
        var request = await page.RunAndWaitForRequestFinishedAsync(() => ClickFastAsync(page), new() { Predicate = r => r.Url.EndsWith("/api/network/fast", StringComparison.Ordinal) });
        var all = await request.AllHeadersAsync();
        var array = await request.HeadersArrayAsync();

        //Assert
        all["host"].Should().Be(new Uri(request.Url).Authority);
        (await request.HeaderValueAsync("HOST")).Should().Be(all["host"]);
        array.Should().Contain(h => string.Equals(h.Name, "Host", StringComparison.OrdinalIgnoreCase));
        all.Keys.Should().OnlyContain(k => k == k.ToLowerInvariant());
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task RequestsAsync_lists_the_page_requests_oldest_first(Browser browser)
    {
        //Arrange
        var (context, page) = await NetworkAsync(browser);
        await using var owner = context;
        await page.RunAndWaitForRequestFinishedAsync(() => ClickFastAsync(page), new() { Predicate = r => r.Url.EndsWith("/api/network/fast", StringComparison.Ordinal) });

        //Act
        var requests = await page.RequestsAsync();

        //Assert
        requests.First().IsNavigationRequest.Should().BeTrue();
        requests.First().Url.Should().Be(await BrowserTest.SiteUrlAsync("/network"));
        requests.Should().Contain(r => r.Url.EndsWith("/api/network/fast", StringComparison.Ordinal));
        requests.Should().Contain(r => r.ResourceType == "script");
    }
}
