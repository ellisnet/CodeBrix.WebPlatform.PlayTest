using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Internal;
using CodeBrix.WebPlatform.PlayTest.Protocols;
using CodeBrix.WebPlatform.PlayTest.Tests.Support;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Protocols;

public class ProtocolConnectionTests
{
    [Fact]
    public async Task SendAsync_returns_the_result_of_the_matching_reply()
    {
        //Arrange
        var token = TestContext.Current.CancellationToken;
        var (server, client, peer) = await LoopbackWebSocketServer.ConnectAsync(ChromiumDialect.Instance, token);
        // Disposed in reverse order: the fake browser goes first, so the client does not wait for a close reply.
        await using var clientScope = client;
        await using var serverScope = server;

        //Act
        var call = client.SendAsync("Test.echo", new { value = 42 }, null, null, token);
        var command = await LoopbackWebSocketServer.ReceiveJsonAsync(peer, token);
        await LoopbackWebSocketServer.SendTextAsync(peer, "{\"id\":" + command.GetProperty("id").GetInt64() + ",\"result\":{\"value\":43}}", token);
        var result = await call;

        //Assert
        command.GetProperty("method").GetString().Should().Be("Test.echo");
        command.GetProperty("params").GetProperty("value").GetInt32().Should().Be(42);
        command.TryGetProperty("sessionId", out _).Should().BeFalse();
        result.GetProperty("value").GetInt32().Should().Be(43);
        client.PendingCount.Should().Be(0);
    }

    [Fact]
    public async Task Half_a_character_in_a_message_reads_as_the_replacement_character()
    {
        //Arrange
        var token = TestContext.Current.CancellationToken;
        var (server, client, peer) = await LoopbackWebSocketServer.ConnectAsync(ChromiumDialect.Instance, token);
        // Disposed in reverse order: the fake browser goes first, so the client does not wait for a close reply.
        await using var clientScope = client;
        await using var serverScope = server;
        var seen = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var subscription = client.Subscribe("Test.event", e => seen.TrySetResult(e.Params.GetProperty("text").GetString()));

        //Act
        var read = client.SendAsync("Test.read", null, null, null, token);
        var refused = client.SendAsync("Test.refuse", null, null, null, token);
        var first = await LoopbackWebSocketServer.ReceiveJsonAsync(peer, token);
        var second = await LoopbackWebSocketServer.ReceiveJsonAsync(peer, token);
        long Id(string method) => (first.GetProperty("method").GetString() == method ? first : second).GetProperty("id").GetInt64();
        await LoopbackWebSocketServer.SendTextAsync(peer, "{\"method\":\"Test.event\",\"params\":{\"text\":\"\\udc00\"}}", token);
        await LoopbackWebSocketServer.SendTextAsync(peer, "{\"id\":" + Id("Test.read") + ",\"result\":{\"text\":\"\\ud808\\udc00\\ud808\\u2026\"}}", token);
        await LoopbackWebSocketServer.SendTextAsync(peer, "{\"id\":" + Id("Test.refuse") + ",\"error\":{\"code\":-1,\"message\":\"no \\ud808\"}}", token);
        Func<Task> act = () => refused;

        //Assert
        (await read).GetProperty("text").GetString().Should().Be("\U00012000\ufffd…");
        (await seen.Task.WaitAsync(TimeSpan.FromSeconds(5), token)).Should().Be("\ufffd");
        (await act.Should().ThrowAsync<ProtocolErrorException>()).Which.ProtocolMessage.Should().Be("no \ufffd");
    }

