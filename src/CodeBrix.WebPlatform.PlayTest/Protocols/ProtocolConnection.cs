using System;
using System.Buffers;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net.WebSockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Internal;

namespace CodeBrix.WebPlatform.PlayTest.Protocols;

/// <summary>
/// A WebSocket + JSON connection to a browser's automation endpoint, shared by the Chromium and
/// WebDriver BiDi clients (the envelope differences live in a <see cref="ProtocolDialect"/>).
/// <para>
/// One receive loop reads every message (any size, any number of fragments) and completes the
/// matching pending command at once; events go into an ordered queue served by ONE dispatch task.
/// A slow or waiting event handler therefore never holds up replies. That matters on Firefox, where
/// a click that opens a dialog is not answered until the dialog is handled: the dialog event is
/// dispatched while the click is still pending, its handler sends the answer, and both replies
/// arrive through the free receive loop.
/// </para>
/// <para>
/// Senders may call from any thread at once (one send at a time on the socket). Each call has its
/// own time limit and cancellation token; cancelling a call never disturbs the socket. When the
/// connection ends, every pending call and every event waiter fails with a
/// <see cref="ConnectionClosedException"/> that says why (the reason can be enriched through
/// <see cref="CloseReasonResolver"/>, which the launcher uses to report a crashed browser).
/// </para>
/// </summary>
internal sealed class ProtocolConnection : IAsyncDisposable
{
    /// <summary>The session filter that matches events of every session (and of none).</summary>
    public const string AnySession = "*";

    /// <summary>The time limit for a command when the caller gives none.</summary>
    public static readonly TimeSpan DefaultCommandTimeout = TimeSpan.FromSeconds(30);

    private const int ReceiveChunk = 64 * 1024;
    private const int KeepBufferBelow = 4 * 1024 * 1024;
    private const int LogTextLimit = 4096;

    private readonly WebSocket socket;
    private readonly ProtocolDialect dialect;
    private readonly IProtocolLogSink logSink;
    private readonly ConcurrentDictionary<long, PendingCall> pending = new ConcurrentDictionary<long, PendingCall>();
    private readonly SemaphoreSlim sendLock = new SemaphoreSlim(1, 1);
    private readonly Channel<object> dispatchQueue = Channel.CreateUnbounded<object>(new UnboundedChannelOptions { SingleReader = true, SingleWriter = false });
    private readonly CancellationTokenSource lifetime = new CancellationTokenSource();
    private readonly TaskCompletionSource<string> closed = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly object subscriptionGate = new object();
    private ProtocolSubscription[] subscriptions = Array.Empty<ProtocolSubscription>();
    private bool dispatchEnded;
    private long nextId;
    private long nextSequence;
    private string abortReason;
    private Task receiveLoop = Task.CompletedTask;
    private Task dispatchLoop = Task.CompletedTask;

    /// <summary>Wraps an open WebSocket. Call <see cref="Start"/> once to begin reading.</summary>
    /// <param name="socket">The open socket (client side in the library; either side in tests).</param>
    /// <param name="dialect">The protocol envelope.</param>
    /// <param name="label">A name for messages, such as "Chrome 158.0.8127.88".</param>
    /// <param name="logSink">Receives every message; may be null.</param>
    public ProtocolConnection(WebSocket socket, ProtocolDialect dialect, string label, IProtocolLogSink logSink)
    {
        ArgumentNullException.ThrowIfNull(socket);
        ArgumentNullException.ThrowIfNull(dialect);
        this.socket = socket;
        this.dialect = dialect;
        this.logSink = logSink;
        Label = string.IsNullOrEmpty(label) ? dialect.Name : label;
    }

    /// <summary>The name used in messages.</summary>
    public string Label { get; }

    /// <summary>The time limit for commands sent without one.</summary>
    public TimeSpan CommandTimeout { get; set; } = DefaultCommandTimeout;

