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

namespace CodeBrix.WebPlatform.PlayTest.Protocols.Chromium;

/// <summary>
/// The page's network, console and script errors on Chrome and Edge (phase 6), all through the protocol: the Network
/// domain's request, response, finish and failure events (with the extra-information headers), WebSocket creation,
/// frames and closing; the Fetch domain (patterns "*" at the Request stage) for the engine's routes, matched with the
/// Network events by the request id; Network.setExtraHTTPHeaders, Network.emulateNetworkConditions,
/// Network.getResponseBody; and the Runtime domain's console calls and uncaught exceptions.
/// </summary>
// The rules for pairing a paused request with its Network event, for redirects, preflights, 204 answers, abort codes and
// console previews follow crNetworkManager.ts, crExecutionContext.ts and javascript.ts of microsoft/playwright v1.65.1
// (see THIRD-PARTY-NOTICES.txt).
internal sealed partial class ChromiumBackend
{
    private readonly ConcurrentDictionary<string, ChromiumPageNetwork> pageNetworks = new ConcurrentDictionary<string, ChromiumPageNetwork>(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, BackendNetworkSettings> contextNetwork = new ConcurrentDictionary<string, BackendNetworkSettings>(StringComparer.Ordinal);

    // The familiar abort error codes and the Network.ErrorReason each stands for (crNetworkManager.ts errorReasons).
    private static readonly Dictionary<string, string> ErrorReasons = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["aborted"] = "Aborted",
        ["accessdenied"] = "AccessDenied",
        ["addressunreachable"] = "AddressUnreachable",
        ["blockedbyclient"] = "BlockedByClient",
        ["blockedbyresponse"] = "BlockedByResponse",
        ["connectionaborted"] = "ConnectionAborted",
        ["connectionclosed"] = "ConnectionClosed",
        ["connectionfailed"] = "ConnectionFailed",
        ["connectionrefused"] = "ConnectionRefused",
        ["connectionreset"] = "ConnectionReset",
        ["internetdisconnected"] = "InternetDisconnected",
        ["namenotresolved"] = "NameNotResolved",
        ["timedout"] = "TimedOut",
        ["failed"] = "Failed",
    };

