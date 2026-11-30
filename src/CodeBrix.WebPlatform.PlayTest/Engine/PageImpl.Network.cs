using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Network;
using CodeBrix.WebPlatform.PlayTest.Protocols;

namespace CodeBrix.WebPlatform.PlayTest.Engine;

/// <summary>
/// The page's network, console and errors (phase 6): its requests and responses and their events and waiters, its
/// WebSockets, its console messages and uncaught errors (the recent ones kept), its routes (the interception
/// pipeline: page routes, then the context's, then the network) and its own extra headers. Events come from the back
/// end on the protocol's dispatch task: the page records, serves its waiters, then queues the public events (the
/// context's before the page's for requests and responses, the page's before the context's for console messages, as
/// the familiar API raises them).
/// </summary>
internal sealed partial class PageImpl
{
    // The limits and the "since the last navigation" rule follow page.ts of microsoft/playwright v1.65.1.

    /// <summary>How many recent requests <see cref="RequestsAsync"/> keeps.</summary>
    internal const int RecentRequestLimit = 100;

    /// <summary>How many recent console messages and page errors the page keeps.</summary>
    internal const int RecentMessageLimit = 200;

    private readonly object networkGate = new object();
    private readonly Dictionary<string, RequestImpl> requestsById = new Dictionary<string, RequestImpl>(StringComparer.Ordinal);
    private readonly Dictionary<string, RequestImpl> requestsByNavigation = new Dictionary<string, RequestImpl>(StringComparer.Ordinal);
    private readonly Dictionary<string, IReadOnlyList<KeyValuePair<string, string>>> earlyRequestHeaders = new Dictionary<string, IReadOnlyList<KeyValuePair<string, string>>>(StringComparer.Ordinal);
    private readonly Dictionary<string, IReadOnlyList<KeyValuePair<string, string>>> earlyResponseHeaders = new Dictionary<string, IReadOnlyList<KeyValuePair<string, string>>>(StringComparer.Ordinal);
    private readonly List<RequestImpl> recentRequests = new List<RequestImpl>();
    private readonly List<ConsoleMessageImpl> consoleMessages = new List<ConsoleMessageImpl>();
    private readonly List<string> pageErrors = new List<string>();
    private readonly Dictionary<string, WebSocketImpl> webSockets = new Dictionary<string, WebSocketImpl>(StringComparer.Ordinal);
    private readonly HashSet<RouteImpl> activeRoutes = new HashSet<RouteImpl>();
    private readonly EventWaiters<IRequest> requestWaiters = new EventWaiters<IRequest>("request");
    private readonly EventWaiters<IRequest> requestFinishedWaiters = new EventWaiters<IRequest>("requestfinished");
    private readonly EventWaiters<IResponse> responseWaiters = new EventWaiters<IResponse>("response");
    private readonly EventWaiters<IConsoleMessage> consoleWaiters = new EventWaiters<IConsoleMessage>("console");
    private readonly EventWaiters<IWebSocket> webSocketWaiters = new EventWaiters<IWebSocket>("websocket");
    private IReadOnlyList<KeyValuePair<string, string>> pageExtraHeaders = Array.Empty<KeyValuePair<string, string>>();
    private Task interceptionUpdate = Task.CompletedTask;
    private bool requestsPaused;
    private int consoleMark;
    private int errorMark;

    /// <inheritdoc/>
    public event EventHandler<IConsoleMessage> Console;

    /// <inheritdoc/>
    public event EventHandler<string> PageError;

    /// <inheritdoc/>
    public event EventHandler<IRequest> Request;

    /// <inheritdoc/>
    public event EventHandler<IRequest> RequestFailed;

    /// <inheritdoc/>
    public event EventHandler<IRequest> RequestFinished;

    /// <inheritdoc/>
    public event EventHandler<IResponse> Response;

    /// <inheritdoc/>
    public event EventHandler<IWebSocket> WebSocket;

    /// <summary>The page's routes, the newest first.</summary>
    internal RouteList Routes { get; } = new RouteList();

