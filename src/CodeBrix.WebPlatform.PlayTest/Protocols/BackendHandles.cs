using System;
using System.Text.Json;

namespace CodeBrix.WebPlatform.PlayTest.Protocols;

/// <summary>
/// An isolated browser context as the engine sees it: a Chromium browser context or a BiDi user
/// context. Opaque to the engine; only its back end reads <see cref="Id"/>.
/// </summary>
internal sealed class BackendContext
{
    /// <summary>Creates the handle.</summary>
    /// <param name="id">The protocol id (browserContextId / userContext).</param>
    public BackendContext(string id)
    {
        Id = id;
    }

    /// <summary>The protocol id.</summary>
    public string Id { get; }

    /// <summary>True once closed.</summary>
    public bool IsClosed { get; internal set; }
}

/// <summary>
/// A page (tab) as the engine sees it. It carries its main frame, so every element reference made
/// later can carry its frame too (plan 5.7, frame-aware internals).
/// </summary>
internal sealed class BackendPage
{
    /// <summary>Creates the handle.</summary>
    /// <param name="context">The context the page lives in.</param>
    /// <param name="id">The protocol id (Chromium target id / BiDi browsing context id).</param>
    /// <param name="mainFrameId">The main frame (equal to <paramref name="id"/> in both protocols).</param>
    /// <param name="sessionId">The Chromium flat-session id; null for BiDi.</param>
    /// <param name="lifecycle">The page's lifecycle, fed by the back end from the protocol's events.</param>
    public BackendPage(BackendContext context, string id, string mainFrameId, string sessionId, PageLifecycle lifecycle)
    {
        Context = context;
        Id = id;
        MainFrameId = mainFrameId;
        SessionId = sessionId;
        Lifecycle = lifecycle ?? new PageLifecycle(computesNetworkIdle: false);
    }

    /// <summary>The context.</summary>
    public BackendContext Context { get; }

    /// <summary>The protocol id.</summary>
    public string Id { get; }

    /// <summary>The main frame.</summary>
    public string MainFrameId { get; }

    /// <summary>The Chromium flat-session id; null for BiDi.</summary>
    public string SessionId { get; }

    /// <summary>The page's lifecycle (current document, stages, address, responses).</summary>
    public PageLifecycle Lifecycle { get; }

    /// <summary>The page that opened this one, as the browser reported it (popups), or null.</summary>
    public BackendPage Opener { get; internal set; }

    /// <summary>True once the page was closed (by PlayTest, by the application, or with its context).</summary>
    public bool IsClosed
    {
        get => isClosed;
        internal set
        {
            isClosed = value;
            if (value)
            {
                Lifecycle.Close();
            }
        }
    }

    private volatile bool isClosed;
}

/// <summary>The outcome of a navigation that reached its load state.</summary>
internal sealed class BackendNavigation
{
    /// <summary>Creates the record.</summary>
    /// <param name="url">The URL navigated to.</param>
    /// <param name="navigationId">The protocol's navigation id (Chromium loader id, BiDi navigation id); null for a same-document navigation.</param>
    public BackendNavigation(string url, string navigationId)
    {
        Url = url;
        NavigationId = navigationId;
    }

    /// <summary>The URL navigated to.</summary>
    public string Url { get; }

    /// <summary>The protocol's navigation id; null for a same-document navigation.</summary>
    public string NavigationId { get; }
}

/// <summary>How a navigation command started.</summary>
internal sealed class BackendNavigationStart
{
    /// <summary>A navigation to a new document; the engine waits for that document.</summary>
    /// <param name="navigationId">The document's protocol id (Chromium loader id, BiDi navigation id).</param>
    /// <returns>The record.</returns>
    public static BackendNavigationStart NewDocument(string navigationId) => new BackendNavigationStart { NavigationId = navigationId };

    /// <summary>
    /// A navigation the browser ended at its HTTP error response without showing a document (Firefox does this
    /// for an error status whose body it will not display): the navigation is complete and its response is the
    /// result; there are no stages to wait for.
    /// </summary>
    /// <param name="navigationId">The navigation's protocol id (its response is recorded under it).</param>
    /// <returns>The record.</returns>
    public static BackendNavigationStart Finished(string navigationId) => new BackendNavigationStart { NavigationId = navigationId, IsFinished = true };

    /// <summary>A navigation that stayed in the current document (a fragment change).</summary>
    public static readonly BackendNavigationStart SameDocument = new BackendNavigationStart { IsSameDocument = true };

    /// <summary>
    /// A command that does not report which document it starts (Chromium reload and history moves, BiDi
    /// history moves): the engine waits for the next document committed after <paramref name="before"/>, or for a
    /// same-document change that completes it (see <see cref="IsCompletedBySameDocumentChange"/>).
    /// </summary>
    /// <param name="before">The lifecycle before the command.</param>
    /// <param name="expectedUrl">The address the command goes to, when the protocol says (Chromium history entries), or null.</param>
    /// <returns>The record.</returns>
    public static BackendNavigationStart Unidentified(PageLifecycleSnapshot before, string expectedUrl)
        => new BackendNavigationStart
        {
            IsUnidentified = true,
            DocumentCountBefore = before.DocumentCount,
            SameDocumentCountBefore = before.SameDocumentCount,
            UrlBefore = before.Url,
            ExpectedUrl = expectedUrl,
        };

    /// <summary>The new document's protocol id, or null.</summary>
    public string NavigationId { get; private init; }

    /// <summary>True when the navigation already ended at its error response.</summary>
    public bool IsFinished { get; private init; }

    /// <summary>True when the navigation stayed in the current document.</summary>
    public bool IsSameDocument { get; private init; }

    /// <summary>True when the command did not say which document it starts.</summary>
    public bool IsUnidentified { get; private init; }

    /// <summary>For an unidentified start: the document count before the command.</summary>
    public long DocumentCountBefore { get; private init; }

    /// <summary>For an unidentified start: the same-document count before the command.</summary>
    public long SameDocumentCountBefore { get; private init; }

    /// <summary>For an unidentified start: the address before the command.</summary>
    public string UrlBefore { get; private init; }

    /// <summary>For an unidentified start: the address it goes to, or null when the protocol does not say.</summary>
    public string ExpectedUrl { get; private init; }

    /// <summary>
    /// True when a same-document change seen after an unidentified start IS that start: the address changed,
    /// and reached the expected address when one is known. (A page's own history update, such as a router
    /// replacing its address while the command runs, does not count.)
    /// </summary>
    /// <param name="url">The address after the change.</param>
    /// <returns>True when the change completes the start.</returns>
    public bool IsCompletedBySameDocumentChange(string url)
        => !string.Equals(url, UrlBefore, StringComparison.Ordinal)
           && (ExpectedUrl == null || string.Equals(url, ExpectedUrl, StringComparison.Ordinal));
}

/// <summary>The result of a developer's <c>EvaluateAsync</c>: a plain JSON value, or an exception thrown in the page.</summary>
internal sealed class BackendEvaluation
{
    /// <summary>The value as a protocol remote value (WebDriver BiDi's serialisation shape, which Chromium's deep serialisation shares).</summary>
    public JsonElement RemoteValue { get; init; }

    /// <summary>The page's own error text when the script threw or its promise was rejected; null on success.</summary>
    public string PageError { get; init; }
}
