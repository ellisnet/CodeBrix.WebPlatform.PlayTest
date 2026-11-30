using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Internal;

namespace CodeBrix.WebPlatform.PlayTest.Protocols.Chromium;

/// <summary>A page target that was attached (by auto-attach or explicitly).</summary>
internal sealed class ChromiumAttachedTarget
{
    /// <summary>Creates the record.</summary>
    public ChromiumAttachedTarget(ChromiumSession session, ChromiumTargetInfo targetInfo, bool waitingForDebugger, string parentSessionId)
    {
        Session = session;
        TargetInfo = targetInfo;
        WaitingForDebugger = waitingForDebugger;
        ParentSessionId = parentSessionId;
    }

    /// <summary>The new flat session.</summary>
    public ChromiumSession Session { get; }

    /// <summary>The target as reported at attach time.</summary>
    public ChromiumTargetInfo TargetInfo { get; }

    /// <summary>True when the target is paused until <c>Runtime.runIfWaitingForDebugger</c>.</summary>
    public bool WaitingForDebugger { get; }

    /// <summary>The session the attach was reported on (null: browser level).</summary>
    public string ParentSessionId { get; }
}

/// <summary>
/// The Chromium DevTools protocol client (Chrome and Edge): ONE WebSocket to the browser endpoint,
/// the browser session, and flat sessions for page targets. With <see cref="EnableTargetTrackingAsync"/>
/// every new page (ours and popups) is auto-attached, paused until its session is set up; the client
/// keeps the target list and hands each attached page to <see cref="TargetAttached"/>.
/// </summary>
internal sealed class ChromiumClient : IAsyncDisposable
{
    private readonly ConcurrentDictionary<string, ChromiumSession> sessions = new ConcurrentDictionary<string, ChromiumSession>(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, TaskCompletionSource<ChromiumSession>> sessionsByTarget = new ConcurrentDictionary<string, TaskCompletionSource<ChromiumSession>>(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, ChromiumTargetInfo> targets = new ConcurrentDictionary<string, ChromiumTargetInfo>(StringComparer.Ordinal);
    private readonly List<ProtocolSubscription> subscriptions = new List<ProtocolSubscription>();

    /// <summary>Wraps a started connection (Chromium dialect).</summary>
    /// <param name="connection">The connection.</param>
    public ChromiumClient(ProtocolConnection connection)
    {
        ArgumentNullException.ThrowIfNull(connection);
        Connection = connection;
        BrowserSession = new ChromiumSession(this, null, null);
        // Attach events come at the browser level for browser-level auto-attach and on a page session for
        // session-level auto-attach (out-of-process frames, later phases): listen on every session.
        subscriptions.Add(connection.Subscribe("Target.attachedToTarget", OnAttached, ProtocolConnection.AnySession, OnClosed));
        subscriptions.Add(connection.Subscribe("Target.detachedFromTarget", OnDetached, ProtocolConnection.AnySession));
        subscriptions.Add(connection.Subscribe("Target.targetCreated", OnTargetInfo, null));
        subscriptions.Add(connection.Subscribe("Target.targetInfoChanged", OnTargetInfo, null));
        subscriptions.Add(connection.Subscribe("Target.targetDestroyed", OnTargetDestroyed, null));
    }

    /// <summary>The shared connection.</summary>
    public ProtocolConnection Connection { get; }

    /// <summary>The browser-level session.</summary>
    public ChromiumSession BrowserSession { get; }

    /// <summary>
    /// Called on the dispatch task for every attached page target. Must not block. Set it before
    /// <see cref="EnableTargetTrackingAsync"/>.
    /// </summary>
    public Action<ChromiumAttachedTarget> TargetAttached { get; set; }

    /// <summary>The targets currently known (from discovery events).</summary>
    public IReadOnlyCollection<ChromiumTargetInfo> Targets => targets.Values.ToArray();

    /// <summary>Connects to <c>ws://127.0.0.1:PORT/devtools/browser/ID</c>.</summary>
    public static async Task<ChromiumClient> ConnectAsync(Uri endpoint, string label, IProtocolLogSink logSink, TimeSpan connectTimeout, CancellationToken cancellationToken)
    {
        var connection = await ProtocolConnection.ConnectAsync(endpoint, ChromiumDialect.Instance, label, logSink, connectTimeout, cancellationToken).ConfigureAwait(false);
        return new ChromiumClient(connection);
    }

    /// <summary>
    /// Turns on target discovery and browser-level auto-attach for page targets (flat sessions,
    /// paused at start when <paramref name="waitForDebuggerOnStart"/>).
    /// </summary>
    public async Task EnableTargetTrackingAsync(bool waitForDebuggerOnStart, CancellationToken cancellationToken)
    {
        await BrowserSession.Target.SetDiscoverTargetsAsync(true, cancellationToken).ConfigureAwait(false);
        var pagesOnly = new[] { new ChromiumTargetFilter { Type = "page" } };
        await BrowserSession.Target.SetAutoAttachAsync(true, waitForDebuggerOnStart, pagesOnly, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>The session attached to a target: waits for the auto-attach event if it has not come yet.</summary>
    public async Task<ChromiumSession> WaitForSessionAsync(string targetId, TimeSpan timeout, CancellationToken cancellationToken)
    {
        var completion = sessionsByTarget.GetOrAdd(targetId, _ => NewCompletion());
        if (Connection.IsClosed)
        {
            completion.TrySetException(new ConnectionClosedException("The connection to " + Connection.Label + " was closed while waiting for a page to attach: " + Connection.CloseReason));
        }
        try
        {
            return await completion.Task.WaitAsync(timeout, cancellationToken).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            throw new ProtocolTimeoutException(Connection.Label, "Target.attachedToTarget", timeout, isEvent: true);
        }
    }

    /// <summary>A known session by id, or null.</summary>
    public ChromiumSession GetSession(string sessionId)
        => sessionId != null && sessions.TryGetValue(sessionId, out var session) ? session : null;

    /// <summary>Forgets a target's session record (after the target was closed).</summary>
    public void Forget(string targetId) => sessionsByTarget.TryRemove(targetId, out _);

    /// <summary>Closes the connection.</summary>
    public async ValueTask DisposeAsync()
    {
        foreach (var subscription in subscriptions)
        {
            subscription.Dispose();
        }
        await Connection.DisposeAsync().ConfigureAwait(false);
    }

    private static TaskCompletionSource<ChromiumSession> NewCompletion()
        => new TaskCompletionSource<ChromiumSession>(TaskCreationOptions.RunContinuationsAsynchronously);

    private void OnAttached(ProtocolEvent protocolEvent)
    {
        var parameters = protocolEvent.Params;
        var sessionId = parameters.GetProperty("sessionId").GetString();
        var info = parameters.GetProperty("targetInfo").Deserialize<ChromiumTargetInfo>(JsonDefaults.Protocol);
        bool waiting = parameters.TryGetProperty("waitingForDebugger", out var w) && w.ValueKind == JsonValueKind.True;
        var session = new ChromiumSession(this, sessionId, info.TargetId);
        sessions[sessionId] = session;
        targets[info.TargetId] = info;
        var attached = new ChromiumAttachedTarget(session, info, waiting, protocolEvent.SessionId);
        TargetAttached?.Invoke(attached);
        sessionsByTarget.GetOrAdd(info.TargetId, _ => NewCompletion()).TrySetResult(session);
    }

    private void OnDetached(ProtocolEvent protocolEvent)
    {
        var parameters = protocolEvent.Params;
        if (parameters.TryGetProperty("sessionId", out var id) && sessions.TryRemove(id.GetString(), out var session))
        {
            session.MarkDetached();
            if (session.TargetId != null
                && sessionsByTarget.TryGetValue(session.TargetId, out var completion)
                && completion.Task.IsCompletedSuccessfully
                && ReferenceEquals(completion.Task.Result, session))
            {
                sessionsByTarget.TryRemove(session.TargetId, out _);
            }
        }
    }

    private void OnTargetInfo(ProtocolEvent protocolEvent)
    {
        var info = protocolEvent.Params.GetProperty("targetInfo").Deserialize<ChromiumTargetInfo>(JsonDefaults.Protocol);
        targets[info.TargetId] = info;
    }

    private void OnTargetDestroyed(ProtocolEvent protocolEvent)
    {
        if (protocolEvent.Params.TryGetProperty("targetId", out var id))
        {
            targets.TryRemove(id.GetString(), out _);
        }
    }

    private void OnClosed(string reason)
    {
        foreach (var completion in sessionsByTarget.Values)
        {
            completion.TrySetException(new ConnectionClosedException("The connection to " + Connection.Label + " was closed while waiting for a page to attach: " + reason));
        }
    }
}
