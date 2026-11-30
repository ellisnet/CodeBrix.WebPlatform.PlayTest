using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace CodeBrix.WebPlatform.PlayTest.Protocols;

/// <summary>The loading stages of one document, in the order a document reaches them.</summary>
internal enum DocumentState
{
    /// <summary>The response arrived and the new document began to load.</summary>
    Committed = 0,

    /// <summary>The <c>DOMContentLoaded</c> event fired.</summary>
    DomContentLoaded = 1,

    /// <summary>The <c>load</c> event fired.</summary>
    Load = 2,

    /// <summary>No network request for at least 500 ms after the load event.</summary>
    NetworkIdle = 3,
}

/// <summary>What changed in a <see cref="PageLifecycle"/>, for the engine's events and event stream.</summary>
internal enum PageLifecycleChange
{
    /// <summary>A new document was committed (<see cref="PageLifecycleSnapshot.Url"/> is its address).</summary>
    DocumentCommitted,

    /// <summary>The address changed inside the same document (fragment, history API).</summary>
    SameDocumentNavigation,

    /// <summary>The current document fired <c>DOMContentLoaded</c>.</summary>
    DomContentLoaded,

    /// <summary>The current document fired <c>load</c>.</summary>
    Load,

    /// <summary>A navigation failed.</summary>
    NavigationFailed,

    /// <summary>The page was closed.</summary>
    Closed,
}

/// <summary>The HTTP response of a document, as the protocol's network events reported it.</summary>
internal sealed class BackendResponse
{
    /// <summary>Creates the record.</summary>
    /// <param name="url">The response URL (after redirects).</param>
    /// <param name="status">The HTTP status.</param>
    /// <param name="statusText">The HTTP status text (may be empty).</param>
    /// <param name="headers">The response headers as reported (names as sent).</param>
    public BackendResponse(string url, int status, string statusText, IReadOnlyList<KeyValuePair<string, string>> headers)
    {
        Url = url;
        Status = status;
        StatusText = statusText ?? "";
        Headers = headers ?? Array.Empty<KeyValuePair<string, string>>();
    }

    /// <summary>The response URL.</summary>
    public string Url { get; }

    /// <summary>The HTTP status.</summary>
    public int Status { get; }

    /// <summary>The HTTP status text.</summary>
    public string StatusText { get; }

    /// <summary>The response headers.</summary>
    public IReadOnlyList<KeyValuePair<string, string>> Headers { get; }
}

/// <summary>A consistent copy of a page's lifecycle state.</summary>
internal sealed class PageLifecycleSnapshot
{
    /// <summary>The current address of the main frame.</summary>
    public string Url { get; init; }

    /// <summary>The protocol id of the current document (Chromium loader id, BiDi navigation id); null for the first blank document.</summary>
    public string DocumentId { get; init; }

    /// <summary>How many documents were committed since the page was opened.</summary>
    public long DocumentCount { get; init; }

    /// <summary>How many same-document navigations happened since the page was opened.</summary>
    public long SameDocumentCount { get; init; }

    /// <summary>The stages the current document reached.</summary>
    public IReadOnlyList<DocumentState> Reached { get; init; }

    /// <summary>True when the page was closed.</summary>
    public bool IsClosed { get; init; }

    /// <summary>True when the current document reached a stage.</summary>
    /// <param name="state">The stage.</param>
    /// <returns>True when reached.</returns>
    public bool HasReached(DocumentState state)
    {
        foreach (var reached in Reached)
        {
            if (reached == state)
            {
                return true;
            }
        }
        return false;
    }
}

/// <summary>
/// The lifecycle of one page's main frame as the back end saw it in the protocol's events: the current
/// document, the stages it reached, its address, the HTTP response of each navigation, failed
/// navigations, and (where the protocol has no idle signal) the requests in flight. The back end
/// updates it on the dispatch task; the engine reads snapshots and waits for changes. All the waiting
/// logic is in the engine, so it is written once for every protocol.
/// </summary>
internal sealed class PageLifecycle
{
    /// <summary>How long the network must be quiet for <see cref="DocumentState.NetworkIdle"/>.</summary>
    public static readonly TimeSpan NetworkIdleQuietTime = TimeSpan.FromMilliseconds(500);

    private const int RememberedNavigations = 64;