    [Fact]
    public async Task SendAsync_matches_replies_that_arrive_out_of_order()
    {
        //Arrange
        var token = TestContext.Current.CancellationToken;
        var (server, client, peer) = await LoopbackWebSocketServer.ConnectAsync(ChromiumDialect.Instance, token);
        // Disposed in reverse order: the fake browser goes first, so the client does not wait for a close reply.
        await using var clientScope = client;
        await using var serverScope = server;
        var calls = Enumerable.Range(1, 5).Select(n => client.SendAsync("Test.number", new { n }, "S" + n, null, token)).ToList();
        var commands = new List<JsonElement>();
        for (int i = 0; i < 5; i++)
        {
            commands.Add(await LoopbackWebSocketServer.ReceiveJsonAsync(peer, token));
        }

        //Act
        foreach (var command in Enumerable.Reverse(commands))
        {
            var n = command.GetProperty("params").GetProperty("n").GetInt32();
            await LoopbackWebSocketServer.SendTextAsync(peer, "{\"id\":" + command.GetProperty("id").GetInt64() + ",\"sessionId\":\"S" + n + "\",\"result\":{\"n\":" + n + "}}", token);
        }
        var results = await Task.WhenAll(calls);

        //Assert
        results.Select(r => r.GetProperty("n").GetInt32()).Should().Equal(1, 2, 3, 4, 5);
        commands.Select(c => c.GetProperty("sessionId").GetString()).Should().BeEquivalentTo(new[] { "S1", "S2", "S3", "S4", "S5" });
    }

    [Fact]
    public async Task SendAsync_completes_after_an_event_handler_answers_an_event_that_arrived_first()
    {
        //Arrange - the Firefox case: a click is not answered until the dialog it opened is handled.
        var token = TestContext.Current.CancellationToken;
        var (server, client, peer) = await LoopbackWebSocketServer.ConnectAsync(ChromiumDialect.Instance, token);
        // Disposed in reverse order: the fake browser goes first, so the client does not wait for a close reply.
        await using var clientScope = client;
        await using var serverScope = server;
        Task<JsonElement> answer = null;
        var handlerStarted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var subscription = client.Subscribe("Page.javascriptDialogOpening", e =>
        {
            answer = client.SendAsync("Page.handleJavaScriptDialog", new { accept = true }, null, null, token);
            handlerStarted.TrySetResult(true);
        });

        //Act
        var click = client.SendAsync("Input.dispatchMouseEvent", new { type = "mousePressed" }, null, null, token);
        var clickCommand = await LoopbackWebSocketServer.ReceiveJsonAsync(peer, token);
        await LoopbackWebSocketServer.SendTextAsync(peer, "{\"method\":\"Page.javascriptDialogOpening\",\"params\":{\"type\":\"alert\"}}", token);
        var handleCommand = await LoopbackWebSocketServer.ReceiveJsonAsync(peer, token);
        await handlerStarted.Task;
        await LoopbackWebSocketServer.SendTextAsync(peer, "{\"id\":" + handleCommand.GetProperty("id").GetInt64() + ",\"result\":{}}", token);
        await answer;
        click.IsCompleted.Should().BeFalse();
        await LoopbackWebSocketServer.SendTextAsync(peer, "{\"id\":" + clickCommand.GetProperty("id").GetInt64() + ",\"result\":{}}", token);
        await click;

        //Assert
        handleCommand.GetProperty("method").GetString().Should().Be("Page.handleJavaScriptDialog");
        click.IsCompletedSuccessfully.Should().BeTrue();
        answer.IsCompletedSuccessfully.Should().BeTrue();
    }

    [Fact]
    public async Task SendAsync_throws_a_timeout_when_no_reply_comes_and_the_connection_stays_usable()
    {
        //Arrange
        var token = TestContext.Current.CancellationToken;
        var (server, client, peer) = await LoopbackWebSocketServer.ConnectAsync(ChromiumDialect.Instance, token);
        // Disposed in reverse order: the fake browser goes first, so the client does not wait for a close reply.
        await using var clientScope = client;
        await using var serverScope = server;
        Func<Task> act = () => client.SendAsync("Test.silent", null, null, TimeSpan.FromMilliseconds(200), token);

        //Act
        var thrown = (await act.Should().ThrowAsync<ProtocolTimeoutException>()).And;
        var silent = await LoopbackWebSocketServer.ReceiveJsonAsync(peer, token);
        // The late answer is ignored; the next call works.
        await LoopbackWebSocketServer.SendTextAsync(peer, "{\"id\":" + silent.GetProperty("id").GetInt64() + ",\"result\":{}}", token);
        var next = client.SendAsync("Test.next", null, null, null, token);
        var nextCommand = await LoopbackWebSocketServer.ReceiveJsonAsync(peer, token);
        await LoopbackWebSocketServer.SendTextAsync(peer, "{\"id\":" + nextCommand.GetProperty("id").GetInt64() + ",\"result\":{\"ok\":true}}", token);

        //Assert
        thrown.Should().BeAssignableTo<PlayTestException>();
        thrown.Message.Should().Be("Test browser did not answer 'Test.silent' within 200 ms.");
        (await next).GetProperty("ok").GetBoolean().Should().BeTrue();
        client.PendingCount.Should().Be(0);
    }

