using System;
using System.Collections.Generic;

namespace CodeBrix.WebPlatform.PlayTest.Protocols;

/// <summary>
/// What a back end reports about a page's network, console and script errors (phase 6). The calls come on the
/// protocol's dispatch task, in the order the browser reported the events of each request (on Firefox a request with
/// a body is reported once its body has been read, and its later events wait for that). The engine's implementation
/// never blocks. Pages that are not pages of the engine (PlayTest's own storage pages) are dropped by the engine.
/// </summary>
internal interface IBackendNetworkSink
{
    /// <summary>
    /// A page started a request. When <see cref="BackendRequest.Interception"/> is set the request is PAUSED for the
    /// page's routes: the engine must release it with exactly one of the back end's continue, fulfil or abort calls.
    /// A redirect is reported as a new request with <see cref="BackendRequest.IsRedirect"/> and the same id, after the
    /// response and the end of the request it follows.
    /// </summary>
    /// <param name="request">The request.</param>
    void OnRequest(BackendRequest request);

    /// <summary>The headers a request was finally sent with (Chromium's extra information: cookies and the rest).</summary>
    /// <param name="page">The page.</param>
    /// <param name="requestId">The request id.</param>
    /// <param name="headers">The headers.</param>
    void OnRequestHeaders(BackendPage page, string requestId, IReadOnlyList<KeyValuePair<string, string>> headers);

    /// <summary>The response headers as they arrived (Chromium's extra information).</summary>
    /// <param name="page">The page.</param>
    /// <param name="requestId">The request id.</param>
    /// <param name="headers">The headers.</param>
    void OnResponseHeaders(BackendPage page, string requestId, IReadOnlyList<KeyValuePair<string, string>> headers);

    /// <summary>A request's response started (its status and headers arrived).</summary>
    /// <param name="page">The page.</param>
    /// <param name="requestId">The request id.</param>
    /// <param name="response">The response.</param>
    /// <param name="hasExtraHeaders">True when <see cref="OnRequestHeaders"/> and <see cref="OnResponseHeaders"/> come for it.</param>
    void OnResponse(BackendPage page, string requestId, BackendResponse response, bool hasExtraHeaders);

    /// <summary>A request ended with its whole response body.</summary>
    /// <param name="page">The page.</param>
    /// <param name="requestId">The request id.</param>
    void OnRequestFinished(BackendPage page, string requestId);

    /// <summary>A request ended without a response, or its response broke off.</summary>
    /// <param name="page">The page.</param>
    /// <param name="requestId">The request id.</param>
    /// <param name="errorText">The browser's error text.</param>
    void OnRequestFailed(BackendPage page, string requestId, string errorText);

    /// <summary>A page opened a WebSocket.</summary>
    /// <param name="page">The page.</param>
    /// <param name="id">The connection's protocol id.</param>
    /// <param name="url">The ws: or wss: address.</param>
    void OnWebSocketCreated(BackendPage page, string id, string url);

    /// <summary>A WebSocket message frame was sent or received (Chromium only).</summary>
    /// <param name="page">The page.</param>
    /// <param name="id">The connection's id.</param>
    /// <param name="sent">True for a frame the page sent.</param>
    /// <param name="opcode">The frame's opcode (1 text, 2 binary).</param>
    /// <param name="payload">The payload: the text, or base64 for a binary frame.</param>
    void OnWebSocketFrame(BackendPage page, string id, bool sent, int opcode, string payload);

    /// <summary>A WebSocket reported an error (Chromium only).</summary>
    /// <param name="page">The page.</param>
    /// <param name="id">The connection's id.</param>
    /// <param name="message">The error text.</param>
    void OnWebSocketError(BackendPage page, string id, string message);

    /// <summary>A WebSocket closed (Chromium only).</summary>
    /// <param name="page">The page.</param>
    /// <param name="id">The connection's id.</param>
    void OnWebSocketClosed(BackendPage page, string id);

    /// <summary>The page's script wrote to the console.</summary>
    /// <param name="message">The message.</param>
    void OnConsoleMessage(BackendConsoleMessage message);