    private readonly object gate = new object();
    private readonly bool[] reached = new bool[4];
    private readonly Dictionary<string, BackendResponse> responses = new Dictionary<string, BackendResponse>(StringComparer.Ordinal);
    private readonly Dictionary<string, string> failures = new Dictionary<string, string>(StringComparer.Ordinal);
    private readonly Queue<string> remembered = new Queue<string>();
    private readonly HashSet<string> requestsInFlight = new HashSet<string>(StringComparer.Ordinal);
    private TaskCompletionSource<bool> changed = NewSignal();
    private string url = "about:blank";
    private string documentId;
    private long documentCount;
    private long sameDocumentCount;
    private bool closed;
    private long responseCount;
    private string latestResponseNavigation;
    private DateTimeOffset lastNetworkActivity = DateTimeOffset.MinValue;
    private bool painted = true;
    private DateTimeOffset committedAt = DateTimeOffset.MinValue;

    /// <summary>
    /// How long after its commit a document that has not reported its first paint is waited for (see
    /// <see cref="WaitForFirstPaintAsync"/>); a document that paints nothing at all is not waited for after that.
    /// </summary>
    public static readonly TimeSpan FirstPaintLimit = TimeSpan.FromSeconds(1);

    /// <summary>Creates the lifecycle of a new page, on its first blank document (every stage reached).</summary>
    /// <param name="computesNetworkIdle">True when the protocol has no idle signal and the stage is computed from the requests in flight.</param>
    /// <param name="reportsFirstPaint">True when the back end reports each document's first paint (<see cref="Paint"/>).</param>
    public PageLifecycle(bool computesNetworkIdle, bool reportsFirstPaint = false)
    {
        ComputesNetworkIdle = computesNetworkIdle;
        ReportsFirstPaint = reportsFirstPaint;
        for (int i = 0; i < reached.Length; i++)
        {
            reached[i] = true;
        }
    }

    /// <summary>True when <see cref="DocumentState.NetworkIdle"/> is computed here rather than reported by the browser.</summary>
    public bool ComputesNetworkIdle { get; }

    /// <summary>
    /// True when the back end reports each document's first paint. Chromium does (the lifecycle event "firstPaint"); a
    /// back end that does not is never waited for.
    /// </summary>
    public bool ReportsFirstPaint { get; }

    /// <summary>True when the current document has painted for the first time (or is not waited for: see <see cref="ReportsFirstPaint"/>).</summary>
    public bool HasPainted
    {
        get
        {
            lock (gate)
            {
                return painted;
            }
        }
    }

    /// <summary>
    /// Raised (on the protocol's dispatch task, outside any lock) for every change. Handlers must not
    /// block.
    /// </summary>
    public event Action<PageLifecycleChange, string> Changed;

    /// <summary>The current address (cheap; no copy).</summary>
    public string Url
    {
        get
        {
            lock (gate)
            {
                return url;
            }
        }
    }

    /// <summary>True once closed.</summary>
    public bool IsClosed
    {
        get
        {
            lock (gate)
            {
                return closed;
            }
        }
    }

    /// <summary>A consistent copy of the state; the computed idle stage is evaluated now.</summary>
    /// <returns>The copy.</returns>
    public PageLifecycleSnapshot Snapshot()
    {
        lock (gate)
        {
            var list = new List<DocumentState>(4);
            for (int i = 0; i < reached.Length; i++)
            {
                if (reached[i])
                {
                    list.Add((DocumentState)i);
                }
            }
            if (ComputesNetworkIdle && !reached[(int)DocumentState.NetworkIdle] && reached[(int)DocumentState.Load]
                && requestsInFlight.Count == 0 && DateTimeOffset.UtcNow - lastNetworkActivity >= NetworkIdleQuietTime)
            {
                reached[(int)DocumentState.NetworkIdle] = true;
                list.Add(DocumentState.NetworkIdle);
            }
            return new PageLifecycleSnapshot
            {
                Url = url,
                DocumentId = documentId,
                DocumentCount = documentCount,
                SameDocumentCount = sameDocumentCount,
                Reached = list,
                IsClosed = closed,
            };
        }
    }

    /// <summary>A task that completes at the next change (or at once when the page is closed).</summary>
    /// <returns>The task.</returns>
    public Task WhenChanged()
    {
        lock (gate)
        {
            return closed ? Task.CompletedTask : changed.Task;
        }
    }

    /// <summary>The response recorded for a navigation, or null.</summary>
    /// <param name="navigationId">The navigation (document) id.</param>
    /// <returns>The response, or null.</returns>
    public BackendResponse ResponseFor(string navigationId)
    {
        if (navigationId == null)
        {
            return null;
        }
        lock (gate)
        {
            return responses.TryGetValue(navigationId, out var response) ? response : null;
        }
    }

    /// <summary>How many navigation responses were recorded so far (to recognise a later one).</summary>
    public long ResponseCount
    {
        get
        {
            lock (gate)
            {
                return responseCount;
            }
        }
    }