    /// <summary>The largest incoming message accepted (full-page screenshots are tens of megabytes of base64).</summary>
    public long MaxMessageBytes { get; set; } = 512L * 1024 * 1024;

    /// <summary>
    /// Called once, on the receive loop, with the raw reason when the connection ends; returns the
    /// reason to report (for example "Chrome exited unexpectedly with exit code 137 ..."). May be null.
    /// </summary>
    public Func<string, string> CloseReasonResolver { get; set; }

    /// <summary>True once the connection has ended.</summary>
    public bool IsClosed => closed.Task.IsCompleted;

    /// <summary>Why the connection ended; null while open.</summary>
    public string CloseReason => closed.Task.IsCompleted ? closed.Task.Result : null;

    /// <summary>Completes with the close reason when the connection ends.</summary>
    public Task<string> Closed => closed.Task;

    /// <summary>The number of commands awaiting an answer (for tests and diagnostics).</summary>
    public int PendingCount => pending.Count;

    /// <summary>Opens a client WebSocket to a browser endpoint and starts reading.</summary>
    /// <param name="endpoint">The ws:// address.</param>
    /// <param name="dialect">The protocol envelope.</param>
    /// <param name="label">A name for messages.</param>
    /// <param name="logSink">Receives every message; may be null.</param>
    /// <param name="connectTimeout">The limit for the handshake.</param>
    /// <param name="cancellationToken">Cancels the attempt.</param>
    /// <returns>The started connection.</returns>
    public static async Task<ProtocolConnection> ConnectAsync(Uri endpoint, ProtocolDialect dialect, string label, IProtocolLogSink logSink, TimeSpan connectTimeout, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(endpoint);
        var socket = new ClientWebSocket();
        // No keep-alive pings (the browsers do not need them), no proxy for a loopback address, and NO Origin
        // header: both Chromium (HTTP 403) and Firefox (HTTP 400) refuse a handshake that carries a foreign
        // Origin; ClientWebSocket sends none by default (proved in phase 1).
        socket.Options.KeepAliveInterval = TimeSpan.Zero;
        socket.Options.Proxy = null;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(connectTimeout);
        try
        {
            await socket.ConnectAsync(endpoint, timeout.Token).ConfigureAwait(false);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
        var connection = new ProtocolConnection(socket, dialect, label, logSink);
        connection.Start();
        return connection;
    }

    /// <summary>Starts the receive loop and the dispatch task.</summary>
    public void Start()
    {
        receiveLoop = Task.Run(ReceiveLoopAsync);
        dispatchLoop = Task.Run(DispatchLoopAsync);
    }

    /// <summary>Sends a command and returns its raw result (an empty object when the reply has none).</summary>
    /// <param name="method">The command, such as "Page.navigate" or "browsingContext.navigate".</param>
    /// <param name="parameters">Null, a <see cref="JsonElement"/>, a <see cref="JsonNode"/>, or any object serialised with camelCase names (nulls left out).</param>
    /// <param name="sessionId">The Chromium flat-session id, or null for the browser level (and for BiDi).</param>
    /// <param name="timeout">The limit for the answer; <see cref="CommandTimeout"/> when null.</param>
    /// <param name="cancellationToken">Cancels this call only.</param>
    /// <returns>The result.</returns>
    /// <exception cref="ProtocolErrorException">The browser answered with an error.</exception>
    /// <exception cref="ProtocolTimeoutException">No answer in time.</exception>
    /// <exception cref="ConnectionClosedException">The connection ended.</exception>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public async Task<JsonElement> SendAsync(string method, object parameters = null, string sessionId = null, TimeSpan? timeout = null, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(method);
        ThrowIfClosed(method);
        cancellationToken.ThrowIfCancellationRequested();
        var limit = timeout ?? CommandTimeout;
        long id = Interlocked.Increment(ref nextId);
        byte[] bytes = Serialize(id, method, ToParameters(parameters), sessionId);

        var call = new PendingCall(method, sessionId);
        pending[id] = call;
        // The close path sets "closed" BEFORE it fails the pending calls, so a call registered after that
        // sweep is caught here instead of waiting forever.
        if (IsClosed)
        {
            pending.TryRemove(id, out _);
            ThrowIfClosed(method);
        }

        try
        {
            await sendLock.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                ThrowIfClosed(method);
                Log(ProtocolLogDirection.Sent, ProtocolLogKind.Command, id, method, sessionId, bytes);
                // Never the caller's token here: cancelling a WebSocket send aborts the whole socket.
                await socket.SendAsync(bytes, WebSocketMessageType.Text, true, lifetime.Token).ConfigureAwait(false);
            }
            finally
            {
                sendLock.Release();
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            pending.TryRemove(id, out _);
            throw;
        }
        catch (PlayTestException)
        {
            pending.TryRemove(id, out _);
            throw;
        }
        catch (Exception ex) when (ex is WebSocketException || ex is IOException || ex is ObjectDisposedException
                                   || ex is InvalidOperationException || ex is OperationCanceledException)
        {
            pending.TryRemove(id, out _);
            var reason = await ReasonSoonAsync(ex.Message).ConfigureAwait(false);
            throw new ConnectionClosedException(ClosedWhileMessage("sending '" + method + "'", reason), ex);
        }

        try
        {
            return await call.Task.WaitAsync(limit, cancellationToken).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            pending.TryRemove(id, out _);
            throw new ProtocolTimeoutException(Label, method, limit);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            pending.TryRemove(id, out _);
            throw;
        }
    }

