using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace CodeBrix.WebPlatform.PlayTest.Protocols.Chromium;

/// <summary>Typed <c>Page</c> commands.</summary>
internal readonly struct ChromiumPageDomain
{
    private readonly ChromiumSession session;

    /// <summary>Wraps a session.</summary>
    public ChromiumPageDomain(ChromiumSession session)
    {
        this.session = session;
    }

    /// <summary><c>Page.enable</c>: page events (load, frame navigation, dialogs, ...).</summary>
    public Task EnableAsync(CancellationToken cancellationToken)
        => session.SendAsync("Page.enable", null, null, cancellationToken);

    /// <summary><c>Page.setLifecycleEventsEnabled</c>: <c>Page.lifecycleEvent</c> with frame and loader ids.</summary>
    public Task SetLifecycleEventsEnabledAsync(bool enabled, CancellationToken cancellationToken)
        => session.SendAsync("Page.setLifecycleEventsEnabled", new { enabled }, null, cancellationToken);

    /// <summary>
    /// <c>Page.navigate</c>. The reply comes once the response has started (or failed); the load
    /// itself is reported later by <c>Page.lifecycleEvent</c> "load".
    /// </summary>
    public Task<ChromiumNavigateResult> NavigateAsync(string url, TimeSpan? timeout, CancellationToken cancellationToken)
        => session.SendAsync<ChromiumNavigateResult>("Page.navigate", new { url }, timeout, cancellationToken);

    /// <summary><c>Page.navigate</c> with a referrer (sent as given: referrer policy unsafeUrl), or without one when it is null.</summary>
    /// <param name="url">The address.</param>
    /// <param name="referrer">The referrer, or null.</param>
    /// <param name="timeout">The time limit.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The navigation's start.</returns>
    public Task<ChromiumNavigateResult> NavigateAsync(string url, string referrer, TimeSpan? timeout, CancellationToken cancellationToken)
        => referrer == null
            ? NavigateAsync(url, timeout, cancellationToken)
            : session.SendAsync<ChromiumNavigateResult>("Page.navigate", new { url, referrer, referrerPolicy = "unsafeUrl" }, timeout, cancellationToken);

    /// <summary><c>Page.reload</c>; the new document is reported by lifecycle events.</summary>
    public Task ReloadAsync(CancellationToken cancellationToken)
        => session.SendAsync("Page.reload", null, null, cancellationToken);

    /// <summary><c>Page.getNavigationHistory</c>.</summary>
    public Task<ChromiumNavigationHistory> GetNavigationHistoryAsync(CancellationToken cancellationToken)
        => session.SendAsync<ChromiumNavigationHistory>("Page.getNavigationHistory", null, null, cancellationToken);

    /// <summary><c>Page.navigateToHistoryEntry</c>.</summary>
    public Task NavigateToHistoryEntryAsync(int entryId, CancellationToken cancellationToken)
        => session.SendAsync("Page.navigateToHistoryEntry", new { entryId }, null, cancellationToken);

    /// <summary><c>Page.bringToFront</c>.</summary>
    public Task BringToFrontAsync(CancellationToken cancellationToken)
        => session.SendAsync("Page.bringToFront", null, null, cancellationToken);
}

/// <summary>The result of <c>Page.getNavigationHistory</c>.</summary>
internal sealed class ChromiumNavigationHistory
{
    /// <summary>The index of the current entry.</summary>
    public int CurrentIndex { get; set; }

    /// <summary>The entries.</summary>
    public List<ChromiumNavigationEntry> Entries { get; set; }
}

/// <summary>One session-history entry.</summary>
internal sealed class ChromiumNavigationEntry
{
    /// <summary>The entry id.</summary>
    public int Id { get; set; }

    /// <summary>The entry's address.</summary>
    public string Url { get; set; }
}
