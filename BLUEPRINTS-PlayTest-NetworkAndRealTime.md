# CodeBrix.WebPlatform.PlayTest Blueprints: PlayTest network, console and live updates

These recipes cover what passes between the page and the backend while a test
runs: waiting for a call's response and reading its status, headers and JSON
body; inspecting what the frontend sent; treating an error status as a
response; catching a loading state; recording every request of a page; and
starting the wait before the action that causes it. They then change what the
network does - stubbing a call, aborting it, holding it back while the test
looks at the waiting state, routing a whole area of the API for a context and
falling back for the rest, continuing a call with changed headers, adding a
header to every request and taking the context offline - and finish with the
console, uncaught page errors, WebSocket frames and a live chat between two
signed-in users over a SignalR hub.

Reach for this file when a test must prove what the frontend asked for or what
it did with the answer, when an error path or a slow answer is hard to bring
about from the real backend, or when a feature updates live.

This file is one of the CodeBrix.WebPlatform.PlayTest blueprints. The [index](BLUEPRINTS-Index.md)
lists every recipe across all of the blueprint files and explains the
conventions the code blocks follow.

## Recipes in this file

- [Wait for a backend response and read it](#wait-for-a-backend-response-and-read-it)
- [Inspect a request's method, body and headers](#inspect-a-requests-method-body-and-headers)
- [Treat an HTTP error status as a response](#treat-an-http-error-status-as-a-response)
- [Check a loading state while a slow call is under way](#check-a-loading-state-while-a-slow-call-is-under-way)
- [Start waiting before the action that causes the event](#start-waiting-before-the-action-that-causes-the-event)
- [Record every request and response of a page](#record-every-request-and-response-of-a-page)
- [Stub a backend call with a route](#stub-a-backend-call-with-a-route)
- [Abort a request and check the page's error path](#abort-a-request-and-check-the-pages-error-path)
- [Hold a request back to test the waiting state](#hold-a-request-back-to-test-the-waiting-state)
- [Route every call of a context and fall back for the rest](#route-every-call-of-a-context-and-fall-back-for-the-rest)
- [Continue a request with changed headers](#continue-a-request-with-changed-headers)
- [Add a header to every request, or take the context offline](#add-a-header-to-every-request-or-take-the-context-offline)
- [Watch console messages and uncaught page errors](#watch-console-messages-and-uncaught-page-errors)
- [Observe WebSocket frames](#observe-websocket-frames)
- [Test live updates between two signed-in users](#test-live-updates-between-two-signed-in-users)

## Related blueprints

- [BLUEPRINTS-PlayTest-MakingPagesTestable.md](BLUEPRINTS-PlayTest-MakingPagesTestable.md) - the endpoints that answer slowly, fail or carry known headers on purpose
- [BLUEPRINTS-PlayTest-SetupAndFixtures.md](BLUEPRINTS-PlayTest-SetupAndFixtures.md) - the second context and the backend state these tests read
- [BLUEPRINTS-PlayTest-StateAndEnvironment.md](BLUEPRINTS-PlayTest-StateAndEnvironment.md) - signing in and the cookies a live connection carries
- [BLUEPRINTS-BackendAndBuild.md](BLUEPRINTS-BackendAndBuild.md) - the controllers, the hub and the problem body behind these calls
- [BLUEPRINTS-NotYetCovered.md](BLUEPRINTS-NotYetCovered.md) - the route, redirect and Referer options no test here uses

---

## Watching calls to the backend

### Wait for a backend response and read it

**When you want this.** A click makes the frontend call the backend, and the
test wants the call's answer: status, address, headers, JSON body.

**The shape.** `Page.RunAndWaitForResponseAsync(action, "**/api/...")` starts
waiting BEFORE the action, runs it and returns the first matching `IResponse`.
`JsonAsync()` gives the body as a `JsonElement?` (`JsonAsync<T>()` as a type);
`response.Request` is the request that got it.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/NetworkTests.cs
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
```

**Watch for.**
- The URL may be a glob (resolved against the base address), a `Regex` or a
  predicate on the response.
- Body readers (`BodyAsync`, `TextAsync`, `JsonAsync`) wait until the request
  has finished.
- Still assert what the page SHOWS (`result-fast`): the response proves the call
  happened, the page proves the frontend used it.

### Inspect a request's method, body and headers

**When you want this.** The test must prove WHAT the frontend sent: a POST with
the right JSON, the request marker header, a header added by a route.

**The shape.** `Page.RunAndWaitForRequestAsync(action, predicate)` returns the
`IRequest`: `Method`, `PostData`, `PostDataJSON()`, `HeaderValueAsync(name)`,
`AllHeadersAsync()` (as finally sent, with host and cookies), and
`ResponseAsync()` for its answer.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/NetworkTests.cs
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
```

Response headers one by one, all together and as an array:

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/NetworkTests.cs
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
```

**Watch for.**
- `HeaderValueAsync` finds a header in any case ("X-Gallery-Demo" and
  "x-gallery-request-id" above); the test reads the dictionaries with
  lower-case names.
- `AllHeadersAsync()` gives the headers as finally sent, with host and cookies.

### Treat an HTTP error status as a response

**When you want this.** Error paths: the backend answers 500 or 404 with the
platform's problem body, and the page must say why.

**The shape.** An error status is a RESPONSE, not a failed request: wait for it
like any other, check `Status`, `Ok` and the problem body's `code`, and assert
the page's message.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/NetworkTests.cs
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
```

**Watch for.**
- `RequestFailed` is for network errors and aborts only (see "Abort a request
  and check the page's error path").
- The backend's error answers are the platform's `application/problem+json`
  body (`title`, `status`, `code`); the frontend shows `code` and `title`.

**See also.** "Answer from the backend slowly, with a failure, or with known
headers, on purpose" in BLUEPRINTS-PlayTest-MakingPagesTestable.md (the
endpoints this test calls).

### Check a loading state while a slow call is under way

**When you want this.** The page shows "waiting..." (a spinner, a disabled
button) while a call is under way, and the real result after.

**The shape.** Two retrying assertions in a row: the first catches the waiting
state, the second waits for the answer. With an endpoint that takes a chosen
time, the test does not need to slow anything down itself.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/NetworkTests.cs
    [Fact]
    public async Task A_slow_endpoint_shows_its_waiting_state_until_it_answers()
    {
        await Page.GotoAsync("/network");
        await Page.GetByLabel("Delay in milliseconds").FillAsync("1200");

        await Page.GetByRole(AriaRole.Button, new() { Name = "Call slow endpoint" }).ClickAsync();

        await Expect(Id("result-slow")).ToHaveTextAsync("waiting...");
        await Expect(Id("result-slow")).ToHaveTextAsync("waited 1200 ms");
    }
```

**Watch for.** If the waiting state could be too short to see, hold the call
back with a route instead (see "Hold a request back to test the waiting
state"): then the test decides when it ends.

### Start waiting before the action that causes the event

**When you want this.** Several things will happen after one action (a request,
its response, a console line), or the action is not a single call you can wrap
in `RunAndWait...`.

**The shape.** Call the `WaitFor...` methods FIRST and keep their tasks
(`WaitForRequestAsync`, `WaitForResponseAsync`, `WaitForRequestFinishedAsync`,
`WaitForConsoleMessageAsync`), then act, then await the tasks.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/NetworkTests.cs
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
```

**Watch for.** A waiter started AFTER the action can miss an event that already
happened. When the action is one call, prefer the `RunAndWaitFor...` form, which
cannot get the order wrong. A waiter that runs out fails with
"Timeout <n>ms exceeded. Waiting for event "response"."

### Record every request and response of a page

**When you want this.** A test wants a list of what the page fetched (and in
which order, with which statuses), not one call.

**The shape.** Handlers on `Page.Request` and `Page.Response` (the context has
the same events) collect what they see; `RunAndWaitForRequestFinishedAsync`
waits until a particular request is done; `Page.RequestsAsync()` gives the
page's latest requests, oldest first.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/NetworkTests.cs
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
```

The page load is a navigation request of resource type "document":

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/NetworkTests.cs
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
```

**Watch for.**
- Handlers run on PlayTest's event queue in the order the browser reported the
  events; never block in one.
- Attach handlers before `GotoAsync` to see the page's own load.

## Changing what the network does

### Stub a backend call with a route

**When you want this.** The test needs an answer the backend would not give - a
particular body, an error status, an outage - without changing the backend.

**The shape.** `Page.RouteAsync(glob, route => route.FulfillAsync(new() { ... }))`
answers matching requests from the test: `Status`, and a `Body`, `BodyBytes`,
`Path` or `Json` (serialised, `application/json`), with `ContentType` and
`Headers`. `UnrouteAllAsync()` removes the routes; the next call goes to the
backend again.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/NetworkTests.cs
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
```

**Watch for.**
- The backend state proves the stub answered: `fastCount` is 0.
- Routes can be removed one by one with `UnrouteAsync(url[, handler])`, by
  disposing what `RouteAsync` returned, or all at once (`UnrouteAllAsync(new() {
  Behavior = UnrouteBehavior.Wait })` waits for running handlers).
- While a page has a route, every request of the page passes through PlayTest
  and the browser's cache is bypassed for it.

### Abort a request and check the page's error path

**When you want this.** A network failure (no connection, blocked request) and
what the page does about it.

**The shape.** `route.AbortAsync()` fails the request (error code "failed" by
default; other `RequestAbortErrorCode` names exist). `Page.RequestFailed`
reports it with its `Failure` text.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/NetworkTests.cs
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
```

**Watch for.** An unknown error code throws "Unknown error code: <code>".

### Hold a request back to test the waiting state

**When you want this.** The test wants to look at the page WHILE a call is in
flight, for as long as it likes, and then let it finish.

**The shape.** A route handler awaits a `TaskCompletionSource` before
`route.ContinueAsync()`. The test waits until the request was made, asserts the
in-flight state, then completes the source.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/NetworkTests.cs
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
```

**Watch for.**
- Every route handler must answer each request exactly once (`FulfillAsync`,
  `AbortAsync`, `ContinueAsync` or `FallbackAsync`); a second answer throws
  "Route is already handled!".
- A handler that THROWS does not leave the request hanging: it is continued to
  the network and "route handler failed" is written to the call log.

### Route every call of a context and fall back for the rest

**When you want this.** One route for a whole area of the API (`/api/network/**`)
that stubs some calls and lets the others through - for every page of the
context, popups included.

**The shape.** `Context.RouteAsync(glob, handler)`: the handler decides per
request, fulfilling some (here with bytes and custom headers) and calling
`FallbackAsync()` for the rest, which passes the request to the next route or
the network.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/NetworkTests.cs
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
```

**Watch for.**
- Order: the page's routes (newest first), then the context's; when every
  matching route fell back, the request goes to the network with the changes
  the routes passed on.
- On Firefox a popup's very first request can occasionally slip past a CONTEXT
  route; route on the popup page itself if that matters.

### Continue a request with changed headers

**When you want this.** A request should reach the backend with something
changed: an added header, another method, other data.

**The shape.** `route.ContinueAsync(new() { Headers = ..., Url, Method, PostData })`.
`Headers` REPLACES all headers: copy `route.Request.Headers` and add to it.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/NetworkTests.cs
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
```

**Watch for.** `ResourceType` tells a `fetch` from a `document`, `script`,
`stylesheet`, `image`, `font` or `xhr` request; `IsNavigationRequest` is true
for the page load itself.

### Add a header to every request, or take the context offline

**When you want this.** Every request of a test should carry a marker header;
or the test must see how the page behaves without a network.

**The shape.** `Page.SetExtraHTTPHeadersAsync(...)` (also on the context, and as
a context option) adds headers to every request; `Context.SetOfflineAsync(true)`
makes navigations and fetches fail until it is set back to false.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/NetworkTests.cs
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
```

**Watch for.**
- A page header wins over the context's of the same name.
- The offline test waits for the hub to connect first, so the page is fully up
  before the network goes away.

## The console and live connections

### Watch console messages and uncaught page errors

**When you want this.** The page logs something the test should see, or a test
must prove an uncaught error is reported (and that the page keeps working).

**The shape.** `Page.Console` / `RunAndWaitForConsoleMessageAsync` give
`IConsoleMessage` (`Type`: "log", "info", "warning", "error", ...; `Text`;
`Location`; `Timestamp`; `Page`). `Page.PageError` reports an uncaught error's
text and stack; `ConsoleMessagesAsync()` and `PageErrorsAsync()` give what came
since the page's last new document.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/NetworkTests.cs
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
```

**Watch for.**
- `Text` is the arguments joined with spaces (no `%s` formatting).
- A failing test's `failure.txt` already contains the recent console lines (see
  "Read the evidence a failing test leaves" in
  BLUEPRINTS-PlayTest-CanvasAudioAndEvidence.md).

### Observe WebSocket frames

**When you want this.** The page talks over a WebSocket (a plain socket, or a
SignalR hub's connection) and the test checks what it sends and receives.

**The shape.** `Page.RunAndWaitForWebSocketAsync(action, new() { Predicate = ...
})` (or `WaitForWebSocketAsync` started before) returns the `IWebSocket`; its
`FrameSent`, `FrameReceived` and `Close` events and `IsClosed` report the
traffic.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/NetworkTests.cs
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
```

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/NetworkTests.cs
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
```

**Watch for.**
- Frames, `Close`, `SocketError` and `IsClosed` work on Chrome and Edge; on
  Firefox they fail with "Reading WebSocket frames is not supported on Firefox"
  / "Observing when a WebSocket closes is not supported on Firefox". On Firefox,
  assert what the page SHOWS instead.
- WebSocket handshakes are not reported as requests.

### Test live updates between two signed-in users

**When you want this.** A feature where one user's action shows up live on
another user's page - chat, presence, notifications over a SignalR hub.

**The shape.** Two contexts are two independent users with their own cookies:
the test's own page and a second context from the base class's
`NewContextAsync()`. Sign each in, open the same page in both, wait until both
hubs are connected, then act in one and assert in the other.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/NetworkTests.cs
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
```

**Watch for.**
- Wait for the hub's "Connected" state on BOTH pages before sending, so both
  pages are listening when the message goes out.
- The second context is closed by the base class after the test.
- The backend's state confirms the authors the server recorded.
