using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;

namespace CodeBrix.WebPlatform.PlayTest.Protocols.BiDi;

/// <summary>
/// The page's network, console and script errors on Firefox over WebDriver BiDi (phase 6): the network module's
/// beforeRequestSent / responseStarted / responseCompleted / fetchError events (subscribed for the session); bodies
/// through a data collector per user context (network.addDataCollector, getData), a request body read before its
/// request is reported; the engine's routes through one network.addIntercept per page (contexts) with continueRequest,
/// provideResponse and failRequest; network.setExtraHeaders per user context and per page; offline through
/// emulation.setNetworkConditions; log.entryAdded for console messages and uncaught errors. A WebSocket shows only as
/// its handshake request: it is reported as a WebSocket, never as a request; its frames and its closing are not
/// reported by Firefox (Capability.WebSocketFrames, Capability.WebSocketClose).
/// </summary>
// The resource-type, preflight and error-text rules follow bidiNetworkManager.ts and bidiPage.ts of microsoft/playwright
// v1.65.1 (see THIRD-PARTY-NOTICES.txt).
internal sealed partial class BiDiBackend
{
    /// <summary>The largest body the data collector keeps per request, in bytes.</summary>
    private const int MaxCollectedBodyBytes = 50 * 1024 * 1024;

    private readonly ConcurrentDictionary<string, string> pageIntercepts = new ConcurrentDictionary<string, string>(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, IReadOnlyList<KeyValuePair<string, string>>> pageHeaders = new ConcurrentDictionary<string, IReadOnlyList<KeyValuePair<string, string>>>(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, BackendNetworkSettings> contextNetwork = new ConcurrentDictionary<string, BackendNetworkSettings>(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, Task> requestChains = new ConcurrentDictionary<string, Task>(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, byte> webSocketRequests = new ConcurrentDictionary<string, byte>(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, byte> undisplayedErrorResponses = new ConcurrentDictionary<string, byte>(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, byte> respondedNavigations = new ConcurrentDictionary<string, byte>(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, byte> ownedIntercepts = new ConcurrentDictionary<string, byte>(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, byte> seenNavigations = new ConcurrentDictionary<string, byte>(StringComparer.Ordinal);

    /// <inheritdoc/>
    public async Task ApplyContextNetworkAsync(BackendContext context, BackendNetworkSettings settings, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(settings);
        contextNetwork.TryGetValue(context.Id, out var before);
        contextNetwork[context.Id] = settings;
        var connected = Connected();
        if (before != null || settings.ExtraHeaders.Count > 0)
        {
            await connected.SendAsync("network.setExtraHeaders", new JsonObject
            {
                ["headers"] = Headers(settings.ExtraHeaders),
                ["userContexts"] = new JsonArray { context.Id },
            }, null, cancellationToken).ConfigureAwait(false);
        }
        if ((before?.Offline ?? false) != settings.Offline)
        {
            await connected.SendAsync("emulation.setNetworkConditions", new JsonObject
            {
                ["networkConditions"] = settings.Offline ? new JsonObject { ["type"] = "offline" } : null,
                ["userContexts"] = new JsonArray { context.Id },
            }, null, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <inheritdoc/>
    public Task SetPageExtraHeadersAsync(BackendPage page, IReadOnlyList<KeyValuePair<string, string>> headers, CancellationToken cancellationToken)
    {
        EnsureOpen(page);
        pageHeaders[page.Id] = headers ?? Array.Empty<KeyValuePair<string, string>>();
        // A page's headers are added to its user context's; a page header wins over a user-context one (proved).
        return SendPageHeadersAsync(page, pageHeaders[page.Id], cancellationToken);
    }

    /// <inheritdoc/>
    public async Task SetRequestInterceptionAsync(BackendPage page, bool enabled, CancellationToken cancellationToken)
    {
        EnsureOpen(page);
        var connected = Connected();
        if (enabled)
        {
            if (pageIntercepts.ContainsKey(page.Id))
            {
                return;
            }
            pageIntercepts[page.Id] = "";
            await Task.WhenAll(InterceptionCommands(page, true, cancellationToken)).ConfigureAwait(false);
            return;
        }
        if (!pageIntercepts.TryRemove(page.Id, out var intercept))
        {
            return;
        }
        var commands = new List<Task> { CacheCommand(page.Id, false, cancellationToken) };
        if (!string.IsNullOrEmpty(intercept))
        {
            commands.Add(connected.SendAsync("network.removeIntercept", new JsonObject { ["intercept"] = intercept }, null, cancellationToken));
        }
        await Task.WhenAll(commands).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public Task ContinueInterceptedAsync(BackendInterception interception, BackendRequestOverrides overrides, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(interception);
        var parameters = new JsonObject { ["request"] = interception.Id };
        if (overrides?.Url != null)
        {
            parameters["url"] = overrides.Url;
        }
        if (overrides?.Method != null)
        {
            parameters["method"] = overrides.Method;
        }
        if (overrides?.Headers != null)
        {
            // Firefox does not correct content-length for a new body itself (bidiNetworkManager.ts).
            var headers = overrides.Headers;
            if (overrides.PostData != null)
            {
                headers = headers.Select(h => string.Equals(h.Key, "content-length", StringComparison.OrdinalIgnoreCase)
                    ? new KeyValuePair<string, string>(h.Key, overrides.PostData.Length.ToString(CultureInfo.InvariantCulture))
                    : h).ToList();
            }
            parameters["headers"] = Headers(headers);
        }
        if (overrides?.PostData != null)
        {
            parameters["body"] = new JsonObject { ["type"] = "base64", ["value"] = Convert.ToBase64String(overrides.PostData) };
        }
        return TolerateGoneAsync(Connected().SendAsync("network.continueRequest", parameters, null, cancellationToken));
    }

    /// <inheritdoc/>
    public Task FulfillInterceptedAsync(BackendInterception interception, int status, IReadOnlyList<KeyValuePair<string, string>> headers, byte[] body, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(interception);
        // The body is given whole, so a content-encoding header would make the browser decode it again.
        var kept = (headers ?? Array.Empty<KeyValuePair<string, string>>()).Where(h => !string.Equals(h.Key, "content-encoding", StringComparison.OrdinalIgnoreCase)).ToList();
        return TolerateGoneAsync(Connected().SendAsync("network.provideResponse", new JsonObject
        {
            ["request"] = interception.Id,
            ["statusCode"] = status,
            ["reasonPhrase"] = BackendSupport.StatusText(status),
            ["headers"] = Headers(kept),
            ["body"] = new JsonObject { ["type"] = "base64", ["value"] = Convert.ToBase64String(body ?? Array.Empty<byte>()) },
        }, null, cancellationToken));
    }

    /// <inheritdoc/>
    public Task AbortInterceptedAsync(BackendInterception interception, string errorCode, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(interception);
        // BiDi takes no reason: every abort is a network error.
        return TolerateGoneAsync(Connected().SendAsync("network.failRequest", new JsonObject { ["request"] = interception.Id }, null, cancellationToken));
    }

    /// <inheritdoc/>
    public async Task<byte[]> GetResponseBodyAsync(BackendPage page, string requestId, CancellationToken cancellationToken)
    {
        JsonElement result;
        try
        {
            result = await Connected().SendAsync("network.getData", new JsonObject { ["request"] = requestId, ["dataType"] = "response" }, null, cancellationToken).ConfigureAwait(false);
        }
        catch (ProtocolErrorException ex)
        {
            if (undisplayedErrorResponses.ContainsKey(requestId))
            {
                Capabilities.Require(Capability.UndisplayedErrorBody);
            }
            throw new PlayTestException("The response body is unavailable: " + ex.ProtocolMessage, ex);
        }
        return Bytes(result.TryGetProperty("bytes", out var bytes) ? bytes : default) ?? Array.Empty<byte>();
    }

    // ------------------------------------------------------------------ set-up and events

    /// <summary>The data collector of a new user context: request and response bodies of its pages.</summary>
    private Task AddDataCollectorAsync(string userContext, CancellationToken cancellationToken)
        => Connected().SendAsync("network.addDataCollector", new JsonObject
        {
            ["dataTypes"] = new JsonArray { "request", "response" },
            ["maxEncodedDataSize"] = MaxCollectedBodyBytes,
            ["userContexts"] = new JsonArray { userContext },
        }, null, cancellationToken);

    /// <summary>A tab the browser opened in a context with routes is intercepted from its start (sent before any later command).</summary>
    private void InterceptNewPage(BackendPage page)
    {
        if (!contextNetwork.TryGetValue(page.Context.Id, out var settings) || !settings.InterceptNewPages || !pageIntercepts.TryAdd(page.Id, ""))
        {
            return;
        }
        foreach (var command in InterceptionCommands(page, true, CancellationToken.None))
        {
            _ = command.ContinueWith(t => _ = t.Exception, CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);
        }
    }

    private void ForgetPageNetwork(string pageId)
    {
        pageIntercepts.TryRemove(pageId, out _);
        pageHeaders.TryRemove(pageId, out _);
    }

    private void SubscribeNetwork()
    {
        subscriptions.Add(client.Subscribe("network.beforeRequestSent", e => InOrder(e.Params, OnBeforeRequestSent)));
        subscriptions.Add(client.Subscribe("network.responseStarted", e => InOrder(e.Params, OnResponseStarted)));
        subscriptions.Add(client.Subscribe("network.responseCompleted", e => InOrder(e.Params, OnResponseCompleted)));
        subscriptions.Add(client.Subscribe("network.fetchError", e => InOrder(e.Params, OnFetchError)));
        subscriptions.Add(client.Subscribe("log.entryAdded", e => OnLogEntryAdded(e.Params)));
    }

    /// <summary>
    /// Runs an event's handling at once, unless an earlier event of the same request is still being handled (a request
    /// whose body is being read): then it runs after it, so each request's events reach the engine in order.
    /// </summary>
    private void InOrder(JsonElement p, Func<JsonElement, Task> handle)
    {
        var requestId = RequestId(p);
        if (requestChains.TryGetValue(requestId, out var chain))
        {
            var next = chain.ContinueWith(_ => handle(p), CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default).Unwrap();
            requestChains[requestId] = next;
            _ = next.ContinueWith(_ => requestChains.TryRemove(new KeyValuePair<string, Task>(requestId, next)), CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
            return;
        }
        var work = handle(p);
        if (!work.IsCompleted)
        {
            requestChains[requestId] = work;
            _ = work.ContinueWith(_ => requestChains.TryRemove(new KeyValuePair<string, Task>(requestId, work)), CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        }
    }

    private async Task OnBeforeRequestSent(JsonElement p)
    {
        var page = PageOf(p);
        if (page == null || !p.TryGetProperty("request", out var request))
        {
            return;
        }
        var url = Text(request, "url") ?? "";
        var requestId = Text(request, "request");
        var navigation = Text(p, "navigation");
        if (navigation != null)
        {
            seenNavigations[navigation] = 0;
            if (seenNavigations.Count > 1024)
            {
                seenNavigations.Clear();
            }
        }
        bool ours = IsBlockedByOurIntercept(page, p);
        if (url.StartsWith("data:", StringComparison.Ordinal))
        {
            if (ours)
            {
                await ContinueQuietlyAsync(requestId).ConfigureAwait(false);
            }
            return;
        }
        var headers = HeaderList(request);
        if (headers.Any(h => string.Equals(h.Key, "sec-websocket-key", StringComparison.OrdinalIgnoreCase)
                             || string.Equals(h.Key, "sec-websocket-version", StringComparison.OrdinalIgnoreCase)
                             || (string.Equals(h.Key, "upgrade", StringComparison.OrdinalIgnoreCase) && string.Equals(h.Value, "websocket", StringComparison.OrdinalIgnoreCase))))
        {
            // A WebSocket's handshake: reported as the WebSocket, not as a request (as on Chrome and Edge).
            webSocketRequests[requestId] = 0;
            if (ours)
            {
                await ContinueQuietlyAsync(requestId).ConfigureAwait(false);
            }
            EventSink?.OnWebSocketCreated(page, requestId, WebSocketUrl(url));
            return;
        }
        var method = Text(request, "method") ?? "GET";
        int redirectCount = p.TryGetProperty("redirectCount", out var count) && count.ValueKind == JsonValueKind.Number ? (int)count.GetDouble() : 0;
        if (ours && method == "OPTIONS" && IsPreflight(p, headers))
        {
            // A CORS preflight while requests are paused is accepted at once, assuming the route meant it (as the familiar API does).
            await AnswerPreflightAsync(requestId, headers).ConfigureAwait(false);
            return;
        }
        if (ours && redirectCount > 0)
        {
            // Redirects are not routed (as in the familiar API): the hop goes on at once.
            await ContinueQuietlyAsync(requestId).ConfigureAwait(false);
            ours = false;
        }
        byte[] postData = null;
        long bodySize = request.TryGetProperty("bodySize", out var size) && size.ValueKind == JsonValueKind.Number ? (long)size.GetDouble() : 0;
        if (bodySize > 0)
        {
            // The body is read before the request is reported (IRequest.PostData is a property); later events of this
            // request wait for it (InOrder).
            try
            {
                var data = await Connected().SendAsync("network.getData", new JsonObject { ["request"] = requestId, ["dataType"] = "request" }, null, CancellationToken.None).ConfigureAwait(false);
                postData = Bytes(data.TryGetProperty("bytes", out var bytes) ? bytes : default);
            }
            catch (PlayTestException)
            {
                // Not collected (too large, or the request went away): reported without its body.
            }
        }
        double wallTime = p.TryGetProperty("timestamp", out var timestamp) && timestamp.ValueKind == JsonValueKind.Number ? timestamp.GetDouble() : DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        EventSink?.OnRequest(new BackendRequest
        {
            Page = page,
            Id = requestId,
            Url = url,
            Method = method,
            Headers = headers,
            HeadersAreFinal = true,
            PostData = postData,
            ResourceType = ResourceType(Text(request, "destination") ?? "", request.TryGetProperty("initiatorType", out var initiatorType) && initiatorType.ValueKind == JsonValueKind.String ? initiatorType.GetString() : null,
                p.TryGetProperty("initiator", out var initiator) ? Text(initiator, "type") : null),
            NavigationId = navigation,
            IsRedirect = redirectCount > 0,
            Interception = ours ? new BackendInterception { Page = page, Id = requestId } : null,
            WallTime = wallTime,
        });
    }

    private Task OnResponseStarted(JsonElement p)
    {
        var page = PageOf(p);
        var requestId = RequestId(p);
        if (page == null || webSocketRequests.ContainsKey(requestId) || !p.TryGetProperty("response", out var response))
        {
            return Task.CompletedTask;
        }
        int status = response.TryGetProperty("status", out var s) && s.ValueKind == JsonValueKind.Number ? (int)s.GetDouble() : 0;
        if (Text(p, "navigation") != null && status >= 400)
        {
            respondedNavigations[requestId] = 0;
        }
        var reported = new BackendResponse(Text(response, "url"), status, Text(response, "statusText"), HeaderList(response));
        EventSink?.OnResponse(page, requestId, Text(p, "navigation") != null ? DocumentResponse(page.Lifecycle, reported) : reported, false);
        return Task.CompletedTask;
    }

    private Task OnResponseCompleted(JsonElement p)
    {
        var page = PageOf(p);
        var requestId = RequestId(p);
        if (page == null)
        {
            return Task.CompletedTask;
        }
        if (webSocketRequests.TryRemove(requestId, out _))
        {
            return Task.CompletedTask;
        }
        respondedNavigations.TryRemove(requestId, out _);
        EventSink?.OnRequestFinished(page, requestId);
        return Task.CompletedTask;
    }

    private Task OnFetchError(JsonElement p)
    {
        var page = PageOf(p);
        var requestId = RequestId(p);
        if (page == null)
        {
            return Task.CompletedTask;
        }
        if (webSocketRequests.TryRemove(requestId, out _))
        {
            return Task.CompletedTask;
        }
        if (respondedNavigations.TryRemove(requestId, out _) && Text(p, "errorText") == "NS_ERROR_NET_ERROR_RESPONSE")
        {
            // Firefox ends a navigation whose error response it will not display (a 404 with a JSON body) with this
            // error AFTER the whole response arrived: the request finished, as on Chrome and Edge (phase 3 rule). Its
            // body is not kept (the data collector reports it aborted): Capability.UndisplayedErrorBody.
            undisplayedErrorResponses[requestId] = 0;
            EventSink?.OnRequestFinished(page, requestId);
            return Task.CompletedTask;
        }
        EventSink?.OnRequestFailed(page, requestId, Text(p, "errorText") ?? "");
        return Task.CompletedTask;
    }

    private void OnLogEntryAdded(JsonElement p)
    {
        var source = p.TryGetProperty("source", out var s) ? s : default;
        var contextId = Text(source, "context");
        if (contextId == null || !pages.TryGetValue(contextId, out var page))
        {
            return;
        }
        var type = Text(p, "type");
        var frames = new List<(string Function, string Url, int Line, int Column)>();
        if (p.TryGetProperty("stackTrace", out var stack) && stack.TryGetProperty("callFrames", out var callFrames) && callFrames.ValueKind == JsonValueKind.Array)
        {
            foreach (var frame in callFrames.EnumerateArray())
            {
                frames.Add((Text(frame, "functionName"), Text(frame, "url") ?? "", IntOf(frame, "lineNumber"), IntOf(frame, "columnNumber")));
            }
        }
        if (type == "javascript" && Text(p, "level") == "error")
        {
            // The error text and its stack, lines and columns counted from 1 (as bidiPage.ts writes it).
            var text = new StringBuilder(Text(p, "text") ?? "Error");
            foreach (var (function, url, line, column) in frames)
            {
                var location = url + ":" + (line + 1).ToString(CultureInfo.InvariantCulture) + ":" + (column + 1).ToString(CultureInfo.InvariantCulture);
                text.Append('\n').Append(string.IsNullOrEmpty(function) ? "    at " + location : "    at " + function + " (" + location + ")");
            }
            EventSink?.OnPageError(page, text.ToString());
            return;
        }
        if (type != "console")
        {
            return;
        }
        var method = Text(p, "method") ?? "log";
        var top = frames.Count > 0 ? frames[0] : (null, "", 0, 0);
        EventSink?.OnConsoleMessage(new BackendConsoleMessage
        {
            Page = page,
            Type = method == "warn" ? "warning" : method,
            Text = ConsoleText(p),
            Url = top.Url,
            LineNumber = top.Line,
            ColumnNumber = top.Column,
            Timestamp = p.TryGetProperty("timestamp", out var timestamp) && timestamp.ValueKind == JsonValueKind.Number ? timestamp.GetDouble() : DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
        });
    }

    /// <summary>
    /// The text of a console message: the previews of its arguments joined with spaces, written as Chrome and Edge write
    /// them ("{a: 1}", "[1, 2]"); Firefox's own text when an argument has no such preview (an error, a function, a node).
    /// </summary>
    private static string ConsoleText(JsonElement p)
    {
        var browserText = Text(p, "text") ?? "";
        if (!p.TryGetProperty("args", out var args) || args.ValueKind != JsonValueKind.Array)
        {
            return browserText;
        }
        var previews = new List<string>();
        foreach (var arg in args.EnumerateArray())
        {
            var preview = Preview(arg, nested: false);
            if (preview == null)
            {
                return browserText;
            }
            previews.Add(preview);
        }
        return string.Join(" ", previews);
    }

    private static string Preview(JsonElement value, bool nested)
    {
        var type = Text(value, "type");
        value.TryGetProperty("value", out var plain);
        switch (type)
        {
            case "undefined":
                return "undefined";
            case "null":
                return "null";
            case "string":
                return plain.ValueKind == JsonValueKind.String ? plain.GetString() : "";
            case "boolean":
                return plain.ValueKind == JsonValueKind.True ? "true" : "false";
            case "number":
                return plain.ValueKind == JsonValueKind.String ? plain.GetString() : plain.ValueKind == JsonValueKind.Number ? plain.GetRawText() : null;
            case "bigint":
                return plain.ValueKind == JsonValueKind.String ? plain.GetString() + "n" : null;
            case "object":
                if (nested)
                {
                    return "Object";
                }
                if (plain.ValueKind != JsonValueKind.Array)
                {
                    return null;
                }
                var properties = new List<string>();
                foreach (var pair in plain.EnumerateArray())
                {
                    if (pair.ValueKind != JsonValueKind.Array || pair.GetArrayLength() != 2 || pair[0].ValueKind != JsonValueKind.String)
                    {
                        return null;
                    }
                    var inner = Preview(pair[1], nested: true);
                    if (inner == null)
                    {
                        return null;
                    }
                    properties.Add(pair[0].GetString() + ": " + inner);
                }
                return "{" + string.Join(", ", properties) + "}";
            case "array":
                if (nested)
                {
                    return plain.ValueKind == JsonValueKind.Array ? "Array(" + plain.GetArrayLength().ToString(CultureInfo.InvariantCulture) + ")" : null;
                }
                if (plain.ValueKind != JsonValueKind.Array)
                {
                    return null;
                }
                var items = new List<string>();
                foreach (var item in plain.EnumerateArray())
                {
                    var inner = Preview(item, nested: true);
                    if (inner == null)
                    {
                        return null;
                    }
                    items.Add(inner);
                }
                return "[" + string.Join(", ", items) + "]";
            default:
                return null;
        }
    }

    // The familiar resource types of BiDi's destination and initiator types (bidiNetworkManager.ts resourceTypeFromBidi).
    private static string ResourceType(string destination, string requestInitiatorType, string eventInitiatorType) => destination switch
    {
        "audio" => "media",
        "audioworklet" => "script",
        "document" => "document",
        "font" => "font",
        "frame" => "document",
        "iframe" => "document",
        "image" => "image",
        "object" => "other",
        "paintworklet" => "script",
        "script" => "script",
        "serviceworker" => "script",
        "sharedworker" => "script",
        "style" => "stylesheet",
        "track" => "texttrack",
        "video" => "media",
        "worker" => "script",
        "" => requestInitiatorType switch
        {
            "fetch" => "fetch",
            "font" => "font",
            "xmlhttprequest" => "xhr",
            null => eventInitiatorType == "script" ? "xhr" : "document",
            _ => "other",
        },
        _ => "other",
    };

    private bool IsBlockedByOurIntercept(BackendPage page, JsonElement p)
    {
        if (!(p.TryGetProperty("isBlocked", out var blocked) && blocked.ValueKind == JsonValueKind.True))
        {
            return false;
        }
        // Blocked on a page PlayTest intercepts (also while its intercept's id is still on its way), or by one of
        // PlayTest's intercepts that was removed meanwhile. A storage page's own intercept is never ours.
        if (pageIntercepts.ContainsKey(page.Id))
        {
            return true;
        }
        if (p.TryGetProperty("intercepts", out var intercepts) && intercepts.ValueKind == JsonValueKind.Array)
        {
            foreach (var intercept in intercepts.EnumerateArray())
            {
                if (intercept.ValueKind == JsonValueKind.String && ownedIntercepts.ContainsKey(intercept.GetString()))
                {
                    return true;
                }
            }
        }
        return false;
    }

    private static bool IsPreflight(JsonElement p, IReadOnlyList<KeyValuePair<string, string>> headers)
        => (p.TryGetProperty("initiator", out var initiator) && Text(initiator, "type") == "preflight")
           || headers.Any(h => string.Equals(h.Key, "access-control-request-method", StringComparison.OrdinalIgnoreCase));

    private Task AnswerPreflightAsync(string requestId, IReadOnlyList<KeyValuePair<string, string>> headers)
    {
        string Header(string name) => headers.FirstOrDefault(h => string.Equals(h.Key, name, StringComparison.OrdinalIgnoreCase)).Value;
        var answer = new List<KeyValuePair<string, string>>
        {
            new KeyValuePair<string, string>("Access-Control-Allow-Origin", Header("origin") ?? "*"),
            new KeyValuePair<string, string>("Access-Control-Allow-Methods", Header("access-control-request-method") ?? "GET, POST, OPTIONS, DELETE"),
            new KeyValuePair<string, string>("Access-Control-Allow-Credentials", "true"),
        };
        if (Header("access-control-request-headers") is string requested)
        {
            answer.Add(new KeyValuePair<string, string>("Access-Control-Allow-Headers", requested));
        }
        return TolerateGoneAsync(Connected().SendAsync("network.provideResponse", new JsonObject
        {
            ["request"] = requestId,
            ["statusCode"] = 204,
            ["headers"] = Headers(answer),
        }, null, CancellationToken.None));
    }

    private Task ContinueQuietlyAsync(string requestId)
        => TolerateGoneAsync(Connected().SendAsync("network.continueRequest", new JsonObject { ["request"] = requestId }, null, CancellationToken.None));

    private IEnumerable<Task> InterceptionCommands(BackendPage page, bool enabled, CancellationToken cancellationToken)
    {
        // While requests are paused the cache is bypassed, so every request reaches the routes.
        yield return CacheCommand(page.Id, enabled, cancellationToken);
        yield return AddInterceptAsync(page, cancellationToken);
    }

    private async Task AddInterceptAsync(BackendPage page, CancellationToken cancellationToken)
    {
        var result = await Connected().SendAsync("network.addIntercept", new JsonObject
        {
            ["phases"] = new JsonArray { "beforeRequestSent" },
            ["contexts"] = new JsonArray { page.Id },
        }, null, cancellationToken).ConfigureAwait(false);
        var id = result.GetProperty("intercept").GetString();
        ownedIntercepts[id] = 0;
        if (!pageIntercepts.TryUpdate(page.Id, id, ""))
        {
            // Switched off meanwhile.
            await Connected().SendAsync("network.removeIntercept", new JsonObject { ["intercept"] = id }, null, CancellationToken.None).ConfigureAwait(false);
        }
    }

    private Task CacheCommand(string pageId, bool bypass, CancellationToken cancellationToken)
        => Connected().SendAsync("network.setCacheBehavior", new JsonObject
        {
            ["cacheBehavior"] = bypass ? "bypass" : "default",
            ["contexts"] = new JsonArray { pageId },
        }, null, cancellationToken);

    private Task SendPageHeadersAsync(BackendPage page, IReadOnlyList<KeyValuePair<string, string>> headers, CancellationToken cancellationToken)
        => Connected().SendAsync("network.setExtraHeaders", new JsonObject
        {
            ["headers"] = Headers(headers),
            ["contexts"] = new JsonArray { page.Id },
        }, null, cancellationToken);

    /// <summary>
    /// Navigates with a Referer: BiDi's navigate command takes none, so the page's extra headers carry it until the
    /// navigation's request has been sent.
    /// </summary>
    private async Task<T> WithRefererAsync<T>(BackendPage page, string referer, Func<Task<T>> navigate, Func<T, string> navigationOf, CancellationToken cancellationToken)
    {
        pageHeaders.TryGetValue(page.Id, out var own);
        var withReferer = BackendSupport.MergeHeaders(own, new[] { new KeyValuePair<string, string>("Referer", referer) });
        await SendPageHeadersAsync(page, withReferer, cancellationToken).ConfigureAwait(false);
        try
        {
            var result = await navigate().ConfigureAwait(false);
            var navigation = navigationOf(result);
            var limit = DateTime.UtcNow + TimeSpan.FromSeconds(5);
            while (navigation != null && !seenNavigations.ContainsKey(navigation) && DateTime.UtcNow < limit && !page.IsClosed)
            {
                await FlushEventsAsync(cancellationToken).ConfigureAwait(false);
                await Task.Delay(10, cancellationToken).ConfigureAwait(false);
            }
            return result;
        }
        finally
        {
            if (!page.IsClosed)
            {
                try
                {
                    await SendPageHeadersAsync(page, own ?? Array.Empty<KeyValuePair<string, string>>(), CancellationToken.None).ConfigureAwait(false);
                }
                catch (PlayTestException)
                {
                    // The page went away.
                }
            }
        }
    }

    private static string WebSocketUrl(string url)
    {
        if (url.StartsWith("https:", StringComparison.OrdinalIgnoreCase))
        {
            return "wss:" + url.Substring(6);
        }
        return url.StartsWith("http:", StringComparison.OrdinalIgnoreCase) ? "ws:" + url.Substring(5) : url;
    }

    private BackendPage PageOf(JsonElement p)
    {
        var id = Text(p, "context");
        return id != null && pages.TryGetValue(id, out var page) ? page : null;
    }

    private static IReadOnlyList<KeyValuePair<string, string>> HeaderList(JsonElement owner)
    {
        var headers = new List<KeyValuePair<string, string>>();
        if (owner.ValueKind == JsonValueKind.Object && owner.TryGetProperty("headers", out var list) && list.ValueKind == JsonValueKind.Array)
        {
            foreach (var header in list.EnumerateArray())
            {
                var name = Text(header, "name");
                if (name != null && header.TryGetProperty("value", out var value))
                {
                    var bytes = Bytes(value);
                    headers.Add(new KeyValuePair<string, string>(name, Text(value, "type") == "base64" ? Encoding.Latin1.GetString(bytes ?? Array.Empty<byte>()) : Text(value, "value") ?? ""));
                }
            }
        }
        return headers;
    }

    private static JsonArray Headers(IEnumerable<KeyValuePair<string, string>> headers)
    {
        var array = new JsonArray();
        foreach (var header in headers)
        {
            array.Add(new JsonObject { ["name"] = header.Key, ["value"] = new JsonObject { ["type"] = "string", ["value"] = header.Value } });
        }
        return array;
    }

    /// <summary>A BiDi BytesValue ({type: string | base64, value}) as bytes, or null.</summary>
    private static byte[] Bytes(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.Object)
        {
            return null;
        }
        var text = Text(value, "value") ?? "";
        return Text(value, "type") == "base64" ? Convert.FromBase64String(text) : Encoding.UTF8.GetBytes(text);
    }

    private static int IntOf(JsonElement element, string name)
        => element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number ? (int)value.GetDouble() : 0;

    // A paused request whose page or request went away meanwhile cannot be released any more: nothing to do.
    private static async Task TolerateGoneAsync(Task command)
    {
        try
        {
            await command.ConfigureAwait(false);
        }
        catch (ProtocolErrorException ex) when (ex.Code == "no such request" || (ex.ProtocolMessage != null && ex.ProtocolMessage.Contains("no such request", StringComparison.OrdinalIgnoreCase)))
        {
            // Gone.
        }
        catch (ConnectionClosedException)
        {
            // The browser went away.
        }
    }
}