    /// <summary>The page's own extra headers (the context's are added to them by the back end).</summary>
    internal IReadOnlyList<KeyValuePair<string, string>> PageExtraHeaders => Volatile.Read(ref pageExtraHeaders);

    // ------------------------------------------------------------------ what the page kept

    /// <inheritdoc/>
    public Task<IReadOnlyList<IConsoleMessage>> ConsoleMessagesAsync(PageConsoleMessagesOptions options = default)
    {
        ThrowIfClosed();
        lock (networkGate)
        {
            // The familiar default: the messages since the page's last navigation to a new document.
            return Task.FromResult<IReadOnlyList<IConsoleMessage>>(consoleMessages.GetRange(consoleMark, consoleMessages.Count - consoleMark).ToArray());
        }
    }

    /// <inheritdoc/>
    public Task<IReadOnlyList<string>> PageErrorsAsync()
    {
        ThrowIfClosed();
        lock (networkGate)
        {
            return Task.FromResult<IReadOnlyList<string>>(pageErrors.GetRange(errorMark, pageErrors.Count - errorMark).ToArray());
        }
    }

    /// <inheritdoc/>
    public Task<IReadOnlyList<IRequest>> RequestsAsync()
    {
        ThrowIfClosed();
        lock (networkGate)
        {
            return Task.FromResult<IReadOnlyList<IRequest>>(recentRequests.ToArray());
        }
    }

    // ------------------------------------------------------------------ waits

    /// <inheritdoc/>
    public Task<IConsoleMessage> WaitForConsoleMessageAsync(PageWaitForConsoleMessageOptions options = default)
        => WaitAsync(consoleWaiters, "page.waitForConsoleMessage", options?.Predicate, options?.Timeout);

    /// <inheritdoc/>
    public Task<IConsoleMessage> RunAndWaitForConsoleMessageAsync(Func<Task> action, PageRunAndWaitForConsoleMessageOptions options = default)
        => RunAndWaitAsync(consoleWaiters, "page.waitForConsoleMessage", action, options?.Predicate, options?.Timeout);

    /// <inheritdoc/>
    public Task<IRequest> WaitForRequestAsync(string urlOrPredicate, PageWaitForRequestOptions options = default)
        => WaitAsync(requestWaiters, "page.waitForRequest", RequestUrl(UrlMatcher.Glob(urlOrPredicate, ContextImpl.BaseUrl)), options?.Timeout);

    /// <inheritdoc/>
    public Task<IRequest> WaitForRequestAsync(Regex urlOrPredicate, PageWaitForRequestOptions options = default)
        => WaitAsync(requestWaiters, "page.waitForRequest", RequestUrl(UrlMatcher.Pattern(urlOrPredicate)), options?.Timeout);

    /// <inheritdoc/>
    public Task<IRequest> WaitForRequestAsync(Func<IRequest, bool> urlOrPredicate, PageWaitForRequestOptions options = default)
        => WaitAsync(requestWaiters, "page.waitForRequest", NotNull(urlOrPredicate), options?.Timeout);

    /// <inheritdoc/>
    public Task<IRequest> RunAndWaitForRequestAsync(Func<Task> action, string urlOrPredicate, PageRunAndWaitForRequestOptions options = default)
        => RunAndWaitAsync(requestWaiters, "page.waitForRequest", action, RequestUrl(UrlMatcher.Glob(urlOrPredicate, ContextImpl.BaseUrl)), options?.Timeout);

    /// <inheritdoc/>
    public Task<IRequest> RunAndWaitForRequestAsync(Func<Task> action, Regex urlOrPredicate, PageRunAndWaitForRequestOptions options = default)
        => RunAndWaitAsync(requestWaiters, "page.waitForRequest", action, RequestUrl(UrlMatcher.Pattern(urlOrPredicate)), options?.Timeout);