    /// <summary>An exception in the page's script was not caught.</summary>
    /// <param name="page">The page.</param>
    /// <param name="error">The error text: the stack when the browser gives one, else "Name: message".</param>
    void OnPageError(BackendPage page, string error);
}

/// <summary>A request as the back end reports it at its start.</summary>
internal sealed class BackendRequest
{
    /// <summary>The page.</summary>
    public BackendPage Page { get; init; }

    /// <summary>The request's protocol id (Chromium network request id, BiDi request id; kept across redirects).</summary>
    public string Id { get; init; }

    /// <summary>The URL.</summary>
    public string Url { get; init; }

    /// <summary>The HTTP method.</summary>
    public string Method { get; init; }

    /// <summary>The headers known at the start, names as the browser reports them.</summary>
    public IReadOnlyList<KeyValuePair<string, string>> Headers { get; init; } = Array.Empty<KeyValuePair<string, string>>();

    /// <summary>True when <see cref="Headers"/> are the headers the request is finally sent with (BiDi, a paused request).</summary>
    public bool HeadersAreFinal { get; init; }

    /// <summary>The request body, or null when it has none (or the browser did not give it).</summary>
    public byte[] PostData { get; init; }

    /// <summary>The familiar resource type ("document", "script", "fetch", "xhr", "image", ...).</summary>
    public string ResourceType { get; init; }

    /// <summary>The navigation (document) id when the request loads the page's document, else null.</summary>
    public string NavigationId { get; init; }

    /// <summary>True when this request follows a redirect of the request with the same id.</summary>
    public bool IsRedirect { get; init; }

    /// <summary>The paused request's handle when the request waits for the page's routes, else null.</summary>
    public BackendInterception Interception { get; init; }

    /// <summary>When the request started, in milliseconds since the Unix epoch.</summary>
    public double WallTime { get; init; }
}

/// <summary>A paused request, released by the back end's continue, fulfil or abort calls.</summary>
internal sealed class BackendInterception
{
    /// <summary>The page.</summary>
    public BackendPage Page { get; init; }

    /// <summary>The protocol's id of the pause (Chromium Fetch request id, BiDi request id).</summary>
    public string Id { get; init; }
}

/// <summary>What a continued request changes (null members: unchanged).</summary>
internal sealed class BackendRequestOverrides
{
    /// <summary>The new URL, or null.</summary>
    public string Url { get; init; }

    /// <summary>The new method, or null.</summary>
    public string Method { get; init; }

    /// <summary>The headers that replace the request's headers, or null.</summary>
    public IReadOnlyList<KeyValuePair<string, string>> Headers { get; init; }

    /// <summary>The new body, or null.</summary>
    public byte[] PostData { get; init; }
}

/// <summary>A console message as the back end reports it.</summary>
internal sealed class BackendConsoleMessage
{
    /// <summary>The page.</summary>
    public BackendPage Page { get; init; }

    /// <summary>The console method ("log", "warning", "error", ...).</summary>
    public string Type { get; init; }

    /// <summary>The text: the arguments' previews joined with spaces.</summary>
    public string Text { get; init; }

    /// <summary>The script URL, or "".</summary>
    public string Url { get; init; } = "";

    /// <summary>The line (from 0).</summary>
    public int LineNumber { get; init; }

    /// <summary>The column (from 0).</summary>
    public int ColumnNumber { get; init; }

    /// <summary>When it was written, in milliseconds since the Unix epoch.</summary>
    public double Timestamp { get; init; }
}

/// <summary>A context's network settings that every page of the context gets, also pages opened later.</summary>
internal sealed class BackendNetworkSettings
{
    /// <summary>The context's extra request headers (none: empty).</summary>
    public IReadOnlyList<KeyValuePair<string, string>> ExtraHeaders { get; init; } = Array.Empty<KeyValuePair<string, string>>();

    /// <summary>True when the context emulates being offline.</summary>
    public bool Offline { get; init; }

    /// <summary>True when pages the browser opens in the context (popups) are intercepted from their start (the context has routes).</summary>
    public bool InterceptNewPages { get; init; }
}