    /// <summary>Sends a command and reads its result as <typeparamref name="TResult"/> (camelCase, case-insensitive).</summary>
    /// <typeparam name="TResult">The result type.</typeparam>
    /// <param name="method">The command.</param>
    /// <param name="parameters">The parameters (see <see cref="SendAsync(string, object, string, TimeSpan?, CancellationToken)"/>).</param>
    /// <param name="sessionId">The Chromium flat-session id, or null.</param>
    /// <param name="timeout">The limit, or null for <see cref="CommandTimeout"/>.</param>
    /// <param name="cancellationToken">Cancels this call only.</param>
    /// <returns>The typed result.</returns>
    public async Task<TResult> SendAsync<TResult>(string method, object parameters = null, string sessionId = null, TimeSpan? timeout = null, CancellationToken cancellationToken = default)
    {
        var result = await SendAsync(method, parameters, sessionId, timeout, cancellationToken).ConfigureAwait(false);
        try
        {
            return result.Deserialize<TResult>(JsonDefaults.Protocol);
        }
        catch (JsonException ex)
        {
            throw new PlayTestException(Label + " answered '" + method + "' with a result PlayTest could not read: " + ex.Message, ex);
        }
    }

    /// <summary>
    /// Subscribes to events. The handler runs on the dispatch task, in arrival order, and must not
    /// block: it may start protocol calls but must not wait for them synchronously.
    /// </summary>
    /// <param name="method">The event name, or null for every event.</param>
    /// <param name="handler">The handler.</param>
    /// <param name="sessionId"><see cref="AnySession"/> (the default), null for browser-level events only, or a session id.</param>
    /// <param name="onClosed">Called once with the reason when the connection ends; may be null.</param>
    /// <returns>Dispose to unsubscribe.</returns>
    public ProtocolSubscription Subscribe(string method, Action<ProtocolEvent> handler, string sessionId = AnySession, Action<string> onClosed = null)
    {
        ArgumentNullException.ThrowIfNull(handler);
        var subscription = new ProtocolSubscription(this, method, sessionId, handler, onClosed);
        bool alreadyEnded;
        lock (subscriptionGate)
        {
            alreadyEnded = dispatchEnded;
            if (!alreadyEnded)
            {
                var next = new ProtocolSubscription[subscriptions.Length + 1];
                Array.Copy(subscriptions, next, subscriptions.Length);
                next[^1] = subscription;
                Volatile.Write(ref subscriptions, next);
            }
        }
        if (alreadyEnded)
        {
            onClosed?.Invoke(CloseReason ?? "the connection is closed");
        }
        return subscription;
    }

