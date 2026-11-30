using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
#if PLAYWRIGHT
using Microsoft.Playwright;
using PlayTestException = Microsoft.Playwright.PlaywrightException;
#else
using CodeBrix.WebPlatform.PlayTest;
#endif
using SilverAssertions;
using Xunit;

namespace ControlGallery.Tests;

/// <summary>
/// The Network page: waiting for requests and responses and reading their method, headers, body and status; failing
/// and slow endpoints; routes that fulfil, abort or hold back a request; console messages and page errors; WebSocket
/// frames; and two signed-in users who see each other's chat messages live (SignalR).
/// </summary>
[Collection(GalleryCollection.Name)]
public sealed class NetworkTests(GalleryFixture fixture) : ApplicationTests(fixture)
{
    private ILocator Status => Id("network-status");

    [Fact]
    public async Task RunAndWaitForResponseAsync_returns_the_answer_of_a_backend_call()
    {
        await Page.GotoAsync("/network");

        var response = await Page.RunAndWaitForResponseAsync(
            () => Page.GetByRole(AriaRole.Button, new() { Name = "Fetch fast JSON" }).ClickAsync(), "**/api/network/fast");

        response.Status.Should().Be(200);
        response.Ok.Should().BeTrue();
        response.Url.Should().Be(BaseUrl + "/api/network/fast");
        response.Headers["content-type"].Should().StartWith("application/json");
        var json = (await response.JsonAsync()).Value;
        json.GetProperty("message").GetString().Should().Be("fast");
        json.GetProperty("count").GetInt32().Should().Be(1);
        response.Request.Method.Should().Be("GET");
        await Expect(Id("result-fast")).ToHaveTextAsync("fast #1");
    }

    [Fact]
    public async Task RunAndWaitForRequestAsync_returns_a_post_with_its_headers_and_body()
    {
        await Page.GotoAsync("/network");
        await Page.GetByLabel("Echo text").FillAsync("over the wire");

        var request = await Page.RunAndWaitForRequestAsync(
            () => Page.GetByRole(AriaRole.Button, new() { Name = "Post echo" }).ClickAsync(),
            r => r.Url.EndsWith("/api/network/echo", StringComparison.Ordinal));

        request.Method.Should().Be("POST");
        request.PostData.Should().Contain("over the wire");
        request.PostDataJSON().Value.GetProperty("text").GetString().Should().Be("over the wire");
        (await request.HeaderValueAsync("x-requested-with")).Should().Be("ControlGallery");
        var response = await request.ResponseAsync();
        (await response.TextAsync()).Should().Contain("\"length\":13");
        await Expect(Id("result-echo")).ToHaveTextAsync("over the wire (13 characters, echo #1)");
    }

    [Fact]
    public async Task Response_headers_are_read_one_by_one_and_all_together()
    {
        await Page.GotoAsync("/network");

        var response = await Page.RunAndWaitForResponseAsync(
            () => Page.GetByRole(AriaRole.Button, new() { Name = "Call headers endpoint" }).ClickAsync(), "**/api/network/headers");

        (await response.HeaderValueAsync("X-Gallery-Demo")).Should().Be("headers");
        (await response.HeaderValueAsync("x-gallery-request-id")).Should().Be("1");
        var all = await response.AllHeadersAsync();
        all["cache-control"].Should().Be("no-store");
        (await response.HeadersArrayAsync()).Select(h => h.Name.ToLowerInvariant()).Should().Contain("x-gallery-demo");
        await Expect(Id("result-headers")).ToHaveTextAsync("request 1 with X-Gallery-Demo, X-Gallery-Request-Id, Cache-Control");
    }

    [Fact]
    public async Task Failing_endpoints_answer_500_and_404_and_the_page_shows_why()
    {
        await Page.GotoAsync("/network");

        var failed = await Page.RunAndWaitForResponseAsync(
            () => Page.GetByRole(AriaRole.Button, new() { Name = "Call failing endpoint" }).ClickAsync(), "**/api/network/fail");
        failed.Status.Should().Be(500);
        failed.Ok.Should().BeFalse();
        (await failed.JsonAsync()).Value.GetProperty("code").GetString().Should().Be("server_error");
        await Expect(Id("result-fail")).ToHaveTextAsync("error 500 server_error: The call failed on purpose.");

        var missing = await Page.RunAndWaitForResponseAsync(
            () => Page.GetByRole(AriaRole.Button, new() { Name = "Call missing endpoint" }).ClickAsync(), "**/api/network/missing");
        missing.Status.Should().Be(404);
        await Expect(Id("result-missing")).ToHaveTextAsync("error 404 not_found: There is nothing at this address.");
    }