    /// <inheritdoc/>
    public async Task ApplyContextNetworkAsync(BackendContext context, BackendNetworkSettings settings, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(settings);
        contextNetwork.TryGetValue(context.Id, out var before);
        contextNetwork[context.Id] = settings;
        var work = new List<Task>();
        foreach (var network in pageNetworks.Values)
        {
            if (!ReferenceEquals(network.Page.Context, context) || network.Page.IsClosed)
            {
                continue;
            }
            if (before == null || !SameHeaders(before.ExtraHeaders, settings.ExtraHeaders))
            {
                work.Add(Ignore(SetHeadersCommand(network, settings)));
            }
            if ((before?.Offline ?? false) != settings.Offline)
            {
                work.Add(Ignore(OfflineCommand(network.Session, settings.Offline, cancellationToken)));
            }
        }
        await Task.WhenAll(work).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public Task SetPageExtraHeadersAsync(BackendPage page, IReadOnlyList<KeyValuePair<string, string>> headers, CancellationToken cancellationToken)
    {
        var network = NetworkOf(page);
        network.PageHeaders = headers ?? Array.Empty<KeyValuePair<string, string>>();
        contextNetwork.TryGetValue(page.Context.Id, out var settings);
        return SetHeadersCommand(network, settings);
    }

    /// <inheritdoc/>
    public async Task SetRequestInterceptionAsync(BackendPage page, bool enabled, CancellationToken cancellationToken)
    {
        var network = NetworkOf(page);
        if (network.Intercepting == enabled)
        {
            return;
        }
        network.Intercepting = enabled;
        await Task.WhenAll(InterceptionCommands(network.Session, enabled, cancellationToken)).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public Task ContinueInterceptedAsync(BackendInterception interception, BackendRequestOverrides overrides, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(interception);
        var parameters = new JsonObject { ["requestId"] = interception.Id };
        if (overrides?.Url != null)
        {
            parameters["url"] = overrides.Url;
        }
        if (overrides?.Method != null)
        {
            parameters["method"] = overrides.Method;
        }
        if (overrides?.PostData != null)
        {
            parameters["postData"] = Convert.ToBase64String(overrides.PostData);
        }
        if (overrides?.Headers != null)
        {
            // Never the cookie header: since Chromium 145 it would override the cookie store (crNetworkManager.ts).
            parameters["headers"] = HeaderEntries(overrides.Headers.Where(h => !string.Equals(h.Key, "cookie", StringComparison.OrdinalIgnoreCase)));
        }
        return TolerateGoneAsync(SessionOf(interception.Page).SendAsync("Fetch.continueRequest", parameters, null, cancellationToken));
    }

    /// <inheritdoc/>
    public Task FulfillInterceptedAsync(BackendInterception interception, int status, IReadOnlyList<KeyValuePair<string, string>> headers, byte[] body, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(interception);
        var parameters = new JsonObject
        {
            ["requestId"] = interception.Id,
            ["responseCode"] = status,
            ["responsePhrase"] = BackendSupport.StatusText(status),
            ["responseHeaders"] = HeaderEntries(SplitSetCookie(headers)),
            ["body"] = Convert.ToBase64String(body ?? Array.Empty<byte>()),
        };
        return TolerateGoneAsync(SessionOf(interception.Page).SendAsync("Fetch.fulfillRequest", parameters, null, cancellationToken));
    }

    /// <inheritdoc/>
    public Task AbortInterceptedAsync(BackendInterception interception, string errorCode, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(interception);
        if (!ErrorReasons.TryGetValue(errorCode ?? "failed", out var reason))
        {
            throw new PlayTestException("Unknown error code: " + errorCode);
        }
        return TolerateGoneAsync(SessionOf(interception.Page).SendAsync("Fetch.failRequest", new JsonObject { ["requestId"] = interception.Id, ["errorReason"] = reason }, null, cancellationToken));
    }

    /// <inheritdoc/>
    public async Task<byte[]> GetResponseBodyAsync(BackendPage page, string requestId, CancellationToken cancellationToken)
    {
        JsonElement result;
        try
        {
            result = await SessionOf(page).SendAsync("Network.getResponseBody", new JsonObject { ["requestId"] = requestId }, null, cancellationToken).ConfigureAwait(false);
        }
        catch (ProtocolErrorException ex)
        {
            throw new PlayTestException("The response body is unavailable: " + ex.ProtocolMessage, ex);
        }
        var body = Text(result, "body") ?? "";
        return result.TryGetProperty("base64Encoded", out var encoded) && encoded.ValueKind == JsonValueKind.True
            ? Convert.FromBase64String(body)
            : Encoding.UTF8.GetBytes(body);
    }

    // ------------------------------------------------------------------ set-up and events

    /// <summary>The network part of a page's paused set-up: extra headers, offline, and interception for a popup of a context with routes.</summary>
    private IEnumerable<Task> NetworkSetUpCommands(ChromiumSession session, ChromiumPageNetwork network, bool openedByBrowser)
    {
        // Console messages and uncaught errors (Runtime.consoleAPICalled / exceptionThrown).
        yield return session.SendAsync("Runtime.enable", null, null, CancellationToken.None);
        if (network == null || !contextNetwork.TryGetValue(network.Page.Context.Id, out var settings))
        {
            yield break;
        }
        if (settings.ExtraHeaders.Count > 0)
        {
            yield return SetHeadersCommand(network, settings);
        }
        if (settings.Offline)
        {
            yield return OfflineCommand(session, true, CancellationToken.None);
        }
        if (openedByBrowser && settings.InterceptNewPages)
        {
            network.Intercepting = true;
            foreach (var command in InterceptionCommands(session, true, CancellationToken.None))
            {
                yield return command;
            }
        }
    }

    /// <summary>Wires a page session's network, console and error events (before the page is resumed).</summary>
    private List<ProtocolSubscription> SubscribeNetwork(ChromiumSession session, ChromiumPageNetwork network)
    {
        pageNetworks[network.Page.Id] = network;
        return new List<ProtocolSubscription>
        {
            session.Subscribe("Network.requestWillBeSent", e => OnRequestWillBeSent(network, e.Params)),
            session.Subscribe("Fetch.requestPaused", e => OnRequestPaused(network, e.Params)),
            session.Subscribe("Network.requestWillBeSentExtraInfo", e => Sink()?.OnRequestHeaders(network.Page, Text(e.Params, "requestId"), ObjectHeaders(e.Params, "headers"))),
            session.Subscribe("Network.responseReceivedExtraInfo", e => Sink()?.OnResponseHeaders(network.Page, Text(e.Params, "requestId"), ObjectHeaders(e.Params, "headers"))),
            session.Subscribe("Network.responseReceived", e => OnResponseReceived(network, e.Params)),
            session.Subscribe("Network.loadingFinished", e => OnLoadingFinished(network, e.Params)),
            session.Subscribe("Network.loadingFailed", e => OnLoadingFailed(network, e.Params)),
            session.Subscribe("Network.webSocketCreated", e => Sink()?.OnWebSocketCreated(network.Page, Text(e.Params, "requestId"), Text(e.Params, "url"))),
            session.Subscribe("Network.webSocketFrameSent", e => OnWebSocketFrame(network, e.Params, sent: true)),
            session.Subscribe("Network.webSocketFrameReceived", e => OnWebSocketFrame(network, e.Params, sent: false)),
            session.Subscribe("Network.webSocketFrameError", e => Sink()?.OnWebSocketError(network.Page, Text(e.Params, "requestId"), Text(e.Params, "errorMessage") ?? "")),
            session.Subscribe("Network.webSocketClosed", e => Sink()?.OnWebSocketClosed(network.Page, Text(e.Params, "requestId"))),
            session.Subscribe("Runtime.consoleAPICalled", e => OnConsoleApiCalled(network, e.Params)),
            session.Subscribe("Runtime.exceptionThrown", e => OnExceptionThrown(network, e.Params)),
        };
    }

    private IBackendNetworkSink Sink() => EventSink;

    private ChromiumPageNetwork NetworkOf(BackendPage page)
    {
        var session = SessionOf(page);
        return pageNetworks.TryGetValue(page.Id, out var network) ? network : pageNetworks.GetOrAdd(page.Id, _ => new ChromiumPageNetwork(page, session));
    }

    private void OnRequestWillBeSent(ChromiumPageNetwork network, JsonElement p)
    {
        if (!p.TryGetProperty("request", out var request) || (Text(request, "url") ?? "").StartsWith("data:", StringComparison.Ordinal))
        {
            return;
        }
        var requestId = Text(p, "requestId");
        if (p.TryGetProperty("redirectResponse", out var redirectResponse) && redirectResponse.ValueKind == JsonValueKind.Object)
        {
            // A redirect: the request this one follows got its (redirect) response and ended.
            bool hasExtra = p.TryGetProperty("redirectHasExtraInfo", out var extra) && extra.ValueKind == JsonValueKind.True;
            Sink()?.OnResponse(network.Page, requestId, ReadResponse(redirectResponse), hasExtra);
            Sink()?.OnRequestFinished(network.Page, requestId);
        }
        lock (network.Gate)
        {
            if (network.PausedFirst.Remove(requestId, out var paused))
            {
                Report(network, p, paused);
                return;
            }
            if (network.Intercepting)
            {
                // Paired with its Fetch.requestPaused when that comes.
                network.WaitingForPause[requestId] = p;
                return;
            }
        }
        Report(network, p, null);
    }

    private void OnRequestPaused(ChromiumPageNetwork network, JsonElement p)
    {
        if (!network.EverIntercepted)
        {
            // Not paused for the engine's routes (a storage page answers its own pauses).
            return;
        }
        var interceptionId = Text(p, "requestId");
        var networkId = Text(p, "networkId");
        var request = p.TryGetProperty("request", out var r) ? r : default;
        if (string.IsNullOrEmpty(networkId))
        {
            // Unknown to the Network domain: it is never reported; let it go.
            _ = Ignore(network.Session.SendAsync("Fetch.continueRequest", new JsonObject { ["requestId"] = interceptionId }, null, CancellationToken.None));
            return;
        }
        if ((Text(request, "url") ?? "").StartsWith("data:", StringComparison.Ordinal))
        {
            return;
        }
        if (!string.IsNullOrEmpty(Text(p, "redirectedRequestId")))
        {
            // Redirects are not routed (as in the familiar API): the hop goes on at once.
            _ = Ignore(network.Session.SendAsync("Fetch.continueRequest", new JsonObject { ["requestId"] = interceptionId }, null, CancellationToken.None));
            lock (network.Gate)
            {
                if (network.WaitingForPause.Remove(networkId, out var redirectWillBeSent))
                {
                    Report(network, redirectWillBeSent, null);
                }
            }
            return;
        }
        lock (network.Gate)
        {
            if (network.WaitingForPause.Remove(networkId, out var willBeSent))
            {
                Report(network, willBeSent, p);
                return;
            }
            if (network.Reported.Contains(networkId))
            {
                // Reported already without a pause (interception came on later): nothing else continues it.
                _ = Ignore(network.Session.SendAsync("Fetch.continueRequest", new JsonObject { ["requestId"] = interceptionId }, null, CancellationToken.None));
                return;
            }
            network.PausedFirst[networkId] = p;
        }
    }

    /// <summary>Reports a request (paused when <paramref name="paused"/> is given). Called with the page network's lock held or on the dispatch task.</summary>
    private void Report(ChromiumPageNetwork network, JsonElement willBeSent, JsonElement? paused)
    {
        var requestId = Text(willBeSent, "requestId");
        var source = paused.HasValue && paused.Value.TryGetProperty("request", out var pausedRequest) ? pausedRequest : willBeSent.GetProperty("request");
        var method = Text(source, "method") ?? "GET";
        var type = Text(willBeSent, "type") ?? "Other";
        bool isNavigation = string.Equals(requestId, Text(willBeSent, "loaderId"), StringComparison.Ordinal) && type == "Document";
        bool isRedirect = willBeSent.TryGetProperty("redirectResponse", out var redirect) && redirect.ValueKind == JsonValueKind.Object;
        if (paused.HasValue && IsPreflight(method, willBeSent))
        {
            // A CORS preflight while requests are paused is accepted at once, assuming the route meant it (as the familiar API does).
            _ = Ignore(network.Session.SendAsync("Fetch.fulfillRequest", PreflightAnswer(Text(paused.Value, "requestId"), source), null, CancellationToken.None));
            return;
        }
        network.Reported.Add(requestId);
        if (network.Reported.Count > 4096)
        {
            network.Reported.Clear();
        }
        double wallTime = willBeSent.TryGetProperty("wallTime", out var wall) && wall.ValueKind == JsonValueKind.Number ? wall.GetDouble() * 1000 : DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        Sink()?.OnRequest(new BackendRequest
        {
            Page = network.Page,
            Id = requestId,
            Url = (Text(source, "url") ?? "") + (Text(source, "urlFragment") ?? ""),
            Method = method,
            Headers = ObjectHeaders(source, "headers"),
            HeadersAreFinal = paused.HasValue,
            PostData = PostData(source),
            ResourceType = type.ToLowerInvariant(),
            NavigationId = isNavigation ? requestId : null,
            IsRedirect = isRedirect,
            Interception = paused.HasValue ? new BackendInterception { Page = network.Page, Id = Text(paused.Value, "requestId") } : null,
            WallTime = wallTime,
        });
    }

    private void OnResponseReceived(ChromiumPageNetwork network, JsonElement p)
    {
        var requestId = Text(p, "requestId");
        ReportIfWaiting(network, requestId);
        if (!p.TryGetProperty("response", out var response))
        {
            return;
        }
        var read = ReadResponse(response);
        lock (network.Gate)
        {
            network.Statuses[requestId] = read.Status;
        }
        bool hasExtra = p.TryGetProperty("hasExtraInfo", out var extra) && extra.ValueKind == JsonValueKind.True;
        bool fromCache = response.TryGetProperty("fromDiskCache", out var disk) && disk.ValueKind == JsonValueKind.True;
        Sink()?.OnResponse(network.Page, requestId, read, hasExtra && !fromCache);
    }

    private void OnLoadingFinished(ChromiumPageNetwork network, JsonElement p)
    {
        var requestId = Text(p, "requestId");
        ReportIfWaiting(network, requestId);
        lock (network.Gate)
        {
            network.Statuses.Remove(requestId);
        }
        Sink()?.OnRequestFinished(network.Page, requestId);
    }

    private void OnLoadingFailed(ChromiumPageNetwork network, JsonElement p)
    {
        var requestId = Text(p, "requestId");
        // Failed before it could be paused: it is reported now, then its failure.
        ReportIfWaiting(network, requestId);
        int status;
        lock (network.Gate)
        {
            network.Statuses.Remove(requestId, out status);
        }
        if (status == 204)
        {
            // Chromium aborts a 204 subresource response; other browsers finish it (crNetworkManager.ts).
            Sink()?.OnRequestFinished(network.Page, requestId);
            return;
        }
        Sink()?.OnRequestFailed(network.Page, requestId, Text(p, "errorText") ?? Text(p, "blockedReason") ?? "");
    }

    private void ReportIfWaiting(ChromiumPageNetwork network, string requestId)
    {
        lock (network.Gate)
        {
            if (network.WaitingForPause.Remove(requestId, out var willBeSent))
            {
                Report(network, willBeSent, null);
            }
        }
    }

    private void OnWebSocketFrame(ChromiumPageNetwork network, JsonElement p, bool sent)
    {
        if (!p.TryGetProperty("response", out var response))
        {
            return;
        }
        int opcode = response.TryGetProperty("opcode", out var op) && op.ValueKind == JsonValueKind.Number ? (int)op.GetDouble() : 1;
        Sink()?.OnWebSocketFrame(network.Page, Text(p, "requestId"), sent, opcode, Text(response, "payloadData") ?? "");
    }

    private void OnConsoleApiCalled(ChromiumPageNetwork network, JsonElement p)
    {
        // Context 0: messages DevTools kept from removed contexts, reported when Runtime is enabled; not this page's now.
        if (p.TryGetProperty("executionContextId", out var context) && context.ValueKind == JsonValueKind.Number && context.GetInt64() == 0)
        {
            return;
        }
        var previews = new List<string>();
        var objects = new List<string>();
        if (p.TryGetProperty("args", out var args) && args.ValueKind == JsonValueKind.Array)
        {
            foreach (var arg in args.EnumerateArray())
            {
                previews.Add(Preview(arg));
                var objectId = Text(arg, "objectId");
                if (objectId != null)
                {
                    objects.Add(objectId);
                }
            }
        }
        // Only the previews are needed: the argument objects are let go at once.
        foreach (var objectId in objects)
        {
            _ = Ignore(network.Session.SendAsync("Runtime.releaseObject", new JsonObject { ["objectId"] = objectId }, null, CancellationToken.None));
        }
        var (url, line, column) = TopFrame(p);
        Sink()?.OnConsoleMessage(new BackendConsoleMessage
        {
            Page = network.Page,
            Type = Text(p, "type") ?? "log",
            Text = string.Join(" ", previews),
            Url = url,
            LineNumber = line,
            ColumnNumber = column,
            Timestamp = p.TryGetProperty("timestamp", out var timestamp) && timestamp.ValueKind == JsonValueKind.Number ? timestamp.GetDouble() : DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
        });
    }

    private void OnExceptionThrown(ChromiumPageNetwork network, JsonElement p)
    {
        if (!p.TryGetProperty("exceptionDetails", out var details))
        {
            return;
        }
        string text;
        if (details.TryGetProperty("exception", out var exception) && exception.ValueKind == JsonValueKind.Object)
        {
            // An Error object's description is its stack ("Error: message\n    at ..."); a thrown value is its preview.
            text = Text(exception, "description") ?? Preview(exception);
            if (Text(exception, "subtype") != "error" && Text(exception, "type") != "object")
            {
                text = "Error: " + Preview(exception);
            }
        }
        else
        {
            text = Text(details, "text") ?? "Error";
        }
        Sink()?.OnPageError(network.Page, text);
    }

    // The preview of a console argument (crExecutionContext.ts renderPreview).
    private static string Preview(JsonElement value)
    {
        var type = Text(value, "type");
        if (type == "undefined")
        {
            return "undefined";
        }
        if (value.TryGetProperty("value", out var plain))
        {
            return plain.ValueKind switch
            {
                JsonValueKind.String => plain.GetString(),
                JsonValueKind.True => "true",
                JsonValueKind.False => "false",
                JsonValueKind.Null => "null",
                JsonValueKind.Number => Text(value, "description") ?? plain.GetRawText(),
                _ => plain.GetRawText(),
            };
        }
        if (Text(value, "unserializableValue") is string unserializable)
        {
            return unserializable;
        }
        if (value.TryGetProperty("preview", out var preview) && preview.TryGetProperty("properties", out var properties) && properties.ValueKind == JsonValueKind.Array)
        {
            if (Text(value, "description") == "Object")
            {
                return "{" + string.Join(", ", properties.EnumerateArray().Select(property => Text(property, "name") + ": " + Text(property, "value"))) + "}";
            }
            if (Text(value, "subtype") == "array")
            {
                return SparseArray(properties);
            }
        }
        return Text(value, "description") ?? "";
    }

    // javascript.ts sparseArrayToString.
    private static string SparseArray(JsonElement properties)
    {
        var entries = new List<(int Index, string Value)>();
        foreach (var property in properties.EnumerateArray())
        {
            if (int.TryParse(Text(property, "name"), NumberStyles.None, CultureInfo.InvariantCulture, out var index))
            {
                entries.Add((index, Text(property, "value")));
            }
        }
        entries.Sort((a, b) => a.Index.CompareTo(b.Index));
        var tokens = new List<string>();
        int last = -1;
        foreach (var (index, value) in entries)
        {
            int empty = index - last - 1;
            if (empty == 1)
            {
                tokens.Add("empty");
            }
            else if (empty > 1)
            {
                tokens.Add("empty x " + empty.ToString(CultureInfo.InvariantCulture));
            }
            tokens.Add(value);
            last = index;
        }
        return "[" + string.Join(", ", tokens) + "]";
    }

    private static (string Url, int Line, int Column) TopFrame(JsonElement p)
    {
        if (p.TryGetProperty("stackTrace", out var stack) && stack.TryGetProperty("callFrames", out var frames) && frames.ValueKind == JsonValueKind.Array && frames.GetArrayLength() > 0)
        {
            var top = frames[0];
            return (Text(top, "url") ?? "", Int(top, "lineNumber"), Int(top, "columnNumber"));
        }
        return ("", 0, 0);
    }

    private static int Int(JsonElement element, string name)
        => element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number ? (int)value.GetDouble() : 0;

    private static bool IsPreflight(string method, JsonElement willBeSent)
        => method == "OPTIONS" && willBeSent.TryGetProperty("initiator", out var initiator) && Text(initiator, "type") == "preflight";

    private static JsonObject PreflightAnswer(string interceptionId, JsonElement request)
    {
        var headers = ObjectHeaders(request, "headers");
        string Header(string name) => headers.FirstOrDefault(h => string.Equals(h.Key, name, StringComparison.OrdinalIgnoreCase)).Value;
        var answer = new List<KeyValuePair<string, string>>
        {
            new KeyValuePair<string, string>("Access-Control-Allow-Origin", Header("Origin") ?? "*"),
            new KeyValuePair<string, string>("Access-Control-Allow-Methods", Header("Access-Control-Request-Method") ?? "GET, POST, OPTIONS, DELETE"),
            new KeyValuePair<string, string>("Access-Control-Allow-Credentials", "true"),
        };
        if (Header("Access-Control-Request-Headers") is string requested)
        {
            answer.Add(new KeyValuePair<string, string>("Access-Control-Allow-Headers", requested));
        }
        return new JsonObject
        {
            ["requestId"] = interceptionId,
            ["responseCode"] = 204,
            ["responsePhrase"] = BackendSupport.StatusText(204),
            ["responseHeaders"] = HeaderEntries(answer),
            ["body"] = "",
        };
    }

    private static byte[] PostData(JsonElement request)
    {
        if (request.TryGetProperty("postDataEntries", out var entries) && entries.ValueKind == JsonValueKind.Array)
        {
            var bytes = new List<byte>();
            bool any = false;
            foreach (var entry in entries.EnumerateArray())
            {
                if (Text(entry, "bytes") is string base64)
                {
                    bytes.AddRange(Convert.FromBase64String(base64));
                    any = true;
                }
            }
            if (any)
            {
                return bytes.ToArray();
            }
        }
        return Text(request, "postData") is string text ? Encoding.UTF8.GetBytes(text) : null;
    }

    /// <summary>Headers given as a JSON object; Chromium joins repeated headers with a newline.</summary>
    private static IReadOnlyList<KeyValuePair<string, string>> ObjectHeaders(JsonElement parent, string name)
    {
        var headers = new List<KeyValuePair<string, string>>();
        if (parent.ValueKind == JsonValueKind.Object && parent.TryGetProperty(name, out var h) && h.ValueKind == JsonValueKind.Object)
        {
            foreach (var header in h.EnumerateObject())
            {
                foreach (var value in (header.Value.ValueKind == JsonValueKind.String ? header.Value.GetString() : header.Value.GetRawText()).Split('\n'))
                {
                    headers.Add(new KeyValuePair<string, string>(header.Name, value));
                }
            }
        }
        return headers;
    }

    private static JsonArray HeaderEntries(IEnumerable<KeyValuePair<string, string>> headers)
    {
        var array = new JsonArray();
        foreach (var header in headers)
        {
            array.Add(new JsonObject { ["name"] = header.Key, ["value"] = header.Value });
        }
        return array;
    }

    // A set-cookie value with several cookies (joined by newlines) becomes one header per cookie.
    private static IEnumerable<KeyValuePair<string, string>> SplitSetCookie(IReadOnlyList<KeyValuePair<string, string>> headers)
    {
        foreach (var header in headers ?? Array.Empty<KeyValuePair<string, string>>())
        {
            if (string.Equals(header.Key, "set-cookie", StringComparison.OrdinalIgnoreCase))
            {
                foreach (var cookie in header.Value.Split('\n'))
                {
                    yield return new KeyValuePair<string, string>(header.Key, cookie);
                }
            }
            else
            {
                yield return header;
            }
        }
    }

    private Task SetHeadersCommand(ChromiumPageNetwork network, BackendNetworkSettings settings)
    {
        var merged = BackendSupport.MergeHeaders(settings?.ExtraHeaders, network.PageHeaders);
        var headers = new JsonObject();
        foreach (var header in merged)
        {
            headers[header.Key] = header.Value;
        }
        return network.Session.SendAsync("Network.setExtraHTTPHeaders", new JsonObject { ["headers"] = headers }, null, CancellationToken.None);
    }

    private static Task OfflineCommand(ChromiumSession session, bool offline, CancellationToken cancellationToken)
        // Latency 0 and throughput -1 remove any throttling (crNetworkManager.ts).
        => session.SendAsync("Network.emulateNetworkConditions", new JsonObject
        {
            ["offline"] = offline,
            ["latency"] = 0,
            ["downloadThroughput"] = -1,
            ["uploadThroughput"] = -1,
        }, null, cancellationToken);

    private static IEnumerable<Task> InterceptionCommands(ChromiumSession session, bool enabled, CancellationToken cancellationToken)
    {
        // While requests are paused the cache is off, so every request reaches the routes.
        yield return session.SendAsync("Network.setCacheDisabled", new JsonObject { ["cacheDisabled"] = enabled }, null, cancellationToken);
        yield return enabled
            ? session.SendAsync("Fetch.enable", new JsonObject
            {
                ["patterns"] = new JsonArray { new JsonObject { ["urlPattern"] = "*", ["requestStage"] = "Request" } },
            }, null, cancellationToken)
            : session.SendAsync("Fetch.disable", null, null, cancellationToken);
    }

    private static bool SameHeaders(IReadOnlyList<KeyValuePair<string, string>> a, IReadOnlyList<KeyValuePair<string, string>> b)
        => a.Count == b.Count && a.Zip(b).All(pair => pair.First.Key == pair.Second.Key && pair.First.Value == pair.Second.Value);

    private static async Task Ignore(Task command)
    {
        try
        {
            await command.ConfigureAwait(false);
        }
        catch (PlayTestException)
        {
            // The page went away meanwhile.
        }
    }

    // A paused request whose page or request went away meanwhile cannot be released any more: nothing to do.
    private static async Task TolerateGoneAsync(Task command)
    {
        try
        {
            await command.ConfigureAwait(false);
        }
        catch (ProtocolErrorException ex) when (ex.ProtocolMessage != null
                                                 && (ex.ProtocolMessage.Contains("Invalid InterceptionId", StringComparison.OrdinalIgnoreCase)
                                                     || ex.ProtocolMessage.Contains("not found", StringComparison.OrdinalIgnoreCase)))
        {
            // Gone.
        }
        catch (ConnectionClosedException)
        {
            // The browser went away.
        }
    }

    /// <summary>One page's network state: the pairing of Network events with Fetch pauses, statuses, its own extra headers.</summary>
    private sealed class ChromiumPageNetwork
    {
        public ChromiumPageNetwork(BackendPage page, ChromiumSession session)
        {
            Page = page;
            Session = session;
        }

        public object Gate { get; } = new object();

        public BackendPage Page { get; }

        public ChromiumSession Session { get; }

        private volatile bool intercepting;

        /// <summary>True while the page's requests are paused for the engine's routes.</summary>
        public bool Intercepting
        {
            get => intercepting;
            set
            {
                intercepting = value;
                if (value)
                {
                    EverIntercepted = true;
                }
            }
        }

        /// <summary>True once the page's requests were paused for the engine's routes (a pause can still arrive after that ended).</summary>
        public bool EverIntercepted { get; private set; }

        public IReadOnlyList<KeyValuePair<string, string>> PageHeaders { get; set; } = Array.Empty<KeyValuePair<string, string>>();

        public Dictionary<string, JsonElement> WaitingForPause { get; } = new Dictionary<string, JsonElement>(StringComparer.Ordinal);

        public Dictionary<string, JsonElement> PausedFirst { get; } = new Dictionary<string, JsonElement>(StringComparer.Ordinal);

        public HashSet<string> Reported { get; } = new HashSet<string>(StringComparer.Ordinal);

        public Dictionary<string, int> Statuses { get; } = new Dictionary<string, int>(StringComparer.Ordinal);
    }
}