    /// <summary>Creates a waiter for one event; create it before sending the command that causes it.</summary>
    /// <param name="method">The event name.</param>
    /// <param name="predicate">Further condition on the event, or null.</param>
    /// <param name="sessionId"><see cref="AnySession"/>, null for browser level, or a session id.</param>
    /// <returns>The waiter.</returns>
    public EventWaiter WaitForEvent(string method, Func<ProtocolEvent, bool> predicate = null, string sessionId = AnySession)
        => new EventWaiter(this, method, sessionId, predicate);

    /// <summary>Completes when every event received before this call has been handed to the handlers.</summary>
    /// <param name="cancellationToken">Cancels the wait.</param>
    /// <returns>The wait.</returns>
    public Task FlushEventsAsync(CancellationToken cancellationToken = default)
    {
        var barrier = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        if (!dispatchQueue.Writer.TryWrite(barrier))
        {
            return dispatchLoop.WaitAsync(cancellationToken);
        }
        return barrier.Task.WaitAsync(cancellationToken);
    }

    /// <summary>
    /// Fails every call still under way on a session the browser has detached, with the error the browser gives a command
    /// sent on it later. Chrome leaves some of them without any answer (Network.getResponseBody and DOM.getDocument among
    /// them) when the page goes first, and they would wait until <see cref="CommandTimeout"/>.
    /// </summary>
    /// <param name="sessionId">The Chromium flat-session id.</param>
    public void FailSession(string sessionId)
    {
        ArgumentException.ThrowIfNullOrEmpty(sessionId);
        foreach (var pair in pending)
        {
            if (string.Equals(pair.Value.SessionId, sessionId, StringComparison.Ordinal) && pending.TryRemove(pair.Key, out var call))
            {
                call.Fail(new ProtocolErrorException(Label, call.Method, "-32001", "Session with given id not found: the page closed before the answer"));
            }
        }
    }

    /// <summary>
    /// Ends the connection at once with a reason (for example "the browser process exited"); every
    /// pending call fails with it. The first reason given wins.
    /// </summary>
    /// <param name="reason">The reason for messages.</param>
    public void Abort(string reason)
    {
        Interlocked.CompareExchange(ref abortReason, reason, null);
        try
        {
            lifetime.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }
        try
        {
            socket.Abort();
        }
        catch (ObjectDisposedException)
        {
        }
    }