    [Fact]
    public async Task A_slow_endpoint_shows_its_waiting_state_until_it_answers()
    {
        await Page.GotoAsync("/network");
        await Page.GetByLabel("Delay in milliseconds").FillAsync("1200");

        await Page.GetByRole(AriaRole.Button, new() { Name = "Call slow endpoint" }).ClickAsync();

        await Expect(Id("result-slow")).ToHaveTextAsync("waiting...");
        await Expect(Id("result-slow")).ToHaveTextAsync("waited 1200 ms");
    }

    [Fact]
    public async Task RouteAsync_fulfils_a_call_with_an_answer_of_the_test()
    {
        await Page.RouteAsync("**/api/network/fast", route => route.FulfillAsync(new()
        {
            Status = 200,
            ContentType = "application/json",
            Body = "{\"message\":\"from the test\",\"count\":42}",
        }));
        await Page.GotoAsync("/network");

        await Page.GetByRole(AriaRole.Button, new() { Name = "Fetch fast JSON" }).ClickAsync();

        await Expect(Id("result-fast")).ToHaveTextAsync("from the test #42");
        (await BackendStateAsync()).GetProperty("fastCount").GetInt32().Should().Be(0);

        await Page.UnrouteAllAsync();
        await Page.GetByRole(AriaRole.Button, new() { Name = "Fetch fast JSON" }).ClickAsync();
        await Expect(Id("result-fast")).ToHaveTextAsync("fast #1");
    }

    [Fact]
    public async Task RouteAsync_fulfils_with_json_and_a_status_of_the_test()
    {
        await Page.RouteAsync("**/api/network/fail", route => route.FulfillAsync(new()
        {
            Status = 503,
            Json = new { title = "Closed for the test.", status = 503, code = "unavailable" },
        }));
        await Page.GotoAsync("/network");

        await Page.GetByRole(AriaRole.Button, new() { Name = "Call failing endpoint" }).ClickAsync();

        await Expect(Id("result-fail")).ToHaveTextAsync("error 503 unavailable: Closed for the test.");
    }