    /// <summary>The navigation of the response recorded last, or null.</summary>
    public string LatestResponseNavigation
    {
        get
        {
            lock (gate)
            {
                return latestResponseNavigation;
            }
        }
    }

    /// <summary>The failure recorded for a navigation, or null.</summary>
    /// <param name="navigationId">The navigation id.</param>
    /// <returns>The protocol's error text, or null.</returns>
    public string FailureFor(string navigationId)
    {
        if (navigationId == null)
        {
            return null;
        }
        lock (gate)
        {
            return failures.TryGetValue(navigationId, out var failure) ? failure : null;
        }
    }

    // ------------------------------------------------------------------ updates (back ends)

    /// <summary>A new document was committed.</summary>
    /// <param name="id">The document's protocol id.</param>
    /// <param name="newUrl">Its address, or null when the event did not carry one.</param>
    public void Commit(string id, string newUrl)
    {
        lock (gate)
        {
            if (closed)
            {
                return;
            }
            if (id != null && string.Equals(id, documentId, StringComparison.Ordinal))
            {
                if (newUrl != null)
                {
                    url = newUrl;
                    painted |= IsAboutDocument(newUrl);
                }
                return;
            }
            CommitLocked(id, newUrl);
        }
        Notify(PageLifecycleChange.DocumentCommitted, newUrl);
    }

    /// <summary>A document reached a stage. A stage of a document that is not the current one commits it first.</summary>
    /// <param name="id">The document's protocol id.</param>
    /// <param name="state">The stage.</param>
    public void Reach(string id, DocumentState state)
    {
        bool committed = false;
        bool newDomContentLoaded;
        bool newLoad;
        bool anyNew = false;
        lock (gate)
        {
            if (closed)
            {
                return;
            }
            if (id != null && !string.Equals(id, documentId, StringComparison.Ordinal))
            {
                CommitLocked(id, null);
                committed = true;
            }
            newDomContentLoaded = state >= DocumentState.DomContentLoaded && !reached[(int)DocumentState.DomContentLoaded];
            newLoad = state >= DocumentState.Load && !reached[(int)DocumentState.Load];
            // Reaching a stage implies the earlier ones (a browser may skip reporting one).
            for (int i = 0; i <= (int)state; i++)
            {
                anyNew |= !reached[i];
                reached[i] = true;
            }
        }
        if (committed)
        {
            Notify(PageLifecycleChange.DocumentCommitted, null);
        }
        if (newDomContentLoaded)
        {
            Notify(PageLifecycleChange.DomContentLoaded, null);
        }
        if (newLoad)
        {
            Notify(PageLifecycleChange.Load, null);
        }
        if (anyNew && !newDomContentLoaded && !newLoad)
        {
            Notify(null, null);
        }
    }

    /// <summary>
    /// The current document painted for the first time. Until then Chromium may not have laid it out at all: while a
    /// stylesheet the page's script added to the head before the first paint is loading (a WebAssembly frontend adds
    /// its stylesheet as it first renders), the elements have no boxes and input does not reach them.
    /// </summary>
    /// <param name="id">The document's protocol id; a paint of another document is ignored.</param>
    public void Paint(string id)
    {
        lock (gate)
        {
            if (closed || painted || (id != null && !string.Equals(id, documentId, StringComparison.Ordinal)))
            {
                return;
            }
            painted = true;
        }
        Notify(null, null);
    }

    /// <summary>
    /// Waits until the current document has painted for the first time, so that what the engine reads of its elements
    /// (boxes, hit tests) is the laid-out page a user sees. Returns at once for a back end that does not report paints,
    /// for an about: document, and when <paramref name="limit"/> has passed since the document was committed (a document
    /// that paints nothing is never waited for longer).
    /// </summary>
    /// <param name="limit">The longest time after the commit to wait.</param>
    /// <param name="cancellationToken">Cancels the wait.</param>
    /// <returns>The wait.</returns>
    public async Task WaitForFirstPaintAsync(TimeSpan limit, CancellationToken cancellationToken)
    {
        while (true)
        {
            Task change;
            TimeSpan remaining;
            lock (gate)
            {
                if (painted || closed)
                {
                    return;
                }
                remaining = committedAt + limit - DateTimeOffset.UtcNow;
                if (remaining <= TimeSpan.Zero)
                {
                    return;
                }
                change = changed.Task;
            }
            await Task.WhenAny(change, Task.Delay(remaining, cancellationToken)).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
        }
    }