    /// <inheritdoc/>
    public Task<IRequest> RunAndWaitForRequestAsync(Func<Task> action, Func<IRequest, bool> urlOrPredicate, PageRunAndWaitForRequestOptions options = default)
        => RunAndWaitAsync(requestWaiters, "page.waitForRequest", action, NotNull(urlOrPredicate), options?.Timeout);

    /// <inheritdoc/>
    public Task<IRequest> WaitForRequestFinishedAsync(PageWaitForRequestFinishedOptions options = default)
        => WaitAsync(requestFinishedWaiters, "page.waitForRequestFinished", options?.Predicate, options?.Timeout);

    /// <inheritdoc/>
    public Task<IRequest> RunAndWaitForRequestFinishedAsync(Func<Task> action, PageRunAndWaitForRequestFinishedOptions options = default)
        => RunAndWaitAsync(requestFinishedWaiters, "page.waitForRequestFinished", action, options?.Predicate, options?.Timeout);

    /// <inheritdoc/>
    public Task<IResponse> WaitForResponseAsync(string urlOrPredicate, PageWaitForResponseOptions options = default)
        => WaitAsync(responseWaiters, "page.waitForResponse", ResponseUrl(UrlMatcher.Glob(urlOrPredicate, ContextImpl.BaseUrl)), options?.Timeout);

    /// <inheritdoc/>
    public Task<IResponse> WaitForResponseAsync(Regex urlOrPredicate, PageWaitForResponseOptions options = default)
        => WaitAsync(responseWaiters, "page.waitForResponse", ResponseUrl(UrlMatcher.Pattern(urlOrPredicate)), options?.Timeout);

    /// <inheritdoc/>
    public Task<IResponse> WaitForResponseAsync(Func<IResponse, bool> urlOrPredicate, PageWaitForResponseOptions options = default)
        => WaitAsync(responseWaiters, "page.waitForResponse", NotNull(urlOrPredicate), options?.Timeout);

    /// <inheritdoc/>
    public Task<IResponse> RunAndWaitForResponseAsync(Func<Task> action, string urlOrPredicate, PageRunAndWaitForResponseOptions options = default)
        => RunAndWaitAsync(responseWaiters, "page.waitForResponse", action, ResponseUrl(UrlMatcher.Glob(urlOrPredicate, ContextImpl.BaseUrl)), options?.Timeout);

    /// <inheritdoc/>
    public Task<IResponse> RunAndWaitForResponseAsync(Func<Task> action, Regex urlOrPredicate, PageRunAndWaitForResponseOptions options = default)
        => RunAndWaitAsync(responseWaiters, "page.waitForResponse", action, ResponseUrl(UrlMatcher.Pattern(urlOrPredicate)), options?.Timeout);

    /// <inheritdoc/>
    public Task<IResponse> RunAndWaitForResponseAsync(Func<Task> action, Func<IResponse, bool> urlOrPredicate, PageRunAndWaitForResponseOptions options = default)
        => RunAndWaitAsync(responseWaiters, "page.waitForResponse", action, NotNull(urlOrPredicate), options?.Timeout);

    /// <inheritdoc/>
    public Task<IWebSocket> WaitForWebSocketAsync(PageWaitForWebSocketOptions options = default)
        => WaitAsync(webSocketWaiters, "page.waitForWebSocket", options?.Predicate, options?.Timeout);

    /// <inheritdoc/>
    public Task<IWebSocket> RunAndWaitForWebSocketAsync(Func<Task> action, PageRunAndWaitForWebSocketOptions options = default)
        => RunAndWaitAsync(webSocketWaiters, "page.waitForWebSocket", action, options?.Predicate, options?.Timeout);

    // ------------------------------------------------------------------ routes and headers

    /// <inheritdoc/>
    public Task<IAsyncDisposable> RouteAsync(string url, Action<IRoute> handler, PageRouteOptions options = default)
        => AddRouteAsync(UrlMatcher.Glob(url, ContextImpl.BaseUrl), url, handler, options?.Times);