    [Fact]
    public async Task RouteAsync_aborts_a_call_and_the_page_reports_the_failure()
    {
        var failed = new List<IRequest>();
        Page.RequestFailed += (_, request) => failed.Add(request);
        await Page.RouteAsync("**/api/network/fast", route => route.AbortAsync());
        await Page.GotoAsync("/network");

        await Page.GetByRole(AriaRole.Button, new() { Name = "Fetch fast JSON" }).ClickAsync();

        await Expect(Id("result-fast")).ToContainTextAsync("error");
        failed.Should().Contain(r => r.Url.EndsWith("/api/network/fast", StringComparison.Ordinal));
        failed.First(r => r.Url.EndsWith("/api/network/fast", StringComparison.Ordinal)).Failure.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task RouteAsync_holds_a_call_back_until_the_test_lets_it_continue()
    {
        var release = new TaskCompletionSource();
        await Page.RouteAsync("**/api/network/fast", async route =>
        {
            await release.Task;
            await route.ContinueAsync();
        });
        await Page.GotoAsync("/network");

        await Page.RunAndWaitForRequestAsync(
            () => Page.GetByRole(AriaRole.Button, new() { Name = "Fetch fast JSON" }).ClickAsync(), "**/api/network/fast");
        await Expect(Id("result-fast")).ToBeEmptyAsync();
        release.SetResult();

        await Expect(Id("result-fast")).ToHaveTextAsync("fast #1");
    }

    [Fact]
    public async Task Request_and_Response_events_see_every_call()
    {
        var requests = new List<string>();
        var responses = new List<int>();
        Page.Request += (_, request) => requests.Add(request.Method + " " + new Uri(request.Url).AbsolutePath);
        Page.Response += (_, response) =>
        {
            if (response.Url.EndsWith("/api/network/missing", StringComparison.Ordinal))
            {
                responses.Add(response.Status);
            }
        };
        await Page.GotoAsync("/network");

        await Page.RunAndWaitForRequestFinishedAsync(() => Page.GetByRole(AriaRole.Button, new() { Name = "Call missing endpoint" }).ClickAsync(),
            new() { Predicate = r => r.Url.EndsWith("/api/network/missing", StringComparison.Ordinal) });

        requests.Should().Contain("GET /network");
        requests.Should().Contain("GET /api/network/missing");
        responses.Should().Equal(404);
        (await Page.RequestsAsync()).Select(r => new Uri(r.Url).AbsolutePath).Should().Contain("/api/network/missing");
    }

    [Fact]
    public async Task Console_messages_arrive_with_their_level()
    {
        var seen = new List<string>();
        Page.Console += (_, message) => seen.Add(message.Type + ": " + message.Text);
        await Page.GotoAsync("/network");

        var warning = await Page.RunAndWaitForConsoleMessageAsync(
            () => Page.GetByRole(AriaRole.Button, new() { Name = "Warning to console" }).ClickAsync(),
            new() { Predicate = m => m.Text == "Gallery warning line" });
        warning.Type.Should().Be("warning");
        warning.Page.Should().BeSameAs(Page);

        await Page.GetByRole(AriaRole.Button, new() { Name = "Log to console" }).ClickAsync();
        await Page.GetByRole(AriaRole.Button, new() { Name = "Info to console" }).ClickAsync();
        var error = await Page.RunAndWaitForConsoleMessageAsync(
            () => Page.GetByRole(AriaRole.Button, new() { Name = "Error to console" }).ClickAsync(),
            new() { Predicate = m => m.Text == "Gallery error line" });
        error.Type.Should().Be("error");

        seen.Should().Contain(new[] { "warning: Gallery warning line", "log: Gallery log line", "info: Gallery info line", "error: Gallery error line" });
        (await Page.ConsoleMessagesAsync()).Select(m => m.Text).Should().Contain("Gallery info line");
    }

    [Fact]
    public async Task An_uncaught_error_of_the_page_is_reported_as_a_page_error()
    {
        var raised = new TaskCompletionSource<string>();
        Page.PageError += (_, error) => raised.TrySetResult(error);
        await Page.GotoAsync("/network");

        await Page.GetByRole(AriaRole.Button, new() { Name = "Throw an uncaught error" }).ClickAsync();

        var error = await raised.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        error.Should().Contain("An uncaught error, thrown on purpose");
        (await Page.PageErrorsAsync()).Should().Contain(e => e.Contains("An uncaught error, thrown on purpose"));
        await Page.GetByRole(AriaRole.Button, new() { Name = "Fetch fast JSON" }).ClickAsync();
        await Expect(Id("result-fast")).ToHaveTextAsync("fast #1");
    }

    [Fact]
    public async Task WebSocket_frames_sent_and_received_are_observed()
    {
        await Page.GotoAsync("/network");
        var socket = await Page.RunAndWaitForWebSocketAsync(
            () => Page.GetByRole(AriaRole.Button, new() { Name = "Connect WebSocket", Exact = true }).ClickAsync(),
            new() { Predicate = s => s.Url.EndsWith("/api/ws/echo", StringComparison.Ordinal) });
        var sent = new TaskCompletionSource<string>();
        var received = new TaskCompletionSource<string>();
        socket.FrameSent += (_, frame) => sent.TrySetResult(frame.Text);
        socket.FrameReceived += (_, frame) => received.TrySetResult(frame.Text);
        await Expect(Id("ws-state")).ToHaveTextAsync("WebSocket: open");

        await Page.GetByLabel("WebSocket message", new() { Exact = true }).FillAsync("ping from the test");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Send over WebSocket" }).ClickAsync();

        (await sent.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken)).Should().Be("ping from the test");
        (await received.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken)).Should().Be("echo: ping from the test");
        await Expect(Id("ws-messages")).ToHaveTextAsync("echo: ping from the test");