    /// <summary>Closes the WebSocket politely (close handshake), then waits for the loops to end.</summary>
    /// <param name="timeout">The limit for the handshake.</param>
    /// <returns>The work.</returns>
    public async Task CloseAsync(TimeSpan timeout)
    {
        Interlocked.CompareExchange(ref abortReason, "PlayTest closed the connection", null);
        if (!IsClosed && socket.State == WebSocketState.Open)
        {
            using var cts = new CancellationTokenSource(timeout);
            try
            {
                await sendLock.WaitAsync(cts.Token).ConfigureAwait(false);
                try
                {
                    await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "closing", cts.Token).ConfigureAwait(false);
                }
                finally
                {
                    sendLock.Release();
                }
                await receiveLoop.WaitAsync(cts.Token).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is WebSocketException || ex is OperationCanceledException || ex is ObjectDisposedException || ex is InvalidOperationException || ex is IOException)
            {
                // Fall through to the abort.
            }
        }
        Abort("PlayTest closed the connection");
        await WaitForLoopsAsync(timeout).ConfigureAwait(false);
    }

    /// <summary>Closes the connection (politely when still open) and releases the socket.</summary>
    /// <returns>The work.</returns>
    public async ValueTask DisposeAsync()
    {
        await CloseAsync(TimeSpan.FromSeconds(2)).ConfigureAwait(false);
        socket.Dispose();
    }

    /// <summary>Removes a subscription; called by <see cref="ProtocolSubscription.Dispose"/>.</summary>
    /// <param name="subscription">The subscription.</param>
    internal void Unsubscribe(ProtocolSubscription subscription)
    {
        lock (subscriptionGate)
        {
            int index = Array.IndexOf(subscriptions, subscription);
            if (index < 0)
            {
                return;
            }
            var next = new ProtocolSubscription[subscriptions.Length - 1];
            Array.Copy(subscriptions, 0, next, 0, index);
            Array.Copy(subscriptions, index + 1, next, index, subscriptions.Length - index - 1);
            Volatile.Write(ref subscriptions, next);
        }
    }

    // ------------------------------------------------------------------ receive and dispatch

    private async Task ReceiveLoopAsync()
    {
        string reason = null;
        var buffer = new ArrayBufferWriter<byte>(ReceiveChunk);
        try
        {
            while (reason == null)
            {
                buffer.ResetWrittenCount();
                ValueWebSocketReceiveResult result;
                do
                {
                    result = await socket.ReceiveAsync(buffer.GetMemory(ReceiveChunk), lifetime.Token).ConfigureAwait(false);
                    if (result.MessageType == WebSocketMessageType.Close)
                    {
                        var description = socket.CloseStatusDescription;
                        reason = "the browser closed the connection"
                                 + (string.IsNullOrEmpty(description) ? "" : " (" + description + ")");
                        break;
                    }
                    buffer.Advance(result.Count);
                    if (buffer.WrittenCount > MaxMessageBytes)
                    {
                        throw new InvalidDataException("a message from the browser exceeded " + MaxMessageBytes.ToString(CultureInfo.InvariantCulture) + " bytes");
                    }
                }
                while (!result.EndOfMessage);

                if (reason == null)
                {
                    // Half a character in a text would make the text unreadable; the buffer is this loop's own.
                    LoneSurrogates.Replace(MemoryMarshal.AsMemory(buffer.WrittenMemory).Span);
                    HandleMessage(buffer.WrittenMemory);
                    if (buffer.Capacity > KeepBufferBelow)
                    {
                        buffer = new ArrayBufferWriter<byte>(ReceiveChunk);
                    }
                }
            }
        }
        catch (OperationCanceledException)
        {
            reason = "the connection was aborted";
        }
        catch (WebSocketException ex)
        {
            reason = "the connection dropped (" + ex.Message + ")";
        }
        catch (Exception ex) when (ex is IOException || ex is InvalidDataException || ex is ObjectDisposedException || ex is InvalidOperationException)
        {
            reason = "the connection failed (" + ex.Message + ")";
        }
        Shutdown(reason);
    }

    private void HandleMessage(ReadOnlyMemory<byte> message)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(message, JsonDefaults.Document);
        }
        catch (JsonException)
        {
            Log(ProtocolLogDirection.Received, ProtocolLogKind.Unmatched, 0, null, null, message.Span);
            return;
        }
        using (document)
        {
            var incoming = dialect.Classify(document.RootElement);
            switch (incoming.Kind)
            {
                case IncomingKind.Reply:
                    if (incoming.Id >= 0 && pending.TryRemove(incoming.Id, out var call))
                    {
                        Log(ProtocolLogDirection.Received, ProtocolLogKind.Reply, incoming.Id, call.Method, incoming.SessionId, message.Span);
                        call.Complete(incoming.Payload.ValueKind == JsonValueKind.Undefined ? JsonDefaults.EmptyObject : incoming.Payload.Clone());
                    }
                    else
                    {
                        // A late answer to a call that timed out or was cancelled.
                        Log(ProtocolLogDirection.Received, ProtocolLogKind.Unmatched, incoming.Id, null, incoming.SessionId, message.Span);
                    }
                    break;

                case IncomingKind.ErrorReply:
                    if (incoming.Id >= 0 && pending.TryRemove(incoming.Id, out var failed))
                    {
                        Log(ProtocolLogDirection.Received, ProtocolLogKind.ErrorReply, incoming.Id, failed.Method, incoming.SessionId, message.Span);
                        failed.Fail(new ProtocolErrorException(Label, failed.Method, incoming.ErrorCode, incoming.ErrorMessage));
                    }
                    else
                    {
                        Log(ProtocolLogDirection.Received, ProtocolLogKind.Unmatched, incoming.Id, null, incoming.SessionId, message.Span);
                    }
                    break;

                case IncomingKind.Event:
                    Log(ProtocolLogDirection.Received, ProtocolLogKind.Event, 0, incoming.Method, incoming.SessionId, message.Span);
                    var parameters = incoming.Payload.ValueKind == JsonValueKind.Undefined ? JsonDefaults.EmptyObject : incoming.Payload.Clone();
                    dispatchQueue.Writer.TryWrite(new ProtocolEvent(Interlocked.Increment(ref nextSequence), incoming.Method, incoming.SessionId, parameters, DateTimeOffset.UtcNow));
                    break;

                default:
                    Log(ProtocolLogDirection.Received, ProtocolLogKind.Unmatched, incoming.Id < 0 ? 0 : incoming.Id, null, incoming.SessionId, message.Span);
                    break;
            }
        }
    }

    private async Task DispatchLoopAsync()
    {
        try
        {
            await foreach (var item in dispatchQueue.Reader.ReadAllAsync().ConfigureAwait(false))
            {
                if (item is TaskCompletionSource<bool> barrier)
                {
                    barrier.TrySetResult(true);
                    continue;
                }
                var protocolEvent = (ProtocolEvent)item;
                foreach (var subscription in Volatile.Read(ref subscriptions))
                {
                    if (!subscription.Matches(protocolEvent))
                    {
                        continue;
                    }
                    try
                    {
                        subscription.Handler(protocolEvent);
                    }
                    catch (Exception ex)
                    {
                        LogText(ProtocolLogKind.HandlerError, protocolEvent.Method, protocolEvent.SessionId, ex.ToString());
                    }
                }
            }
        }
        finally
        {
            ProtocolSubscription[] last;
            lock (subscriptionGate)
            {
                dispatchEnded = true;
                last = subscriptions;
            }
            var reason = CloseReason ?? "the connection is closed";
            foreach (var subscription in last)
            {
                if (subscription.IsActive && subscription.OnClosed != null)
                {
                    try
                    {
                        subscription.OnClosed(reason);
                    }
                    catch (Exception ex)
                    {
                        LogText(ProtocolLogKind.HandlerError, subscription.Method, subscription.SessionId, ex.ToString());
                    }
                }
            }
        }
    }

    private void Shutdown(string rawReason)
    {
        var reason = Volatile.Read(ref abortReason) ?? rawReason ?? "the connection ended";
        var resolver = CloseReasonResolver;
        if (resolver != null)
        {
            try
            {
                reason = resolver(reason) ?? reason;
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                // Keep the raw reason.
            }
        }
        // Order matters: mark closed first, then fail what is pending (see SendAsync).
        closed.TrySetResult(reason);
        LogText(ProtocolLogKind.Closed, null, null, reason);
        foreach (var pair in pending)
        {
            if (pending.TryRemove(pair.Key, out var call))
            {
                call.Fail(new ConnectionClosedException(ClosedWhileMessage("waiting for the answer to '" + call.Method + "'", reason)));
            }
        }
        dispatchQueue.Writer.TryComplete();
        if (socket.State == WebSocketState.CloseReceived)
        {
            _ = AnswerCloseAsync();
        }
    }

    private async Task AnswerCloseAsync()
    {
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(1));
            await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "closed", cts.Token).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is WebSocketException || ex is OperationCanceledException || ex is ObjectDisposedException || ex is InvalidOperationException || ex is IOException)
        {
            // The peer is gone; nothing to answer.
        }
    }

    private async Task WaitForLoopsAsync(TimeSpan timeout)
    {
        try
        {
            await Task.WhenAll(receiveLoop, dispatchLoop).WaitAsync(timeout).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            // A handler is still running; the loops end on their own.
        }
    }

    // ------------------------------------------------------------------ helpers

    private async Task<string> ReasonSoonAsync(string fallback)
    {
        // A send that fails usually means the receive loop is about to report why; give it a moment.
        try
        {
            return await closed.Task.WaitAsync(TimeSpan.FromMilliseconds(500)).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            return fallback;
        }
    }

    private void ThrowIfClosed(string method)
    {
        if (closed.Task.IsCompleted)
        {
            throw new ConnectionClosedException(ClosedWhileMessage("sending '" + method + "'", closed.Task.Result));
        }
    }

    private string ClosedWhileMessage(string activity, string reason)
        => "The connection to " + Label + " was closed while " + activity + ": " + reason;

    private byte[] Serialize(long id, string method, JsonElement parameters, string sessionId)
    {
        var output = new ArrayBufferWriter<byte>(256);
        using (var writer = new Utf8JsonWriter(output, JsonDefaults.Writer))
        {
            dialect.WriteCommand(writer, id, method, parameters, sessionId);
        }
        return output.WrittenSpan.ToArray();
    }

    private static JsonElement ToParameters(object parameters)
    {
        switch (parameters)
        {
            case null:
                return JsonDefaults.EmptyObject;
            case JsonElement element:
                return element.ValueKind == JsonValueKind.Undefined ? JsonDefaults.EmptyObject : element;
            case JsonNode node:
                return JsonSerializer.SerializeToElement(node, JsonDefaults.Protocol);
            default:
                return JsonSerializer.SerializeToElement(parameters, parameters.GetType(), JsonDefaults.Protocol);
        }
    }

    private void Log(ProtocolLogDirection direction, ProtocolLogKind kind, long id, string method, string sessionId, ReadOnlySpan<byte> message)
    {
        var sink = logSink;
        if (sink == null)
        {
            return;
        }
        var text = message.Length > LogTextLimit
            ? Encoding.UTF8.GetString(message.Slice(0, LogTextLimit)) + "...(" + message.Length.ToString(CultureInfo.InvariantCulture) + " bytes)"
            : Encoding.UTF8.GetString(message);
        WriteToSink(sink, new ProtocolLogEntry
        {
            Timestamp = DateTimeOffset.UtcNow,
            Connection = Label,
            Direction = direction,
            Kind = kind,
            Id = id,
            Method = method,
            SessionId = sessionId,
            Length = message.Length,
            Text = text,
        });
    }

    private void LogText(ProtocolLogKind kind, string method, string sessionId, string text)
    {
        var sink = logSink;
        if (sink == null)
        {
            return;
        }
        WriteToSink(sink, new ProtocolLogEntry
        {
            Timestamp = DateTimeOffset.UtcNow,
            Connection = Label,
            Direction = ProtocolLogDirection.Received,
            Kind = kind,
            Method = method,
            SessionId = sessionId,
            Length = text?.Length ?? 0,
            Text = text,
        });
    }

    private static void WriteToSink(IProtocolLogSink sink, ProtocolLogEntry entry)
    {
        try
        {
            sink.Write(entry);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // A faulty sink must never break the connection.
        }
    }

    /// <summary>A command awaiting its answer.</summary>
    private sealed class PendingCall
    {
        private readonly TaskCompletionSource<JsonElement> completion = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);

        public PendingCall(string method, string sessionId)
        {
            Method = method;
            SessionId = sessionId;
        }

        public string Method { get; }

        public string SessionId { get; }

        public Task<JsonElement> Task => completion.Task;

        public void Complete(JsonElement result) => completion.TrySetResult(result);

        public void Fail(Exception exception) => completion.TrySetException(exception);
    }
}
