using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Tests.Support;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Network;

/// <summary>Responses: status, headers, the body as bytes, text and JSON, error statuses, the navigation's response.</summary>
[Trait("Category", "Integration")]
public class ResponseImplTests
{
    private sealed class HeadersAnswer
    {
        [JsonPropertyName("requestId")]
        public int RequestId { get; set; }
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task Response_has_its_status_headers_and_json_body(Browser browser)
    {
        //Arrange
        var (context, page) = await RequestImplTests.NetworkAsync(browser);
        await using var owner = context;

        //Act
        var response = await page.RunAndWaitForResponseAsync(() => page.GetByTestId("call-headers").ClickAsync(), "**/api/network/headers");
        var json = await response.JsonAsync();
        var typed = await response.JsonAsync<HeadersAnswer>();
        var text = await response.TextAsync();
        var bytes = await response.BodyAsync();

        //Assert
        response.Status.Should().Be(200);
        response.Ok.Should().BeTrue();
        response.StatusText.Should().Be("OK");
        response.Headers["x-playtest-fixture"].Should().Be("headers");
        (await response.HeaderValueAsync("X-PlayTest-Fixture")).Should().Be("headers");
        (await response.HeaderValuesAsync("x-playtest-fixture")).Should().Equal("headers");
        (await response.AllHeadersAsync())["cache-control"].Should().Be("no-store");
        (await response.HeadersArrayAsync()).Should().Contain(h => string.Equals(h.Name, "X-PlayTest-Fixture", StringComparison.OrdinalIgnoreCase));
        json.Value.GetProperty("requestId").GetInt32().Should().Be(typed.RequestId);
        response.Headers["x-playtest-request-id"].Should().Be(typed.RequestId.ToString(System.Globalization.CultureInfo.InvariantCulture));
        text.Should().Contain("X-PlayTest-Fixture");
        bytes.Length.Should().Be(System.Text.Encoding.UTF8.GetByteCount(text));
        response.Request.Url.Should().Be(response.Url);
        (await response.FinishedAsync()).Should().BeNull();
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task TextAsync_does_not_wait_for_a_page_that_closes_meanwhile(Browser browser)
    {
        // Chrome often leaves the question for a body without an answer when the page goes away first, so several rounds of
        // several pages are closed with the question on its way.
        await using var site = await PrerenderedSite.StartAsync();
        for (int round = 0; round < 6; round++)
        {
            //Arrange
            await using var context = await BrowserTest.NewContextAsync(browser);
            var pages = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => context.NewPageAsync()));
            var responses = await Task.WhenAll(pages.Select(p => p.GotoAsync(site.Url + "never")));

            //Act
            var texts = responses.Select(r => r.TextAsync()).ToArray();
            await context.CloseAsync();
            var failures = await Task.WhenAll(texts.Select(async t => await Record.ExceptionAsync(() => t.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken))));

            //Assert
            failures.Should().OnlyContain(e => e == null || e is PlayTestException);
        }
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task An_error_status_is_a_response_not_a_failed_request(Browser browser)
    {
        //Arrange
        var (context, page) = await RequestImplTests.NetworkAsync(browser);
        await using var owner = context;
        var failed = new ConcurrentQueue<IRequest>();
        page.RequestFailed += (_, r) => failed.Enqueue(r);

        //Act
        var request = await page.RunAndWaitForRequestFinishedAsync(() => page.GetByTestId("call-fail").ClickAsync(), new() { Predicate = r => r.Url.EndsWith("/api/network/fail", StringComparison.Ordinal) });
        var response = await request.ResponseAsync();
        await context.BrowserImpl.Dispatcher.DrainAsync();

        //Assert
        response.Status.Should().Be(500);
        response.Ok.Should().BeFalse();
        request.Failure.Should().BeNull();
        (await response.JsonAsync()).Value.GetProperty("code").GetString().Should().Be("server_error");
        failed.Should().BeEmpty();
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task GotoAsync_returns_the_response_the_Response_event_reported(Browser browser)
    {
        //Arrange
        var (context, page) = await BrowserTest.NewPageAsync(browser);
        await using var owner = context;
        var url = await BrowserTest.SiteUrlAsync("/network");
        var reported = new ConcurrentQueue<IResponse>();
        page.Response += (_, r) => reported.Enqueue(r);

        //Act
        var response = await page.GotoAsync(url);
        await context.BrowserImpl.Dispatcher.DrainAsync();

        //Assert
        reported.Should().Contain(response);
        response.Request.IsNavigationRequest.Should().BeTrue();
        response.Request.ResourceType.Should().Be("document");
        (await response.TextAsync()).Should().Contain("<html");
        response.Headers["content-security-policy"].Should().Contain("default-src 'self'");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task A_404_navigation_returns_its_response_and_its_body_where_the_browser_keeps_it(Browser browser)
    {
        //Arrange
        var (context, page) = await BrowserTest.NewPageAsync(browser);
        await using var owner = context;

        //Act
        var response = await page.GotoAsync(await BrowserTest.SiteUrlAsync("/api/network/missing"));
        Func<Task<System.Text.Json.JsonElement?>> json = () => response.JsonAsync();

        //Assert
        response.Status.Should().Be(404);
        response.Request.IsNavigationRequest.Should().BeTrue();
        (await response.FinishedAsync()).Should().BeNull();
        if (browser == Browser.Firefox)
        {
            // Firefox does not display such a page and does not keep its body: a declared gap.
            await json.Should().ThrowAsync<PlayTestNotSupportedException>()
                .WithMessage(CodeBrix.WebPlatform.PlayTest.Protocols.CapabilityTable.NotSupportedMessage(CodeBrix.WebPlatform.PlayTest.Protocols.Capability.UndisplayedErrorBody, Browser.Firefox));
            return;
        }
        (await json()).Value.GetProperty("code").GetString().Should().Be("not_found");
    }
}