    [Fact]
    public async Task SendAsync_throws_when_its_token_is_cancelled_and_the_connection_stays_usable()
    {
        //Arrange
        var token = TestContext.Current.CancellationToken;
        var (server, client, peer) = await LoopbackWebSocketServer.ConnectAsync(ChromiumDialect.Instance, token);
        // Disposed in reverse order: the fake browser goes first, so the client does not wait for a close reply.
        await using var clientScope = client;
        await using var serverScope = server;
        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(token);
        var call = client.SendAsync("Test.slow", null, null, null, cancel.Token);
        await LoopbackWebSocketServer.ReceiveJsonAsync(peer, token);

        //Act
        cancel.Cancel();
        Func<Task> act = () => call;

        //Assert
        await act.Should().ThrowAsync<OperationCanceledException>();
        client.PendingCount.Should().Be(0);
        client.IsClosed.Should().BeFalse();
        var next = client.SendAsync("Test.next", null, null, null, token);
        var nextCommand = await LoopbackWebSocketServer.ReceiveJsonAsync(peer, token);
        await LoopbackWebSocketServer.SendTextAsync(peer, "{\"id\":" + nextCommand.GetProperty("id").GetInt64() + ",\"result\":{}}", token);
        await next;
    }

    [Fact]
    public async Task SendAsync_fails_every_pending_call_when_the_browser_closes_the_connection()
    {
        //Arrange
        var token = TestContext.Current.CancellationToken;
        var (server, client, peer) = await LoopbackWebSocketServer.ConnectAsync(ChromiumDialect.Instance, token);
        // Disposed in reverse order: the fake browser goes first, so the client does not wait for a close reply.
        await using var clientScope = client;
        await using var serverScope = server;
        var calls = Enumerable.Range(0, 3).Select(i => client.SendAsync("Test.pending" + i, null, null, null, token)).ToList();
        for (int i = 0; i < 3; i++)
        {
            await LoopbackWebSocketServer.ReceiveJsonAsync(peer, token);
        }

        //Act
        await peer.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "bye", token);
        var failures = new List<Exception>();
        foreach (var call in calls)
        {
            try
            {
                await call;
            }
            catch (Exception ex)
            {
                failures.Add(ex);
            }
        }
        Func<Task> later = () => client.SendAsync("Test.later", null, null, null, token);

