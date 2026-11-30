using System;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace CodeBrix.WebPlatform.PlayTest.Protocols;

/// <summary>One event received from the browser. <see cref="Params"/> is a private copy, safe to keep.</summary>
internal sealed class ProtocolEvent
{
    /// <summary>Creates an event.</summary>
    public ProtocolEvent(long sequence, string method, string sessionId, JsonElement parameters, DateTimeOffset receivedAt)
    {
        Sequence = sequence;
        Method = method;
        SessionId = sessionId;
        Params = parameters;
        ReceivedAt = receivedAt;
    }

    /// <summary>The position of the event among all events of its connection, from 1.</summary>
    public long Sequence { get; }

    /// <summary>The event name, such as "Page.loadEventFired" or "browsingContext.load".</summary>
    public string Method { get; }

    /// <summary>The Chromium flat-session id the event belongs to; null for browser-level events and for BiDi.</summary>
    public string SessionId { get; }

    /// <summary>The event's parameters (an empty object when it has none).</summary>
    public JsonElement Params { get; }

    /// <summary>When the receive loop read the event.</summary>
    public DateTimeOffset ReceivedAt { get; }
}

/// <summary>
/// One subscription on a <see cref="ProtocolConnection"/>. Handlers run on the connection's single
/// dispatch task, in the order events arrived; they must not block (start work and return).
/// </summary>
internal sealed class ProtocolSubscription : IDisposable
{
    private readonly ProtocolConnection owner;
    private int active = 1;

    /// <summary>Creates a subscription; <see cref="ProtocolConnection.Subscribe"/> registers it.</summary>
    internal ProtocolSubscription(ProtocolConnection owner, string method, string sessionId, Action<ProtocolEvent> handler, Action<string> onClosed)
    {
        this.owner = owner;
        Method = method;
        SessionId = sessionId;
        Handler = handler;
        OnClosed = onClosed;
    }

    /// <summary>The event name, or null for every event.</summary>
    public string Method { get; }

    /// <summary>The session filter (<see cref="ProtocolConnection.AnySession"/>, null for browser level, or an id).</summary>
    public string SessionId { get; }

    /// <summary>The handler.</summary>
    public Action<ProtocolEvent> Handler { get; }

    /// <summary>Called once with the close reason when the connection ends; may be null.</summary>
    public Action<string> OnClosed { get; }

    /// <summary>False once disposed.</summary>
    public bool IsActive => Volatile.Read(ref active) == 1;

    /// <summary>True when the event is one this subscription wants.</summary>
    /// <param name="protocolEvent">The event.</param>
    /// <returns>True to deliver.</returns>
    public bool Matches(ProtocolEvent protocolEvent)
        => IsActive
            && (Method == null || string.Equals(Method, protocolEvent.Method, StringComparison.Ordinal))
            && (string.Equals(SessionId, ProtocolConnection.AnySession, StringComparison.Ordinal) || string.Equals(SessionId, protocolEvent.SessionId, StringComparison.Ordinal));

    /// <summary>Stops delivery (an event already being delivered may still arrive).</summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref active, 0) == 1)
        {
            owner.Unsubscribe(this);
        }
    }
}

/// <summary>
/// Waits for one event. Create it BEFORE sending the command that causes the event, so the event
/// cannot be missed; then await <see cref="WaitAsync"/>.
/// </summary>
internal sealed class EventWaiter : IDisposable
{
    private readonly TaskCompletionSource<ProtocolEvent> completion = new TaskCompletionSource<ProtocolEvent>(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly ProtocolConnection connection;
    private readonly string method;
    private readonly Func<ProtocolEvent, bool> predicate;
    private ProtocolSubscription subscription;

    /// <summary>Creates and registers the waiter.</summary>
    internal EventWaiter(ProtocolConnection connection, string method, string sessionId, Func<ProtocolEvent, bool> predicate)
    {
        this.connection = connection;
        this.method = method;
        this.predicate = predicate;
        subscription = connection.Subscribe(method, OnEvent, sessionId, OnClosed);
    }

    /// <summary>Completes with the first matching event.</summary>
    public Task<ProtocolEvent> Task => completion.Task;

    /// <summary>Waits for the event.</summary>
    /// <param name="timeout">The limit.</param>
    /// <param name="cancellationToken">Cancels the wait.</param>
    /// <returns>The event.</returns>
    /// <exception cref="ProtocolTimeoutException">The event did not come in time.</exception>
    /// <exception cref="ConnectionClosedException">The connection ended first.</exception>
    public async Task<ProtocolEvent> WaitAsync(TimeSpan timeout, CancellationToken cancellationToken)
    {
        try
        {
            return await completion.Task.WaitAsync(timeout, cancellationToken).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            throw new ProtocolTimeoutException(connection.Label, method, timeout, isEvent: true);
        }
        finally
        {
            Dispose();
        }
    }

    /// <summary>Stops waiting.</summary>
    public void Dispose()
    {
        var current = Interlocked.Exchange(ref subscription, null);
        current?.Dispose();
    }

    private void OnEvent(ProtocolEvent protocolEvent)
    {
        bool matched;
        try
        {
            matched = predicate == null || predicate(protocolEvent);
        }
        catch (Exception ex)
        {
            completion.TrySetException(ex);
            Dispose();
            return;
        }
        if (matched && completion.TrySetResult(protocolEvent))
        {
            Dispose();
        }
    }

    private void OnClosed(string reason)
        => completion.TrySetException(new ConnectionClosedException(
            "The connection to " + connection.Label + " was closed while waiting for the event '" + method + "': " + reason));
}
