using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Tests.Support;
using SilverAssertions;
using Xunit;
using static CodeBrix.WebPlatform.PlayTest.Assertions;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Network;

/// <summary>
/// The interception pipeline: fulfil, abort, continue and fall back; glob, regular-expression and predicate matching;
/// page routes before context routes, newer before older; Times; unrouting; a delayed answer; a handler that fails.
/// </summary>
[Trait("Category", "Integration")]
public class RouteImplTests
{
    private const string Fast = "**/api/network/fast";

    private static Task ClickFastAsync(IPage page) => page.GetByTestId("call-fast").ClickAsync();

    private static Task ExpectFastAsync(IPage page, string text) => Expect(page.GetByTestId("result-fast")).ToHaveTextAsync(text);

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task FulfillAsync_answers_with_the_test_json_and_the_page_shows_it(Browser browser)
    {
        //Arrange
        var (context, page) = await RequestImplTests.NetworkAsync(browser);
        await using var owner = context;
        await page.RouteAsync(Fast, route => route.FulfillAsync(new() { Json = new { message = "routed", count = 7 } }));

        //Act
        var response = await page.RunAndWaitForResponseAsync(() => ClickFastAsync(page), Fast);

        //Assert
        await ExpectFastAsync(page, "routed #7");
        response.Status.Should().Be(200);
        response.Headers["content-type"].Should().Be("application/json");
        (await response.JsonAsync()).Value.GetProperty("count").GetInt32().Should().Be(7);
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task FulfillAsync_with_a_status_body_content_type_and_headers(Browser browser)
    {
        //Arrange
        var (context, page) = await RequestImplTests.NetworkAsync(browser);
        await using var owner = context;
        await page.RouteAsync(Fast, route => route.FulfillAsync(new()
        {
            Status = 404,
            ContentType = "application/problem+json",
            Body = "{\"title\":\"Routed away\",\"status\":404,\"code\":\"not_found\"}",
            Headers = new Dictionary<string, string> { ["X-Routed"] = "yes" },
        }));

        //Act
        var response = await page.RunAndWaitForResponseAsync(() => ClickFastAsync(page), Fast);

        //Assert
        await ExpectFastAsync(page, "error 404 not_found: Routed away");
        response.Status.Should().Be(404);
        response.StatusText.Should().Be("Not Found");
        response.Headers["x-routed"].Should().Be("yes");
        (await response.TextAsync()).Should().Contain("Routed away");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task AbortAsync_fails_the_request_with_a_network_error(Browser browser)
    {
        //Arrange
        var (context, page) = await RequestImplTests.NetworkAsync(browser);
        await using var owner = context;
        await page.RouteAsync(Fast, route => route.AbortAsync());
        var failed = new TaskCompletionSource<IRequest>(TaskCreationOptions.RunContinuationsAsynchronously);
        page.RequestFailed += (_, r) => failed.TrySetResult(r);

        //Act
        await ClickFastAsync(page);
        var request = await failed.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        //Assert
        request.Failure.Should().NotBeNullOrEmpty();
        request.ExistingResponse.Should().BeNull();
        (await request.ResponseAsync()).Should().BeNull();
        await Expect(page.GetByTestId("result-fast")).ToContainTextAsync("error");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task AbortAsync_with_an_unknown_code_fails_at_the_call(Browser browser)
    {
        //Arrange
        var (context, page) = await RequestImplTests.NetworkAsync(browser);
        await using var owner = context;
        var refused = new TaskCompletionSource<Exception>(TaskCreationOptions.RunContinuationsAsynchronously);
        await page.RouteAsync(Fast, async route =>
        {
            try
            {
                await route.AbortAsync("no-such-code");
            }
            catch (Exception ex)
            {
                refused.TrySetResult(ex);
                await route.AbortAsync(RequestAbortErrorCode.ConnectionRefused);
            }
        });

        //Act
        await ClickFastAsync(page);
        var error = await refused.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        //Assert
        error.Should().BeOfType<PlayTestException>().Which.Message.Should().Be("Unknown error code: no-such-code");
        await Expect(page.GetByTestId("result-fast")).ToContainTextAsync("error");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task ContinueAsync_with_headers_reaches_the_server(Browser browser)
    {
        //Arrange
        var (context, page) = await BrowserTest.NewPageAsync(browser);
        await using var owner = context;
        await page.RouteAsync("**/api/test/request-headers", route =>
        {
            var headers = new Dictionary<string, string>(route.Request.Headers) { ["x-playtest-routed"] = "continued" };
            return route.ContinueAsync(new() { Headers = headers });
        });

        //Act
        var response = await page.GotoAsync(await BrowserTest.SiteUrlAsync("/api/test/request-headers"));
        var seen = (await response.JsonAsync()).Value;

        //Assert
        seen.GetProperty("x-playtest-routed").GetString().Should().Be("continued");
        response.Request.Headers["x-playtest-routed"].Should().Be("continued");
        (await response.Request.HeaderValueAsync("x-playtest-routed")).Should().Be("continued");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task Newer_page_routes_run_first_then_older_ones_then_the_context_routes(Browser browser)
    {
        //Arrange
        var (context, page) = await RequestImplTests.NetworkAsync(browser);
        await using var owner = context;
        var order = new ConcurrentQueue<string>();
        await context.RouteAsync(Fast, route => { order.Enqueue("context"); return route.FulfillAsync(new() { Json = new { message = "context", count = 3 } }); });
        await page.RouteAsync(Fast, route => { order.Enqueue("page, older"); return route.FallbackAsync(); });
        await page.RouteAsync(Fast, route => { order.Enqueue("page, newer"); return route.FallbackAsync(); });

        //Act
        await ClickFastAsync(page);

        //Assert
        await ExpectFastAsync(page, "context #3");
        order.ToArray().Should().Equal("page, newer", "page, older", "context");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task FallbackAsync_passes_its_changes_on_and_the_network_answers_when_no_route_does(Browser browser)
    {
        //Arrange
        var (context, page) = await BrowserTest.NewPageAsync(browser);
        await using var owner = context;
        await page.RouteAsync("**/api/test/request-headers", route =>
            route.FallbackAsync(new() { Headers = new Dictionary<string, string>(route.Request.Headers) { ["x-playtest-fallback"] = "passed" } }));

        //Act
        var response = await page.GotoAsync(await BrowserTest.SiteUrlAsync("/api/test/request-headers"));

        //Assert
        response.Status.Should().Be(200);
        (await response.JsonAsync()).Value.GetProperty("x-playtest-fallback").GetString().Should().Be("passed");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task Times_lets_a_route_run_only_that_often(Browser browser)
    {
        //Arrange
        var (context, page) = await RequestImplTests.NetworkAsync(browser);
        await using var owner = context;
        await page.RouteAsync(Fast, route => route.FulfillAsync(new() { Json = new { message = "once", count = 1 } }), new() { Times = 1 });

        //Act
        await ClickFastAsync(page);
        await ExpectFastAsync(page, "once #1");
        await ClickFastAsync(page);

        //Assert
        await Expect(page.GetByTestId("result-fast")).ToHaveTextAsync(new Regex("^fast #\\d+$"));
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task UnrouteAsync_and_disposing_the_route_stop_it(Browser browser)
    {
        //Arrange
        var (context, page) = await RequestImplTests.NetworkAsync(browser);
        await using var owner = context;
        Func<IRoute, Task> handler = route => route.FulfillAsync(new() { Json = new { message = "routed", count = 1 } });
        var registration = await page.RouteAsync(new Regex("/api/network/fast$"), route => route.FulfillAsync(new() { Json = new { message = "regex", count = 2 } }));
        await page.RouteAsync(Fast, handler);

        //Act
        await page.UnrouteAsync(Fast, handler);
        await ClickFastAsync(page);
        await ExpectFastAsync(page, "regex #2");
        await registration.DisposeAsync();
        await ClickFastAsync(page);

        //Assert
        await Expect(page.GetByTestId("result-fast")).ToHaveTextAsync(new Regex("^fast #\\d+$"));
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task A_predicate_route_and_UnrouteAllAsync(Browser browser)
    {
        //Arrange
        var (context, page) = await RequestImplTests.NetworkAsync(browser);
        await using var owner = context;
        await page.RouteAsync(url => url.EndsWith("/api/network/fast", StringComparison.Ordinal), route => route.FulfillAsync(new() { Json = new { message = "predicate", count = 5 } }));

        //Act
        await ClickFastAsync(page);
        await ExpectFastAsync(page, "predicate #5");
        await page.UnrouteAllAsync(new() { Behavior = UnrouteBehavior.Wait });
        await ClickFastAsync(page);

        //Assert
        await Expect(page.GetByTestId("result-fast")).ToHaveTextAsync(new Regex("^fast #\\d+$"));
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task A_handler_that_waits_before_answering_delays_the_response(Browser browser)
    {
        //Arrange
        var (context, page) = await RequestImplTests.NetworkAsync(browser);
        await using var owner = context;
        await page.RouteAsync(Fast, async route =>
        {
            await Task.Delay(800);
            await route.FulfillAsync(new() { Json = new { message = "late", count = 8 } });
        });
        var clock = Stopwatch.StartNew();

        //Act
        await ClickFastAsync(page);
        await ExpectFastAsync(page, "late #8");

        //Assert
        clock.ElapsedMilliseconds.Should().BeGreaterThanOrEqualTo(700);
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task A_delayed_continue_reaches_the_network(Browser browser)
    {
        //Arrange
        var (context, page) = await RequestImplTests.NetworkAsync(browser);
        await using var owner = context;
        await context.RouteAsync(Fast, async route =>
        {
            await Task.Delay(500);
            await route.ContinueAsync();
        });

        //Act
        var response = await page.RunAndWaitForResponseAsync(() => ClickFastAsync(page), Fast);

        //Assert
        response.Status.Should().Be(200);
        await Expect(page.GetByTestId("result-fast")).ToHaveTextAsync(new Regex("^fast #\\d+$"));
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task A_handler_that_throws_lets_the_request_go_on(Browser browser)
    {
        //Arrange
        var (context, page) = await RequestImplTests.NetworkAsync(browser);
        await using var owner = context;
        await page.RouteAsync(Fast, (Func<IRoute, Task>)(_ => throw new InvalidOperationException("the handler broke")));

        //Act
        await ClickFastAsync(page);

        //Assert
        await Expect(page.GetByTestId("result-fast")).ToHaveTextAsync(new Regex("^fast #\\d+$"));
        context.Events.Snapshot().Should().Contain(e => e.Name == "route handler failed" && e.Target.Contains("the handler broke"));
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task Answering_a_route_twice_fails(Browser browser)
    {
        //Arrange
        var (context, page) = await RequestImplTests.NetworkAsync(browser);
        await using var owner = context;
        var second = new TaskCompletionSource<Exception>(TaskCreationOptions.RunContinuationsAsynchronously);
        await page.RouteAsync(Fast, async route =>
        {
            await route.FulfillAsync(new() { Json = new { message = "first", count = 1 } });
            try
            {
                await route.ContinueAsync();
                second.TrySetResult(null);
            }
            catch (Exception ex)
            {
                second.TrySetResult(ex);
            }
        });

        //Act
        await ClickFastAsync(page);
        var error = await second.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        //Assert
        error.Should().BeOfType<PlayTestException>().Which.Message.Should().Be("Route is already handled!");
        await ExpectFastAsync(page, "first #1");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task A_context_route_sees_every_page_also_a_page_made_later(Browser browser)
    {
        //Arrange
        var context = await BrowserTest.NewContextAsync(browser);
        await using var owner = context;
        await context.RouteAsync("**/api/test/request-headers", route => route.FulfillAsync(new() { Body = "routed for the context", ContentType = "text/plain" }));
        var page = await context.NewPageAsync();

        //Act
        var response = await page.GotoAsync(await BrowserTest.SiteUrlAsync("/api/test/request-headers"));

        //Assert
        (await response.TextAsync()).Should().Be("routed for the context");
        (await page.ContentAsync()).Should().Contain("routed for the context");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task A_storage_page_is_neither_routed_nor_seen_and_its_storage_is_written(Browser browser)
    {
        //Arrange
        var context = await BrowserTest.NewContextAsync(browser);
        await using var owner = context;
        var routed = new ConcurrentQueue<string>();
        var seen = new ConcurrentQueue<string>();
        await context.RouteAsync("**/*", route => { routed.Enqueue(route.Request.Url); return route.ContinueAsync(); });
        context.Request += (_, r) => seen.Enqueue(r.Url);
        var origin = new Uri(await BrowserTest.SiteUrlAsync("/")).GetLeftPart(UriPartial.Authority);
        var state = "{\"cookies\":[],\"origins\":[{\"origin\":\"" + origin + "\",\"localStorage\":[{\"name\":\"playtest.preference\",\"value\":\"blue\"}]}]}";

        var file = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "codebrix-playtest-route-state-" + Guid.NewGuid().ToString("N") + ".json");
        await System.IO.File.WriteAllTextAsync(file, state, TestContext.Current.CancellationToken);

        //Act
        try
        {
            await context.SetStorageStateAsync(file);
        }
        finally
        {
            System.IO.File.Delete(file);
        }
        await context.BrowserImpl.Dispatcher.DrainAsync();
        var page = await context.NewPageAsync();
        await page.GotoAsync(await BrowserTest.SiteUrlAsync("/state"));

        //Assert
        await Expect(page.GetByTestId("preference-value")).ToHaveTextAsync("Preference: blue");
        routed.Should().Contain(await BrowserTest.SiteUrlAsync("/state"));
        seen.Should().Contain(await BrowserTest.SiteUrlAsync("/state"));
        routed.Should().NotContain(origin + "/");
        seen.Should().NotContain(origin + "/");
    }
}
