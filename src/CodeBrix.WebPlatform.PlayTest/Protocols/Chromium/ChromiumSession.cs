using System;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace CodeBrix.WebPlatform.PlayTest.Protocols.Chromium;

/// <summary>
/// One Chromium protocol session on the shared WebSocket: the browser itself (<see cref="SessionId"/>
/// null) or a flat session attached to a target (every message carries its <c>sessionId</c>).
/// Typed commands are grouped by domain (<see cref="Target"/>, <see cref="Page"/>, ...); adding a
/// domain means adding one small struct and one property here.
/// </summary>
internal sealed class ChromiumSession
{
    private volatile bool detached;

    /// <summary>Creates a session handle; the client creates these.</summary>
    /// <param name="client">The owning client.</param>
    /// <param name="sessionId">The flat-session id, or null for the browser session.</param>
    /// <param name="targetId">The attached target, or null for the browser session.</param>
    internal ChromiumSession(ChromiumClient client, string sessionId, string targetId)
    {
        Client = client;
        SessionId = sessionId;
        TargetId = targetId;
    }

    /// <summary>The client this session belongs to.</summary>
    public ChromiumClient Client { get; }

    /// <summary>The shared connection.</summary>
    public ProtocolConnection Connection => Client.Connection;

    /// <summary>The flat-session id; null for the browser session.</summary>
    public string SessionId { get; }

    /// <summary>The target id; null for the browser session.</summary>
    public string TargetId { get; }

    /// <summary>True once the browser reported <c>Target.detachedFromTarget</c> for this session.</summary>
    public bool IsDetached => detached;

    /// <summary>The <c>Target</c> domain.</summary>
    public ChromiumTargetDomain Target => new ChromiumTargetDomain(this);

    /// <summary>The <c>Browser</c> domain (browser session only).</summary>
    public ChromiumBrowserDomain Browser => new ChromiumBrowserDomain(this);

    /// <summary>The <c>Page</c> domain.</summary>
    public ChromiumPageDomain Page => new ChromiumPageDomain(this);

    /// <summary>The <c>Runtime</c> domain.</summary>
    public ChromiumRuntimeDomain Runtime => new ChromiumRuntimeDomain(this);

    /// <summary>The <c>DOM</c> domain.</summary>
    public ChromiumDomDomain Dom => new ChromiumDomDomain(this);

    /// <summary>The <c>Emulation</c> domain.</summary>
    public ChromiumEmulationDomain Emulation => new ChromiumEmulationDomain(this);

    /// <summary>The <c>Network</c> domain.</summary>
    public ChromiumNetworkDomain Network => new ChromiumNetworkDomain(this);

    /// <summary>Sends a command on this session and returns the raw result.</summary>
    public Task<JsonElement> SendAsync(string method, object parameters = null, TimeSpan? timeout = null, CancellationToken cancellationToken = default)
        => Connection.SendAsync(method, parameters, SessionId, timeout, cancellationToken);

    /// <summary>Sends a command on this session and returns the typed result.</summary>
    public Task<TResult> SendAsync<TResult>(string method, object parameters = null, TimeSpan? timeout = null, CancellationToken cancellationToken = default)
        => Connection.SendAsync<TResult>(method, parameters, SessionId, timeout, cancellationToken);

    /// <summary>Subscribes to this session's events (for the browser session: browser-level events only).</summary>
    public ProtocolSubscription Subscribe(string method, Action<ProtocolEvent> handler)
        => Connection.Subscribe(method, handler, SessionId);

    /// <summary>Creates a waiter for one of this session's events; create it before the command that causes it.</summary>
    public EventWaiter WaitForEvent(string method, Func<ProtocolEvent, bool> predicate = null)
        => Connection.WaitForEvent(method, predicate, SessionId);

    /// <summary>Marks the session detached; called by the client.</summary>
    internal void MarkDetached() => detached = true;
}