    /// <inheritdoc/>
    public Task<IAsyncDisposable> RouteAsync(Regex url, Action<IRoute> handler, PageRouteOptions options = default)
        => AddRouteAsync(UrlMatcher.Pattern(url), url, handler, options?.Times);

    /// <inheritdoc/>
    public Task<IAsyncDisposable> RouteAsync(Func<string, bool> url, Action<IRoute> handler, PageRouteOptions options = default)
        => AddRouteAsync(UrlMatcher.Predicate(url), url, handler, options?.Times);

    /// <inheritdoc/>
    public Task<IAsyncDisposable> RouteAsync(string url, Func<IRoute, Task> handler, PageRouteOptions options = default)
        => AddRouteAsync(UrlMatcher.Glob(url, ContextImpl.BaseUrl), url, handler, options?.Times);

    /// <inheritdoc/>
    public Task<IAsyncDisposable> RouteAsync(Regex url, Func<IRoute, Task> handler, PageRouteOptions options = default)
        => AddRouteAsync(UrlMatcher.Pattern(url), url, handler, options?.Times);

    /// <inheritdoc/>
    public Task<IAsyncDisposable> RouteAsync(Func<string, bool> url, Func<IRoute, Task> handler, PageRouteOptions options = default)
        => AddRouteAsync(UrlMatcher.Predicate(url), url, handler, options?.Times);

    /// <inheritdoc/>
    public Task UnrouteAsync(string url, Action<IRoute> handler = default) => RemoveRoutesAsync(url, handler);

    /// <inheritdoc/>
    public Task UnrouteAsync(Regex url, Action<IRoute> handler = default) => RemoveRoutesAsync(url, handler);

    /// <inheritdoc/>
    public Task UnrouteAsync(Func<string, bool> url, Action<IRoute> handler = default) => RemoveRoutesAsync(url, handler);

    /// <inheritdoc/>
    public Task UnrouteAsync(string url, Func<IRoute, Task> handler) => RemoveRoutesAsync(url, handler);

    /// <inheritdoc/>
    public Task UnrouteAsync(Regex url, Func<IRoute, Task> handler) => RemoveRoutesAsync(url, handler);

    /// <inheritdoc/>
    public Task UnrouteAsync(Func<string, bool> url, Func<IRoute, Task> handler) => RemoveRoutesAsync(url, handler);

