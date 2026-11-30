using System.Collections.Generic;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Internal;

namespace CodeBrix.WebPlatform.PlayTest.Protocols.Chromium;

/// <summary>Typed <c>Target</c> commands (browser contexts, targets, attaching).</summary>
internal readonly struct ChromiumTargetDomain
{
    private readonly ChromiumSession session;

    /// <summary>Wraps a session.</summary>
    public ChromiumTargetDomain(ChromiumSession session)
    {
        this.session = session;
    }

    /// <summary><c>Target.setDiscoverTargets</c>: target created / changed / destroyed events.</summary>
    public Task SetDiscoverTargetsAsync(bool discover, CancellationToken cancellationToken)
        => session.SendAsync("Target.setDiscoverTargets", new { discover }, null, cancellationToken);

    /// <summary>
    /// <c>Target.setAutoAttach</c> with flat sessions. With <paramref name="waitForDebuggerOnStart"/>
    /// a new target is paused until <c>Runtime.runIfWaitingForDebugger</c>, so its domains can be
    /// enabled before it loads anything.
    /// </summary>
    public Task SetAutoAttachAsync(bool autoAttach, bool waitForDebuggerOnStart, IReadOnlyList<ChromiumTargetFilter> filter, CancellationToken cancellationToken)
        => session.SendAsync("Target.setAutoAttach", new { autoAttach, waitForDebuggerOnStart, flatten = true, filter }, null, cancellationToken);

    /// <summary><c>Target.createBrowserContext</c>: an isolated profile-like context (own cookies and storage).</summary>
    public async Task<string> CreateBrowserContextAsync(bool disposeOnDetach, CancellationToken cancellationToken)
    {
        var result = await session.SendAsync("Target.createBrowserContext", new { disposeOnDetach }, null, cancellationToken).ConfigureAwait(false);
        return result.GetProperty("browserContextId").GetString();
    }

    /// <summary><c>Target.disposeBrowserContext</c>: closes its pages and drops its data.</summary>
    public Task DisposeBrowserContextAsync(string browserContextId, CancellationToken cancellationToken)
        => session.SendAsync("Target.disposeBrowserContext", new { browserContextId }, null, cancellationToken);

    /// <summary><c>Target.createTarget</c>: a new page (tab) in a context; returns its target id.</summary>
    public async Task<string> CreateTargetAsync(string url, string browserContextId, CancellationToken cancellationToken)
    {
        var result = await session.SendAsync("Target.createTarget", new { url, browserContextId }, null, cancellationToken).ConfigureAwait(false);
        return result.GetProperty("targetId").GetString();
    }

    /// <summary><c>Target.closeTarget</c>.</summary>
    public Task CloseTargetAsync(string targetId, CancellationToken cancellationToken)
        => session.SendAsync("Target.closeTarget", new { targetId }, null, cancellationToken);

    /// <summary><c>Target.getTargetInfo</c>.</summary>
    public async Task<ChromiumTargetInfo> GetTargetInfoAsync(string targetId, CancellationToken cancellationToken)
    {
        var result = await session.SendAsync("Target.getTargetInfo", new { targetId }, null, cancellationToken).ConfigureAwait(false);
        return result.GetProperty("targetInfo").Deserialize<ChromiumTargetInfo>(JsonDefaults.Protocol);
    }

    /// <summary><c>Target.getTargets</c>.</summary>
    public async Task<IReadOnlyList<ChromiumTargetInfo>> GetTargetsAsync(CancellationToken cancellationToken)
    {
        var result = await session.SendAsync("Target.getTargets", null, null, cancellationToken).ConfigureAwait(false);
        return result.GetProperty("targetInfos").Deserialize<List<ChromiumTargetInfo>>(JsonDefaults.Protocol);
    }

    /// <summary><c>Target.attachToTarget</c> with a flat session; returns the session id.</summary>
    public async Task<string> AttachToTargetAsync(string targetId, CancellationToken cancellationToken)
    {
        var result = await session.SendAsync("Target.attachToTarget", new { targetId, flatten = true }, null, cancellationToken).ConfigureAwait(false);
        return result.GetProperty("sessionId").GetString();
    }
}