        var closed = new TaskCompletionSource();
        socket.Close += (_, _) => closed.TrySetResult();
        await Page.GetByRole(AriaRole.Button, new() { Name = "Disconnect WebSocket" }).ClickAsync();
        await closed.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        socket.IsClosed.Should().BeTrue();
        await Expect(Id("ws-state")).ToHaveTextAsync("WebSocket: closed");
    }

    [Fact]
    public async Task The_WaitFor_forms_wait_for_events_an_action_started_before()
    {
        await Page.GotoAsync("/network");
        var request = Page.WaitForRequestAsync("**/api/network/fast");
        var response = Page.WaitForResponseAsync(r => r.Url.EndsWith("/api/network/fast", StringComparison.Ordinal) && r.Status == 200);
        var finished = Page.WaitForRequestFinishedAsync(new() { Predicate = r => r.Url.EndsWith("/api/network/fast", StringComparison.Ordinal) });
        var console = Page.WaitForConsoleMessageAsync(new() { Predicate = m => m.Text == "Gallery log line" });

        await Page.GetByRole(AriaRole.Button, new() { Name = "Fetch fast JSON" }).ClickAsync();
        await Page.GetByRole(AriaRole.Button, new() { Name = "Log to console" }).ClickAsync();

        (await request).Method.Should().Be("GET");
        (await response).Status.Should().Be(200);
        (await (await finished).ResponseAsync()).Status.Should().Be(200);
        (await console).Type.Should().Be("log");
    }

    [Fact]
    public async Task SetExtraHTTPHeadersAsync_adds_a_header_to_every_request()
    {
        await Page.SetExtraHTTPHeadersAsync(new Dictionary<string, string> { ["X-Test-Run"] = "control-gallery" });
        await Page.GotoAsync("/network");

        var request = await Page.RunAndWaitForRequestAsync(
            () => Page.GetByRole(AriaRole.Button, new() { Name = "Fetch fast JSON" }).ClickAsync(), "**/api/network/fast");

        (await request.HeaderValueAsync("x-test-run")).Should().Be("control-gallery");
        (await request.AllHeadersAsync())["x-test-run"].Should().Be("control-gallery");
    }

    [Fact]
    public async Task SetOfflineAsync_makes_backend_calls_fail_until_the_context_is_online_again()
    {
        await Page.GotoAsync("/network");
        await Expect(Id("hub-state")).ToHaveTextAsync("Hub: Connected");

        await Context.SetOfflineAsync(true);
        await Page.GetByRole(AriaRole.Button, new() { Name = "Fetch fast JSON" }).ClickAsync();
        await Expect(Id("result-fast")).ToContainTextAsync("error");

        await Context.SetOfflineAsync(false);
        await Page.GetByRole(AriaRole.Button, new() { Name = "Fetch fast JSON" }).ClickAsync();
        await Expect(Id("result-fast")).ToHaveTextAsync("fast #1");
    }

    [Fact]
    public async Task Two_signed_in_users_see_each_others_chat_messages_live()
    {
        await GallerySteps.SignInAsync(Page, GallerySteps.Alice);
        var bobContext = await NewContextAsync();
        var bob = await bobContext.NewPageAsync();
        await GallerySteps.SignInAsync(bob, GallerySteps.Bob);
        await Page.GotoAsync("/network");
        await bob.GotoAsync("/network");
        await Expect(Id("hub-state")).ToHaveTextAsync("Hub: Connected");
        await Expect(bob.GetByTestId("hub-state")).ToHaveTextAsync("Hub: Connected");
        await Expect(Id("chat-as")).ToHaveTextAsync("Sending as alice");

        await Page.GetByLabel("Chat message", new() { Exact = true }).FillAsync("Hello, Bob");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Send to chat" }).ClickAsync();
        await Expect(bob.GetByTestId("chat-message")).ToHaveTextAsync(new[] { "#1 alice: Hello, Bob" });

        await bob.GetByLabel("Chat message", new() { Exact = true }).FillAsync("Hello, Alice");
        await bob.GetByRole(AriaRole.Button, new() { Name = "Send to chat" }).ClickAsync();
        await Expect(Id("chat-message")).ToHaveTextAsync(new[] { "#1 alice: Hello, Bob", "#2 bob: Hello, Alice" });

        var messages = (await BackendStateAsync()).GetProperty("chatMessages").EnumerateArray()
            .Select(m => m.GetProperty("author").GetString()).ToList();
        messages.Should().Equal("alice", "bob");
    }

    [Fact]
    public async Task A_visitor_who_is_not_signed_in_chats_as_guest()
    {
        await Page.GotoAsync("/network");
        await Expect(Id("hub-state")).ToHaveTextAsync("Hub: Connected");

        await Page.GetByRole(AriaRole.Button, new() { Name = "Send to chat" }).ClickAsync();

        await Expect(Id("chat-message")).ToHaveTextAsync("#1 guest: Hello from a page");
        await Expect(Status).ToHaveTextAsync("Chat sent #1");
    }

    [Fact]
    public async Task A_context_route_fulfils_with_bytes_and_headers_and_falls_back_for_other_calls()
    {
        var fellBack = 0;
        await Context.RouteAsync("**/api/network/**", async route =>
        {
            if (route.Request.Url.EndsWith("/api/network/fast", StringComparison.Ordinal))
            {
                await route.FulfillAsync(new()
                {
                    Status = 200,
                    Headers = new Dictionary<string, string> { ["Content-Type"] = "application/json", ["X-From"] = "context-route" },
                    BodyBytes = System.Text.Encoding.UTF8.GetBytes("{\"message\":\"bytes\",\"count\":7}"),
                });
            }
            else
            {
                fellBack++;
                await route.FallbackAsync();
            }
        });
        await Page.GotoAsync("/network");

        var response = await Page.RunAndWaitForResponseAsync(
            () => Page.GetByRole(AriaRole.Button, new() { Name = "Fetch fast JSON" }).ClickAsync(), "**/api/network/fast");
        (await response.HeaderValueAsync("x-from")).Should().Be("context-route");
        await Expect(Id("result-fast")).ToHaveTextAsync("bytes #7");

        await Page.GetByRole(AriaRole.Button, new() { Name = "Call headers endpoint" }).ClickAsync();
        await Expect(Id("result-headers")).ToHaveTextAsync("request 1 with X-Gallery-Demo, X-Gallery-Request-Id, Cache-Control");
        fellBack.Should().Be(1);
    }

    [Fact]
    public async Task A_route_continues_a_call_with_changed_headers()
    {
        await Page.RouteAsync("**/api/network/echo", route => route.ContinueAsync(new()
        {
            Headers = new Dictionary<string, string>(route.Request.Headers) { ["x-added-by-route"] = "yes" },
        }));
        await Page.GotoAsync("/network");

        var response = await Page.RunAndWaitForResponseAsync(
            () => Page.GetByRole(AriaRole.Button, new() { Name = "Post echo" }).ClickAsync(), "**/api/network/echo");

        response.Status.Should().Be(200);
        response.StatusText.Should().Be("OK");
        (await response.BodyAsync()).Length.Should().BeGreaterThan(0);
        (await response.FinishedAsync()).Should().BeNull();
        response.Request.ResourceType.Should().Be("fetch");
        response.Request.IsNavigationRequest.Should().BeFalse();
        await Expect(Id("result-echo")).ToHaveTextAsync("hello (5 characters, echo #1)");
    }

    [Fact]
    public async Task The_page_load_is_a_navigation_request_and_console_messages_say_where_they_come_from()
    {
        var navigation = await Page.RunAndWaitForRequestAsync(() => Page.GotoAsync("/network"), r => r.IsNavigationRequest);
        navigation.ResourceType.Should().Be("document");
        navigation.Url.Should().Be(BaseUrl + "/network");

        var message = await Page.RunAndWaitForConsoleMessageAsync(
            () => Page.GetByRole(AriaRole.Button, new() { Name = "Info to console" }).ClickAsync(),
            new() { Predicate = m => m.Text == "Gallery info line" });

        message.Location.Should().Contain(BaseUrl);
        message.Timestamp.Should().BeGreaterThan(0);
    }

    [Fact]
    public async Task WaitForWebSocketAsync_returns_a_socket_the_page_opens_later()
    {
        await Page.GotoAsync("/network");
        await Expect(Id("hub-state")).ToHaveTextAsync("Hub: Connected");
        var waiting = Page.WaitForWebSocketAsync(new() { Predicate = s => s.Url.EndsWith("/api/ws/echo", StringComparison.Ordinal) });

        await Page.GetByRole(AriaRole.Button, new() { Name = "Connect WebSocket", Exact = true }).ClickAsync();

        var socket = await waiting;
        socket.IsClosed.Should().BeFalse();
        await Expect(Id("ws-state")).ToHaveTextAsync("WebSocket: open");
    }
}