        //Assert
        failures.Should().HaveCount(3);
        failures.Should().AllBeOfType<ConnectionClosedException>();
        failures[0].Message.Should().Be("The connection to Test browser was closed while waiting for the answer to 'Test.pending0': the browser closed the connection (bye)");
        (await later.Should().ThrowAsync<ConnectionClosedException>()).And.Message.Should().Contain("while sending 'Test.later'");
        client.IsClosed.Should().BeTrue();
    }

    [Fact]
    public async Task Abort_fails_pending_calls_and_waiters_with_its_reason()
    {
        //Arrange
        var token = TestContext.Current.CancellationToken;
        var (server, client, peer) = await LoopbackWebSocketServer.ConnectAsync(ChromiumDialect.Instance, token);
        // Disposed in reverse order: the fake browser goes first, so the client does not wait for a close reply.
        await using var clientScope = client;
        await using var serverScope = server;
        using var waiter = client.WaitForEvent("Page.loadEventFired");
        var call = client.SendAsync("Page.navigate", new { url = "http://127.0.0.1/" }, null, null, token);
        await LoopbackWebSocketServer.ReceiveJsonAsync(peer, token);

        //Act
        client.Abort("Test browser (process 1) exited unexpectedly with exit code 137");
        Func<Task> pending = () => call;
        Func<Task> waiting = () => waiter.WaitAsync(TimeSpan.FromSeconds(5), token);

        //Assert
        (await pending.Should().ThrowAsync<ConnectionClosedException>()).And.Message.Should().EndWith("exited unexpectedly with exit code 137");
        (await waiting.Should().ThrowAsync<ConnectionClosedException>()).And.Message.Should().Contain("waiting for the event 'Page.loadEventFired'");
    }

    [Fact]
    public async Task SendAsync_reads_a_multi_megabyte_fragmented_reply_and_sends_a_large_command()
    {
        //Arrange
        var token = TestContext.Current.CancellationToken;
        var (server, client, peer) = await LoopbackWebSocketServer.ConnectAsync(ChromiumDialect.Instance, token);
        // Disposed in reverse order: the fake browser goes first, so the client does not wait for a close reply.
        await using var clientScope = client;
        await using var serverScope = server;
        var big = new string('A', 12 * 1024 * 1024);
        var upload = new string('B', 8 * 1024 * 1024);

        //Act
        var call = client.SendAsync("Page.captureScreenshot", new { upload }, null, null, token);
        var command = await LoopbackWebSocketServer.ReceiveJsonAsync(peer, token);
        await LoopbackWebSocketServer.SendTextAsync(peer, "{\"id\":" + command.GetProperty("id").GetInt64() + ",\"result\":{\"data\":\"" + big + "\"}}", token, fragmentSize: 64 * 1024);
        var result = await call;

        //Assert
        command.GetProperty("params").GetProperty("upload").GetString().Length.Should().Be(upload.Length);
        result.GetProperty("data").GetString().Length.Should().Be(big.Length);
    }

    [Fact]
    public async Task SendAsync_throws_the_browser_error_reply()
    {
        //Arrange
        var token = TestContext.Current.CancellationToken;
        var (server, client, peer) = await LoopbackWebSocketServer.ConnectAsync(ChromiumDialect.Instance, token);
        // Disposed in reverse order: the fake browser goes first, so the client does not wait for a close reply.
        await using var clientScope = client;
        await using var serverScope = server;

        //Act
        var call = client.SendAsync("DOM.describeNode", new { nodeId = 999 }, null, null, token);
        var command = await LoopbackWebSocketServer.ReceiveJsonAsync(peer, token);
        await LoopbackWebSocketServer.SendTextAsync(peer, "{\"id\":" + command.GetProperty("id").GetInt64() + ",\"error\":{\"code\":-32000,\"message\":\"Could not find node with given id\"}}", token);
        Func<Task> act = () => call;

        //Assert
        var thrown = (await act.Should().ThrowAsync<ProtocolErrorException>()).And;
        thrown.Code.Should().Be("-32000");
        thrown.Method.Should().Be("DOM.describeNode");
        thrown.Message.Should().Be("Test browser refused 'DOM.describeNode': Could not find node with given id (-32000).");
    }

    [Fact]
    public async Task FailSession_ends_the_calls_of_that_session_only()
    {
        //Arrange
        var token = TestContext.Current.CancellationToken;
        var (server, client, peer) = await LoopbackWebSocketServer.ConnectAsync(ChromiumDialect.Instance, token);
        await using var clientScope = client;
        await using var serverScope = server;
        var gone = client.SendAsync("DOM.getDocument", null, "closed-page", null, token);
        await LoopbackWebSocketServer.ReceiveJsonAsync(peer, token);
        var other = client.SendAsync("DOM.getDocument", null, "open-page", null, token);
        var command = await LoopbackWebSocketServer.ReceiveJsonAsync(peer, token);

        //Act
        client.FailSession("closed-page");
        Func<Task> act = () => gone.WaitAsync(TimeSpan.FromSeconds(5), token);

        //Assert
        var thrown = (await act.Should().ThrowAsync<ProtocolErrorException>()).And;
        thrown.Method.Should().Be("DOM.getDocument");
        thrown.ProtocolMessage.Should().Contain("not found");
        other.IsCompleted.Should().BeFalse();
        await LoopbackWebSocketServer.SendTextAsync(peer, "{\"id\":" + command.GetProperty("id").GetInt64() + ",\"sessionId\":\"open-page\",\"result\":{\"value\":1}}", token);
        (await other).GetProperty("value").GetInt32().Should().Be(1);
    }

    [Fact]
    public async Task Subscribe_delivers_events_in_arrival_order_before_a_later_reply_is_flushed()
    {
        //Arrange
        var token = TestContext.Current.CancellationToken;
        var (server, client, peer) = await LoopbackWebSocketServer.ConnectAsync(ChromiumDialect.Instance, token);
        // Disposed in reverse order: the fake browser goes first, so the client does not wait for a close reply.
        await using var clientScope = client;
        await using var serverScope = server;
        var seen = new List<int>();
        using var subscription = client.Subscribe("Test.tick", e => seen.Add(e.Params.GetProperty("n").GetInt32()));
        var call = client.SendAsync("Test.run", null, null, null, token);
        var command = await LoopbackWebSocketServer.ReceiveJsonAsync(peer, token);

        //Act
        for (int n = 0; n < 500; n++)
        {
            await LoopbackWebSocketServer.SendTextAsync(peer, "{\"method\":\"Test.tick\",\"params\":{\"n\":" + n + "}}", token);
        }
        await LoopbackWebSocketServer.SendTextAsync(peer, "{\"id\":" + command.GetProperty("id").GetInt64() + ",\"result\":{}}", token);
        await call;
        await client.FlushEventsAsync(token);

        //Assert
        seen.Should().Equal(Enumerable.Range(0, 500));
    }

    [Fact]
    public async Task Subscribe_handler_that_blocks_does_not_hold_up_replies()
    {
        //Arrange
        var token = TestContext.Current.CancellationToken;
        var (server, client, peer) = await LoopbackWebSocketServer.ConnectAsync(ChromiumDialect.Instance, token);
        // Disposed in reverse order: the fake browser goes first, so the client does not wait for a close reply.
        await using var clientScope = client;
        await using var serverScope = server;
        using var release = new ManualResetEventSlim(false);
        var entered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var subscription = client.Subscribe("Test.slowEvent", e =>
        {
            entered.TrySetResult(true);
            release.Wait(TimeSpan.FromSeconds(10));
        });
        var call = client.SendAsync("Test.call", null, null, null, token);
        var command = await LoopbackWebSocketServer.ReceiveJsonAsync(peer, token);

        //Act
        await LoopbackWebSocketServer.SendTextAsync(peer, "{\"method\":\"Test.slowEvent\",\"params\":{}}", token);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5), token);
        await LoopbackWebSocketServer.SendTextAsync(peer, "{\"id\":" + command.GetProperty("id").GetInt64() + ",\"result\":{\"done\":true}}", token);
        var result = await call.WaitAsync(TimeSpan.FromSeconds(5), token);
        release.Set();

        //Assert
        result.GetProperty("done").GetBoolean().Should().BeTrue();
    }

    [Fact]
    public async Task Subscribe_stops_delivery_once_disposed_and_filters_by_session()
    {
        //Arrange
        var token = TestContext.Current.CancellationToken;
        var (server, client, peer) = await LoopbackWebSocketServer.ConnectAsync(ChromiumDialect.Instance, token);
        // Disposed in reverse order: the fake browser goes first, so the client does not wait for a close reply.
        await using var clientScope = client;
        await using var serverScope = server;
        var any = new List<string>();
        var browserLevel = new List<string>();
        var sessionOne = new List<string>();
        var stopped = new List<string>();
        using var a = client.Subscribe("Test.e", e => any.Add(e.SessionId ?? "-"));
        using var b = client.Subscribe("Test.e", e => browserLevel.Add(e.SessionId ?? "-"), null);
        using var c = client.Subscribe("Test.e", e => sessionOne.Add(e.SessionId ?? "-"), "S1");
        var d = client.Subscribe("Test.e", e => stopped.Add(e.SessionId ?? "-"));
        d.Dispose();
        var call = client.SendAsync("Test.run", null, null, null, token);
        var command = await LoopbackWebSocketServer.ReceiveJsonAsync(peer, token);

        //Act
        await LoopbackWebSocketServer.SendTextAsync(peer, "{\"method\":\"Test.e\",\"params\":{}}", token);
        await LoopbackWebSocketServer.SendTextAsync(peer, "{\"method\":\"Test.e\",\"sessionId\":\"S1\",\"params\":{}}", token);
        await LoopbackWebSocketServer.SendTextAsync(peer, "{\"method\":\"Test.e\",\"sessionId\":\"S2\",\"params\":{}}", token);
        await LoopbackWebSocketServer.SendTextAsync(peer, "{\"id\":" + command.GetProperty("id").GetInt64() + ",\"result\":{}}", token);
        await call;
        await client.FlushEventsAsync(token);

        //Assert
        any.Should().Equal("-", "S1", "S2");
        browserLevel.Should().Equal("-");
        sessionOne.Should().Equal("S1");
        stopped.Should().BeEmpty();
    }

    [Fact]
    public async Task SendAsync_is_safe_for_many_concurrent_senders()
    {
        //Arrange
        var token = TestContext.Current.CancellationToken;
        var (server, client, peer) = await LoopbackWebSocketServer.ConnectAsync(ChromiumDialect.Instance, token);
        // Disposed in reverse order: the fake browser goes first, so the client does not wait for a close reply.
        await using var clientScope = client;
        await using var serverScope = server;
        const int count = 200;
        var echo = Task.Run(async () =>
        {
            for (int i = 0; i < count; i++)
            {
                var command = await LoopbackWebSocketServer.ReceiveJsonAsync(peer, token);
                var n = command.GetProperty("params").GetProperty("n").GetInt32();
                await LoopbackWebSocketServer.SendTextAsync(peer, "{\"id\":" + command.GetProperty("id").GetInt64() + ",\"result\":{\"n\":" + n + "}}", token);
            }
        }, token);

        //Act
        var calls = Enumerable.Range(0, count)
            .Select(n => Task.Run(() => client.SendAsync("Test.n", new { n }, null, null, token), token))
            .ToArray();
        var results = await Task.WhenAll(calls);
        await echo;

        //Assert
        results.Select(r => r.GetProperty("n").GetInt32()).Should().Equal(Enumerable.Range(0, count));
    }

    [Fact]
    public async Task WaitForEvent_returns_the_first_matching_event_and_times_out_otherwise()
    {
        //Arrange
        var token = TestContext.Current.CancellationToken;
        var (server, client, peer) = await LoopbackWebSocketServer.ConnectAsync(ChromiumDialect.Instance, token);
        // Disposed in reverse order: the fake browser goes first, so the client does not wait for a close reply.
        await using var clientScope = client;
        await using var serverScope = server;
        using var waiter = client.WaitForEvent("Page.lifecycleEvent", e => e.Params.GetProperty("name").GetString() == "load");
        using var never = client.WaitForEvent("Page.never");

        //Act
        await LoopbackWebSocketServer.SendTextAsync(peer, "{\"method\":\"Page.lifecycleEvent\",\"params\":{\"name\":\"DOMContentLoaded\"}}", token);
        await LoopbackWebSocketServer.SendTextAsync(peer, "{\"method\":\"Page.lifecycleEvent\",\"params\":{\"name\":\"load\",\"loaderId\":\"L1\"}}", token);
        var found = await waiter.WaitAsync(TimeSpan.FromSeconds(5), token);
        Func<Task> act = () => never.WaitAsync(TimeSpan.FromMilliseconds(150), token);

        //Assert
        found.Params.GetProperty("loaderId").GetString().Should().Be("L1");
        found.Sequence.Should().Be(2);
        (await act.Should().ThrowAsync<ProtocolTimeoutException>()).And.Message.Should().Be("Test browser did not send the event 'Page.never' within 150 ms.");
    }

    [Fact]
    public async Task SendAsync_speaks_the_webdriver_bidi_envelope()
    {
        //Arrange
        var token = TestContext.Current.CancellationToken;
        var (server, client, peer) = await LoopbackWebSocketServer.ConnectAsync(BiDiDialect.Instance, token);
        // Disposed in reverse order: the fake browser goes first, so the client does not wait for a close reply.
        await using var clientScope = client;
        await using var serverScope = server;
        var events = new List<string>();
        using var subscription = client.Subscribe("browsingContext.load", e => events.Add(e.Params.GetProperty("url").GetString()));

        //Act
        var ok = client.SendAsync("session.status", null, null, null, token);
        var bad = client.SendAsync("browsingContext.close", new { context = "nope" }, null, null, token);
        var first = await LoopbackWebSocketServer.ReceiveJsonAsync(peer, token);
        var second = await LoopbackWebSocketServer.ReceiveJsonAsync(peer, token);
        await LoopbackWebSocketServer.SendTextAsync(peer, "{\"type\":\"event\",\"method\":\"browsingContext.load\",\"params\":{\"url\":\"about:blank\"}}", token);
        await LoopbackWebSocketServer.SendTextAsync(peer, "{\"type\":\"error\",\"id\":null,\"error\":\"invalid argument\",\"message\":\"unreadable\"}", token);
        await LoopbackWebSocketServer.SendTextAsync(peer, "{\"type\":\"success\",\"id\":" + first.GetProperty("id").GetInt64() + ",\"result\":{\"ready\":true}}", token);
        await LoopbackWebSocketServer.SendTextAsync(peer, "{\"type\":\"error\",\"id\":" + second.GetProperty("id").GetInt64() + ",\"error\":\"no such frame\",\"message\":\"Browsing context nope not found\"}", token);
        var status = await ok;
        Func<Task> act = () => bad;
        var thrown = (await act.Should().ThrowAsync<ProtocolErrorException>()).And;
        await client.FlushEventsAsync(token);

        //Assert
        first.TryGetProperty("sessionId", out _).Should().BeFalse();
        status.GetProperty("ready").GetBoolean().Should().BeTrue();
        thrown.Code.Should().Be("no such frame");
        thrown.Message.Should().Be("Test browser refused 'browsingContext.close': Browsing context nope not found (no such frame).");
        events.Should().Equal("about:blank");
    }

    [Fact]
    public async Task SendAsync_hands_every_message_to_the_protocol_log()
    {
        //Arrange
        var token = TestContext.Current.CancellationToken;
        var server = LoopbackWebSocketServer.Start();
        await using var serverScope = server;
        var sink = new RecordingSink();
        var accept = server.AcceptAsync(token);
        await using var client = await ProtocolConnection.ConnectAsync(server.Url, ChromiumDialect.Instance, "Test browser", sink, TimeSpan.FromSeconds(5), token);
        var peer = await accept;

        //Act
        var call = client.SendAsync("Test.logged", new { x = 1 }, "S9", null, token);
        var command = await LoopbackWebSocketServer.ReceiveJsonAsync(peer, token);
        await LoopbackWebSocketServer.SendTextAsync(peer, "{\"method\":\"Test.event\",\"sessionId\":\"S9\",\"params\":{}}", token);
        await LoopbackWebSocketServer.SendTextAsync(peer, "{\"id\":" + command.GetProperty("id").GetInt64() + ",\"sessionId\":\"S9\",\"result\":{}}", token);
        await call;

        //Assert
        var kinds = sink.Entries.Select(e => e.Kind + ":" + e.Method).ToArray();
        kinds.Should().Equal("Command:Test.logged", "Event:Test.event", "Reply:Test.logged");
        sink.Entries.Should().OnlyContain(e => e.Connection == "Test browser" && e.SessionId == "S9");
        sink.Entries[0].Text.Should().Contain("\"x\":1");
    }

    private sealed class RecordingSink : IProtocolLogSink
    {
        private readonly ConcurrentQueue<ProtocolLogEntry> entries = new ConcurrentQueue<ProtocolLogEntry>();

        public List<ProtocolLogEntry> Entries => entries.ToList();

        public void Write(ProtocolLogEntry entry) => entries.Enqueue(entry);
    }
}