    /// <inheritdoc/>
    public async Task UnrouteAllAsync(PageUnrouteAllOptions options = default)
    {
        var removed = Routes.Clear();
        await RouteStops.StopAsync(removed, options?.Behavior).ConfigureAwait(false);
        await UpdateInterceptionAsync().ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public Task SetExtraHTTPHeadersAsync(IEnumerable<KeyValuePair<string, string>> headers)
    {
        var list = ExtraHeaders.Validate(headers);
        return RunAsync("page.setExtraHTTPHeaders", null, async action =>
        {
            Volatile.Write(ref pageExtraHeaders, list);
            await Backend.SetPageExtraHeadersAsync(BackendPage, list, CancellationToken.None).ConfigureAwait(false);
            return true;
        });
    }

    /// <summary>
    /// Pauses the page's requests while it or its context has routes, and stops pausing them when neither has any.
    /// Updates run one after another, each from the routes as they are then.
    /// </summary>
    /// <returns>The update.</returns>
    internal Task UpdateInterceptionAsync()
    {
        lock (networkGate)
        {
            var previous = interceptionUpdate;
            interceptionUpdate = UpdateInterceptionAfterAsync(previous);
            return interceptionUpdate;
        }
    }

    /// <summary>The page's request for a navigation (its document), and its response, as GotoAsync and the history moves return it.</summary>
    /// <param name="navigationId">The navigation's id.</param>
    /// <param name="recorded">The response the page's lifecycle recorded for it, or null.</param>
    /// <returns>The response, or null.</returns>
    internal IResponse NavigationResponse(string navigationId, BackendResponse recorded)
    {
        if (navigationId != null)
        {
            lock (networkGate)
            {
                if (requestsByNavigation.TryGetValue(navigationId, out var request) && request.ResponseImpl != null)
                {
                    return request.ResponseImpl;
                }
            }
        }
        if (recorded == null)
        {
            return null;
        }
        // The network events did not reach the page (they should): the recorded response, with a request made from it.
        var made = new RequestImpl(this, new BackendRequest
        {
            Page = BackendPage,
            Id = "navigation:" + navigationId,
            Url = recorded.Url,
            Method = "GET",
            HeadersAreFinal = true,
            ResourceType = "document",
            NavigationId = navigationId ?? "",
        }, null);
        var response = new ResponseImpl(made, recorded, false);
        made.SetResponse(response);
        made.Finish();
        return response;
    }

    // ------------------------------------------------------------------ from the back end (dispatch task)

    /// <summary>The page started a request (paused for the routes when it carries an interception).</summary>
    /// <param name="data">The request.</param>
    internal void OnNetworkRequest(BackendRequest data)
    {
        RequestImpl request;
        lock (networkGate)
        {
            requestsById.TryGetValue(data.Id, out var previous);
            request = new RequestImpl(this, data, data.IsRedirect ? previous : null);
            requestsById[data.Id] = request;
            if (data.NavigationId != null)
            {
                requestsByNavigation[data.NavigationId] = request;
                if (requestsByNavigation.Count > 64)
                {
                    requestsByNavigation.Clear();
                    requestsByNavigation[data.NavigationId] = request;
                }
            }
            recentRequests.Add(request);
            if (recentRequests.Count > RecentRequestLimit)
            {
                recentRequests.RemoveAt(0);
            }
            if (earlyRequestHeaders.Remove(data.Id, out var early))
            {
                request.SetRawHeaders(early);
            }
        }
        NoteStylesheetStarted(request);
        ContextImpl.Events.Record(EventKind.Network, "request", request.Method + " " + request.Url, Label);
        requestWaiters.Publish(request);
        ContextImpl.RaiseRequest(request);
        ContextImpl.BrowserImpl.Raise(() => Request?.Invoke(this, request), ContextImpl.Events);
        if (data.Interception != null)
        {
            var route = new RouteImpl(request, data.Interception);
            _ = Task.Run(() => RouteRequestAsync(route));
        }
    }

    /// <summary>The headers a request was finally sent with.</summary>
    /// <param name="requestId">The request id.</param>
    /// <param name="headers">The headers.</param>
    internal void OnRequestHeaders(string requestId, IReadOnlyList<KeyValuePair<string, string>> headers)
    {
        lock (networkGate)
        {
            if (requestsById.TryGetValue(requestId, out var request) && !request.HasRawHeaders)
            {
                request.SetRawHeaders(headers);
                return;
            }
            // Before its request was reported (the two come on separate channels), or for the next hop of a redirect.
            earlyRequestHeaders[requestId] = headers;
        }
    }

    /// <summary>The response headers as they arrived.</summary>
    /// <param name="requestId">The request id.</param>
    /// <param name="headers">The headers.</param>
    internal void OnResponseHeaders(string requestId, IReadOnlyList<KeyValuePair<string, string>> headers)
    {
        lock (networkGate)
        {
            if (requestsById.TryGetValue(requestId, out var request) && request.ResponseImpl != null && !request.ResponseImpl.HasRawHeaders)
            {
                request.ResponseImpl.SetRawHeaders(headers);
                return;
            }
            earlyResponseHeaders[requestId] = headers;
        }
    }

    /// <summary>A request's response started.</summary>
    /// <param name="requestId">The request id.</param>
    /// <param name="data">The response.</param>
    /// <param name="hasExtraHeaders">True when the headers as they arrived come separately.</param>
    internal void OnNetworkResponse(string requestId, BackendResponse data, bool hasExtraHeaders)
    {
        ResponseImpl response;
        lock (networkGate)
        {
            if (!requestsById.TryGetValue(requestId, out var request) || request.HasEnded)
            {
                return;
            }
            response = new ResponseImpl(request, data, hasExtraHeaders);
            if (earlyResponseHeaders.Remove(requestId, out var early))
            {
                response.SetRawHeaders(early);
            }
            if (!hasExtraHeaders)
            {
                request.UseProvisionalHeaders();
            }
            request.SetResponse(response);
        }
        ContextImpl.Events.Record(EventKind.Network, "response", response.Status + " " + response.Url, Label);
        responseWaiters.Publish(response);
        ContextImpl.RaiseResponse(response);
        ContextImpl.BrowserImpl.Raise(() => Response?.Invoke(this, response), ContextImpl.Events);
    }

    /// <summary>A request ended with its whole response.</summary>
    /// <param name="requestId">The request id.</param>
    internal void OnNetworkRequestFinished(string requestId)
    {
        NoteStylesheetEnded(requestId);
        RequestImpl request;
        lock (networkGate)
        {
            if (!requestsById.TryGetValue(requestId, out request) || request.HasEnded)
            {
                return;
            }
            var status = request.ResponseImpl?.Status ?? 0;
            if (status < 300 || status > 399)
            {
                // A redirect's request stays known until the request that follows it arrives (with the same id).
                requestsById.Remove(requestId);
            }
            earlyRequestHeaders.Remove(requestId);
            earlyResponseHeaders.Remove(requestId);
        }
        request.Finish();
        ContextImpl.Events.Record(EventKind.Network, "request finished", request.Url, Label);
        requestFinishedWaiters.Publish(request);
        ContextImpl.RaiseRequestFinished(request);
        ContextImpl.BrowserImpl.Raise(() => RequestFinished?.Invoke(this, request), ContextImpl.Events);
    }

    /// <summary>A request failed.</summary>
    /// <param name="requestId">The request id.</param>
    /// <param name="errorText">The browser's error text.</param>
    internal void OnNetworkRequestFailed(string requestId, string errorText)
    {
        NoteStylesheetEnded(requestId);
        RequestImpl request;
        lock (networkGate)
        {
            if (!requestsById.Remove(requestId, out request) || request.HasEnded)
            {
                return;
            }
            earlyRequestHeaders.Remove(requestId);
            earlyResponseHeaders.Remove(requestId);
        }
        request.Fail(errorText);
        ContextImpl.Events.Record(EventKind.Network, "request failed", request.Url + ": " + errorText, Label);
        ContextImpl.RaiseRequestFailed(request);
        ContextImpl.BrowserImpl.Raise(() => RequestFailed?.Invoke(this, request), ContextImpl.Events);
    }

    /// <summary>The page opened a WebSocket.</summary>
    /// <param name="id">The connection's id.</param>
    /// <param name="url">The address.</param>
    internal void OnWebSocketCreated(string id, string url)
    {
        var socket = new WebSocketImpl(this, url);
        lock (networkGate)
        {
            webSockets[id] = socket;
        }
        ContextImpl.Events.Record(EventKind.Network, "websocket opened", url, Label);
        webSocketWaiters.Publish(socket);
        ContextImpl.BrowserImpl.Raise(() => WebSocket?.Invoke(this, socket), ContextImpl.Events);
    }

    /// <summary>A WebSocket frame was sent or received.</summary>
    /// <param name="id">The connection's id.</param>
    /// <param name="sent">True for a frame the page sent.</param>
    /// <param name="opcode">The opcode.</param>
    /// <param name="payload">The payload.</param>
    internal void OnWebSocketFrame(string id, bool sent, int opcode, string payload) => SocketOf(id)?.OnFrame(sent, opcode, payload);

    /// <summary>A WebSocket reported an error.</summary>
    /// <param name="id">The connection's id.</param>
    /// <param name="message">The error text.</param>
    internal void OnWebSocketError(string id, string message) => SocketOf(id)?.OnError(message);

    /// <summary>A WebSocket closed.</summary>
    /// <param name="id">The connection's id.</param>
    internal void OnWebSocketClosed(string id)
    {
        WebSocketImpl socket;
        lock (networkGate)
        {
            webSockets.Remove(id, out socket);
        }
        if (socket != null)
        {
            ContextImpl.Events.Record(EventKind.Network, "websocket closed", socket.Url, Label);
            socket.OnClosed();
        }
    }

    /// <summary>The page's script wrote to the console.</summary>
    /// <param name="data">The message.</param>
    internal void OnConsoleMessage(BackendConsoleMessage data)
    {
        var message = new ConsoleMessageImpl(this, data);
        lock (networkGate)
        {
            consoleMessages.Add(message);
            if (consoleMessages.Count > RecentMessageLimit)
            {
                consoleMessages.RemoveAt(0);
                consoleMark = Math.Max(0, consoleMark - 1);
            }
        }
        ContextImpl.Events.Record(EventKind.Console, message.Type, message.Text, Label);
        consoleWaiters.Publish(message);
        ContextImpl.PublishConsole(message);
        ContextImpl.BrowserImpl.Raise(() => Console?.Invoke(this, message), ContextImpl.Events);
        ContextImpl.RaiseConsole(message);
    }

    /// <summary>An exception in the page's script was not caught.</summary>
    /// <param name="error">The error text.</param>
    internal void OnPageError(string error)
    {
        lock (networkGate)
        {
            pageErrors.Add(error);
            if (pageErrors.Count > RecentMessageLimit)
            {
                pageErrors.RemoveAt(0);
                errorMark = Math.Max(0, errorMark - 1);
            }
        }
        ContextImpl.Events.Record(EventKind.Console, "pageerror", error, Label);
        ContextImpl.BrowserImpl.Raise(() => PageError?.Invoke(this, error), ContextImpl.Events);
    }

    /// <summary>The main frame committed a new document: the kept console messages and errors start again from here.</summary>
    private void MarkNewDocument()
    {
        lock (networkGate)
        {
            consoleMark = consoleMessages.Count;
            errorMark = pageErrors.Count;
        }
        ResetStylesheets();
    }

    /// <summary>The page closed: requests in progress, routes, WebSockets and waiters end.</summary>
    private void ReleaseNetwork()
    {
        var error = Closed.Error(CloseReason());
        RequestImpl[] requests;
        RouteImpl[] routes;
        WebSocketImpl[] sockets;
        lock (networkGate)
        {
            requests = new List<RequestImpl>(requestsById.Values).ToArray();
            requestsById.Clear();
            routes = new List<RouteImpl>(activeRoutes).ToArray();
            sockets = new List<WebSocketImpl>(webSockets.Values).ToArray();
            webSockets.Clear();
        }
        foreach (var request in requests)
        {
            if (!request.HasEnded)
            {
                request.Abandon(error);
            }
        }
        foreach (var route in routes)
        {
            route.Abandon();
        }
        foreach (var socket in sockets)
        {
            socket.OnClosed();
        }
        requestWaiters.FailAll(error);
        requestFinishedWaiters.FailAll(error);
        responseWaiters.FailAll(error);
        consoleWaiters.FailAll(error);
        webSocketWaiters.FailAll(error);
    }

    private WebSocketImpl SocketOf(string id)
    {
        lock (networkGate)
        {
            return webSockets.TryGetValue(id, out var socket) ? socket : null;
        }
    }

    private async Task<IAsyncDisposable> AddRouteAsync(UrlMatcher matcher, object key, Delegate handler, int? times)
    {
        ArgumentNullException.ThrowIfNull(handler);
        ThrowIfClosed();
        Routes.Add(new RouteEntry(matcher, key, handler, times));
        ContextImpl.Events.Record(EventKind.Network, "page.route", matcher.Description, Label);
        await UpdateInterceptionAsync().ConfigureAwait(false);
        return new RouteRemoval(() => RemoveRoutesAsync(key, handler));
    }

    private async Task RemoveRoutesAsync(object key, Delegate handler)
    {
        ArgumentNullException.ThrowIfNull(key);
        Routes.Remove(key, handler);
        await UpdateInterceptionAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// The interception pipeline for one paused request: the page's routes (newest first), then the context's; a
    /// route that falls back passes the request on; when none releases it, it goes on to the network with the changes
    /// the routes passed. The request is always released, also when a handler throws (the failure is recorded).
    /// </summary>
    private async Task RouteRequestAsync(RouteImpl route)
    {
        lock (networkGate)
        {
            activeRoutes.Add(route);
        }
        try
        {
            if (await RunRoutesAsync(route, Routes, this).ConfigureAwait(false)
                || await RunRoutesAsync(route, ContextImpl.Routes, null).ConfigureAwait(false))
            {
                return;
            }
            if (!IsClosed)
            {
                await route.ContinueAfterChainAsync().ConfigureAwait(false);
            }
        }
        catch (Exception ex)
        {
            ContextImpl.Events.Record(EventKind.Network, "route handler failed", ex.GetType().Name + ": " + ex.Message, Label);
            if (!route.IsReleased && !IsClosed)
            {
                try
                {
                    await route.ContinueAfterChainAsync().ConfigureAwait(false);
                }
                catch (PlayTestException)
                {
                    // The request went away meanwhile.
                }
            }
        }
        finally
        {
            bool last;
            lock (networkGate)
            {
                activeRoutes.Remove(route);
                last = activeRoutes.Count == 0;
            }
            if (last && requestsPaused && Routes.Count == 0 && ContextImpl.Routes.Count == 0)
            {
                // The pausing was kept on for this request's handlers (see UpdateInterceptionAfterAsync): now it can go.
                _ = UpdateInterceptionAsync().ContinueWith(t => _ = t.Exception, CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);
            }
        }
    }

    /// <summary>Runs one route list for a request: true when a route released it (or the page went away).</summary>
    private async Task<bool> RunRoutesAsync(RouteImpl route, RouteList list, PageImpl owner)
    {
        foreach (var entry in list.Snapshot())
        {
            if (IsClosed)
            {
                // The page went away: the request goes with it.
                return true;
            }
            if (!entry.Matcher.Matches(route.RequestImpl.Url) || !list.Contains(entry))
            {
                continue;
            }
            // Its last run (Times): it is gone from now on; the pausing follows the remaining routes once it has run.
            bool expired = entry.WillExpire && list.Remove(entry);
            bool released = await entry.HandleAsync(route).ConfigureAwait(false);
            if (expired)
            {
                var update = owner != null ? owner.UpdateInterceptionAsync() : ContextImpl.UpdateInterceptionAsync();
                _ = update.ContinueWith(t => _ = t.Exception, CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);
            }
            if (released)
            {
                return true;
            }
        }
        return false;
    }

    private async Task UpdateInterceptionAfterAsync(Task previous)
    {
        try
        {
            await previous.ConfigureAwait(false);
        }
        catch (PlayTestException)
        {
            // The previous update's failure was reported to its caller.
        }
        bool wanted = Routes.Count > 0 || ContextImpl.Routes.Count > 0;
        if (IsClosed || wanted == requestsPaused)
        {
            return;
        }
        lock (networkGate)
        {
            if (!wanted && activeRoutes.Count > 0)
            {
                // Requests are still in route handlers: switching the pausing off now would take their pause away
                // before they are answered. The last one to finish switches it off.
                return;
            }
        }
        try
        {
            await Backend.SetRequestInterceptionAsync(BackendPage, wanted, CancellationToken.None).ConfigureAwait(false);
            requestsPaused = wanted;
        }
        catch (PlayTestException) when (IsClosed)
        {
            // The page went away meanwhile.
        }
    }

    private static Func<IRequest, bool> RequestUrl(UrlMatcher matcher) => request => matcher.Matches(request.Url);

    private static Func<IResponse, bool> ResponseUrl(UrlMatcher matcher) => response => matcher.Matches(response.Url);

    private static Func<T, bool> NotNull<T>(Func<T, bool> predicate)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        return predicate;
    }
}