    /// <summary>The address changed. A same-document change counts as a same-document navigation.</summary>
    /// <param name="newUrl">The address.</param>
    /// <param name="sameDocument">True for a fragment or history-API change.</param>
    public void SetUrl(string newUrl, bool sameDocument)
    {
        lock (gate)
        {
            if (closed || newUrl == null)
            {
                return;
            }
            url = newUrl;
            if (sameDocument)
            {
                sameDocumentCount++;
            }
        }
        Notify(sameDocument ? PageLifecycleChange.SameDocumentNavigation : PageLifecycleChange.DocumentCommitted, newUrl);
    }

    /// <summary>Records the HTTP response of a navigation.</summary>
    /// <param name="navigationId">The navigation id.</param>
    /// <param name="response">The response.</param>
    public void RecordResponse(string navigationId, BackendResponse response)
    {
        if (navigationId == null || response == null)
        {
            return;
        }
        lock (gate)
        {
            if (!responses.ContainsKey(navigationId) && !failures.ContainsKey(navigationId))
            {
                Remember(navigationId);
            }
            responses[navigationId] = response;
            responseCount++;
            latestResponseNavigation = navigationId;
        }
        Notify(null, null);
    }

    /// <summary>
    /// The latest successful (2xx) navigation response this page recorded for an address, or null: the stored response
    /// a browser's revalidation of that document (a 304 answer) stands for.
    /// </summary>
    /// <param name="address">The response URL.</param>
    /// <returns>The response, or null.</returns>
    public BackendResponse StoredResponseFor(string address)
    {
        if (address == null)
        {
            return null;
        }
        lock (gate)
        {
            BackendResponse found = null;
            foreach (var navigation in remembered)
            {
                if (responses.TryGetValue(navigation, out var response) && response.Status >= 200 && response.Status < 300
                    && string.Equals(response.Url, address, StringComparison.Ordinal))
                {
                    found = response;
                }
            }
            return found;
        }
    }

    /// <summary>Records a failed navigation.</summary>
    /// <param name="navigationId">The navigation id.</param>
    /// <param name="error">The protocol's error text.</param>
    public void RecordFailure(string navigationId, string error)
    {
        if (navigationId == null)
        {
            return;
        }
        lock (gate)
        {
            if (!responses.ContainsKey(navigationId) && !failures.ContainsKey(navigationId))
            {
                Remember(navigationId);
            }
            failures[navigationId] = error ?? "the navigation failed";
        }
        Notify(PageLifecycleChange.NavigationFailed, error);
    }

    /// <summary>A request of this page started (for the computed idle stage).</summary>
    /// <param name="requestId">The protocol's request id.</param>
    public void RequestStarted(string requestId)
    {
        lock (gate)
        {
            requestsInFlight.Add(requestId);
            lastNetworkActivity = DateTimeOffset.UtcNow;
        }
    }

    /// <summary>A request of this page ended (for the computed idle stage).</summary>
    /// <param name="requestId">The protocol's request id.</param>
    public void RequestEnded(string requestId)
    {
        lock (gate)
        {
            requestsInFlight.Remove(requestId);
            lastNetworkActivity = DateTimeOffset.UtcNow;
        }
        Notify(null, null);
    }

    /// <summary>The page was closed.</summary>
    public void Close()
    {
        lock (gate)
        {
            if (closed)
            {
                return;
            }
            closed = true;
        }
        Notify(PageLifecycleChange.Closed, null);
    }

    private void CommitLocked(string id, string newUrl)
    {
        documentId = id;
        documentCount++;
        for (int i = 0; i < reached.Length; i++)
        {
            reached[i] = false;
        }
        reached[(int)DocumentState.Committed] = true;
        if (newUrl != null)
        {
            url = newUrl;
        }
        committedAt = DateTimeOffset.UtcNow;
        // An about: document (about:blank) has nothing to wait for; a commit without its address yet waits until the
        // address says so (Commit).
        painted = !ReportsFirstPaint || (newUrl != null && IsAboutDocument(newUrl));
        requestsInFlight.Clear();
        lastNetworkActivity = DateTimeOffset.UtcNow;
    }

    private static bool IsAboutDocument(string address) => address.StartsWith("about:", StringComparison.OrdinalIgnoreCase);

    private void Remember(string navigationId)
    {
        remembered.Enqueue(navigationId);
        while (remembered.Count > RememberedNavigations)
        {
            var old = remembered.Dequeue();
            responses.Remove(old);
            failures.Remove(old);
        }
    }

    private void Notify(PageLifecycleChange? change, string detail)
    {
        TaskCompletionSource<bool> signal;
        lock (gate)
        {
            signal = changed;
            changed = NewSignal();
        }
        signal.TrySetResult(true);
        if (change != null)
        {
            Changed?.Invoke(change.Value, detail);
        }
    }

    private static TaskCompletionSource<bool> NewSignal() => new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
}
