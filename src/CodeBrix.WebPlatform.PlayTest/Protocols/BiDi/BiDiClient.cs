using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Internal;

namespace CodeBrix.WebPlatform.PlayTest.Protocols.BiDi;

/// <summary>
/// The WebDriver BiDi client (Firefox): a direct WebSocket to <c>ws://HOST:PORT/session</c> with no
/// driver program (proved in phase 1). Firefox allows ONE session per browser, so one
/// client per browser process; isolation inside it is by user context. Commands are grouped by module
/// (<see cref="Session"/>, <see cref="Browser"/>, <see cref="BrowsingContext"/>); adding a module
/// means adding one small struct and one property here.
/// Events reach PlayTest only after <c>session.subscribe</c>; local handlers are attached with
/// <see cref="Subscribe"/>.
/// </summary>
internal sealed class BiDiClient : IAsyncDisposable
{
    /// <summary>Wraps a started connection (BiDi dialect).</summary>
    /// <param name="connection">The connection.</param>
    public BiDiClient(ProtocolConnection connection)
    {
        ArgumentNullException.ThrowIfNull(connection);
        Connection = connection;
    }

    /// <summary>The connection.</summary>
    public ProtocolConnection Connection { get; }

    /// <summary>The session started by <see cref="BiDiSessionModule.NewAsync"/>, or null.</summary>
    public BiDiSessionInfo SessionInfo { get; internal set; }

    /// <summary>The <c>session</c> module.</summary>
    public BiDiSessionModule Session => new BiDiSessionModule(this);

    /// <summary>The <c>browser</c> module.</summary>
    public BiDiBrowserModule Browser => new BiDiBrowserModule(this);

    /// <summary>The <c>browsingContext</c> module.</summary>
    public BiDiBrowsingContextModule BrowsingContext => new BiDiBrowsingContextModule(this);

    /// <summary>The <c>script</c> module.</summary>
    public BiDiScriptModule Script => new BiDiScriptModule(this);

    /// <summary>The <c>emulation</c> module.</summary>
    public BiDiEmulationModule Emulation => new BiDiEmulationModule(this);

    /// <summary>Connects to the BiDi endpoint (the <c>/session</c> path).</summary>
    public static async Task<BiDiClient> ConnectAsync(Uri endpoint, string label, IProtocolLogSink logSink, TimeSpan connectTimeout, CancellationToken cancellationToken)
    {
        var connection = await ProtocolConnection.ConnectAsync(endpoint, BiDiDialect.Instance, label, logSink, connectTimeout, cancellationToken).ConfigureAwait(false);
        return new BiDiClient(connection);
    }

    /// <summary>Sends a command and returns the raw result.</summary>
    public Task<JsonElement> SendAsync(string method, object parameters = null, TimeSpan? timeout = null, CancellationToken cancellationToken = default)
        => Connection.SendAsync(method, parameters, null, timeout, cancellationToken);

    /// <summary>Sends a command and returns the typed result.</summary>
    public Task<TResult> SendAsync<TResult>(string method, object parameters = null, TimeSpan? timeout = null, CancellationToken cancellationToken = default)
        => Connection.SendAsync<TResult>(method, parameters, null, timeout, cancellationToken);

    /// <summary>Attaches a local handler (the remote <c>session.subscribe</c> is separate).</summary>
    public ProtocolSubscription Subscribe(string method, Action<ProtocolEvent> handler)
        => Connection.Subscribe(method, handler, ProtocolConnection.AnySession);

    /// <summary>Creates a waiter for one event.</summary>
    public EventWaiter WaitForEvent(string method, Func<ProtocolEvent, bool> predicate = null)
        => Connection.WaitForEvent(method, predicate, ProtocolConnection.AnySession);

    /// <summary>Closes the connection.</summary>
    public ValueTask DisposeAsync() => Connection.DisposeAsync();
}

/// <summary>Typed <c>session</c> commands.</summary>
internal readonly struct BiDiSessionModule
{
    private readonly BiDiClient client;

    /// <summary>Wraps a client.</summary>
    public BiDiSessionModule(BiDiClient client)
    {
        this.client = client;
    }

    /// <summary><c>session.new</c> with <c>alwaysMatch</c> capabilities (null: none).</summary>
    public async Task<BiDiSessionInfo> NewAsync(JsonObject alwaysMatch, CancellationToken cancellationToken)
    {
        var parameters = new JsonObject { ["capabilities"] = new JsonObject { ["alwaysMatch"] = alwaysMatch ?? new JsonObject() } };
        var result = await client.SendAsync("session.new", parameters, null, cancellationToken).ConfigureAwait(false);
        var info = new BiDiSessionInfo { SessionId = result.GetProperty("sessionId").GetString() };
        if (result.TryGetProperty("capabilities", out var capabilities))
        {
            info.BrowserName = Text(capabilities, "browserName");
            info.BrowserVersion = Text(capabilities, "browserVersion");
            info.UserAgent = Text(capabilities, "userAgent");
            if (capabilities.TryGetProperty("moz:processID", out var pid) && pid.ValueKind == JsonValueKind.Number)
            {
                info.ProcessId = pid.GetInt32();
            }
        }
        client.SessionInfo = info;
        return info;
    }

    /// <summary><c>session.subscribe</c>; returns the subscription id (unsubscribe by id: the event-list form fails for scoped subscriptions).</summary>
    public async Task<string> SubscribeAsync(IReadOnlyList<string> events, IReadOnlyList<string> contexts, IReadOnlyList<string> userContexts, CancellationToken cancellationToken)
    {
        var result = await client.SendAsync("session.subscribe", new { events, contexts, userContexts }, null, cancellationToken).ConfigureAwait(false);
        return result.TryGetProperty("subscription", out var id) ? id.GetString() : null;
    }

    /// <summary><c>session.unsubscribe</c> by subscription ids.</summary>
    public Task UnsubscribeAsync(IReadOnlyList<string> subscriptions, CancellationToken cancellationToken)
        => client.SendAsync("session.unsubscribe", new { subscriptions }, null, cancellationToken);

    /// <summary><c>session.end</c>: the browser closes the WebSocket; the browser keeps running.</summary>
    public Task EndAsync(TimeSpan timeout, CancellationToken cancellationToken)
        => client.SendAsync("session.end", null, timeout, cancellationToken);

    private static string Text(JsonElement element, string name)
        => element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}

/// <summary>Typed <c>browser</c> commands.</summary>
internal readonly struct BiDiBrowserModule
{
    private readonly BiDiClient client;

    /// <summary>Wraps a client.</summary>
    public BiDiBrowserModule(BiDiClient client)
    {
        this.client = client;
    }

    /// <summary><c>browser.close</c>: the graceful way to end Firefox (it answers, closes the socket, exits).</summary>
    public Task CloseAsync(TimeSpan timeout, CancellationToken cancellationToken)
        => client.SendAsync("browser.close", null, timeout, cancellationToken);

    /// <summary><c>browser.createUserContext</c>: an isolated context (own cookies and storage).</summary>
    public async Task<string> CreateUserContextAsync(CancellationToken cancellationToken)
    {
        var result = await client.SendAsync("browser.createUserContext", null, null, cancellationToken).ConfigureAwait(false);
        return result.GetProperty("userContext").GetString();
    }

    /// <summary><c>browser.removeUserContext</c>: closes its tabs and drops its data.</summary>
    public Task RemoveUserContextAsync(string userContext, CancellationToken cancellationToken)
        => client.SendAsync("browser.removeUserContext", new { userContext }, null, cancellationToken);

    /// <summary>
    /// <c>browser.getUserContexts</c>. Firefox also lists its four built-in containers from the start;
    /// PlayTest ignores every id it did not create (seen in phase 1).
    /// </summary>
    public async Task<IReadOnlyList<string>> GetUserContextsAsync(CancellationToken cancellationToken)
    {
        var result = await client.SendAsync("browser.getUserContexts", null, null, cancellationToken).ConfigureAwait(false);
        var ids = new List<string>();
        foreach (var item in result.GetProperty("userContexts").EnumerateArray())
        {
            ids.Add(item.GetProperty("userContext").GetString());
        }
        return ids;
    }
}

/// <summary>Typed <c>browsingContext</c> commands.</summary>
internal readonly struct BiDiBrowsingContextModule
{
    /// <summary>Puts the target of a context- or user-context-scoped command into its parameters.</summary>
    internal static void Target(JsonObject parameters, string context, string userContext)
    {
        if (context != null)
        {
            if (parameters.ContainsKey("viewport"))
            {
                parameters["context"] = context;
            }
            else
            {
                parameters["contexts"] = new JsonArray { context };
            }
        }
        else
        {
            parameters["userContexts"] = new JsonArray { userContext };
        }
    }

    private readonly BiDiClient client;

    /// <summary>Wraps a client.</summary>
    public BiDiBrowsingContextModule(BiDiClient client)
    {
        this.client = client;
    }

    /// <summary>
    /// <c>browsingContext.create</c>: a new tab (or window) in a user context, opened beside
    /// <paramref name="referenceContext"/> when given; returns its id.
    /// </summary>
    public async Task<string> CreateAsync(string type, string userContext, string referenceContext, CancellationToken cancellationToken)
    {
        var result = await client.SendAsync("browsingContext.create", new { type, userContext, referenceContext }, null, cancellationToken).ConfigureAwait(false);
        return result.GetProperty("context").GetString();
    }

    /// <summary><c>browsingContext.close</c>.</summary>
    public Task CloseAsync(string context, CancellationToken cancellationToken)
        => client.SendAsync("browsingContext.close", new { context }, null, cancellationToken);

    /// <summary>
    /// <c>browsingContext.navigate</c>; with <paramref name="wait"/> "complete" the answer comes after
    /// the load event (an HTTP error status is still a successful navigation).
    /// </summary>
    public Task<BiDiNavigateResult> NavigateAsync(string context, string url, string wait, TimeSpan? timeout, CancellationToken cancellationToken)
        => client.SendAsync<BiDiNavigateResult>("browsingContext.navigate", new { context, url, wait }, timeout, cancellationToken);

    /// <summary><c>browsingContext.reload</c>; with <paramref name="wait"/> "none" the answer comes at once with the navigation id.</summary>
    public Task<BiDiNavigateResult> ReloadAsync(string context, string wait, CancellationToken cancellationToken)
        => client.SendAsync<BiDiNavigateResult>("browsingContext.reload", new { context, wait }, null, cancellationToken);

    /// <summary><c>browsingContext.traverseHistory</c>; an entry that does not exist fails with "no such history entry".</summary>
    public Task TraverseHistoryAsync(string context, int delta, CancellationToken cancellationToken)
        => client.SendAsync("browsingContext.traverseHistory", new { context, delta }, null, cancellationToken);

    /// <summary><c>browsingContext.activate</c>: makes the tab the active one.</summary>
    public Task ActivateAsync(string context, CancellationToken cancellationToken)
        => client.SendAsync("browsingContext.activate", new { context }, null, cancellationToken);

    /// <summary>
    /// <c>browsingContext.setViewport</c> at scale 1, for one tab (<paramref name="context"/>) or for every tab
    /// of a user context, present and future (<paramref name="userContext"/>).
    /// </summary>
    public Task SetViewportAsync(string context, string userContext, int width, int height, CancellationToken cancellationToken)
    {
        var parameters = new JsonObject
        {
            ["viewport"] = new JsonObject { ["width"] = width, ["height"] = height },
            ["devicePixelRatio"] = 1,
        };
        Target(parameters, context, userContext);
        return client.SendAsync("browsingContext.setViewport", parameters, null, cancellationToken);
    }

    /// <summary><c>browsingContext.getTree</c>.</summary>
    public async Task<IReadOnlyList<BiDiBrowsingContextInfo>> GetTreeAsync(string root, int? maxDepth, CancellationToken cancellationToken)
    {
        var result = await client.SendAsync("browsingContext.getTree", new { root, maxDepth }, null, cancellationToken).ConfigureAwait(false);
        return result.GetProperty("contexts").Deserialize<List<BiDiBrowsingContextInfo>>(JsonDefaults.Protocol);
    }

    /// <summary>
    /// <c>browsingContext.locateNodes</c> with a CSS selector, serialising each node with its children
    /// to <paramref name="maxDomDepth"/> levels (text nodes carry their <c>nodeValue</c>).
    /// </summary>
    public async Task<IReadOnlyList<BiDiNode>> LocateByCssAsync(string context, string selector, int? maxNodeCount, int maxDomDepth, CancellationToken cancellationToken)
    {
        var parameters = new
        {
            context,
            locator = new { type = "css", value = selector },
            maxNodeCount,
            serializationOptions = new { maxDomDepth },
        };
        var result = await client.SendAsync("browsingContext.locateNodes", parameters, null, cancellationToken).ConfigureAwait(false);
        return result.GetProperty("nodes").Deserialize<List<BiDiNode>>(JsonDefaults.Protocol);
    }
}

/// <summary>
/// Typed <c>script</c> commands. These pass the DEVELOPER's own script text through unchanged (plan 5.4):
/// the library never builds script; its own page functions come only from the approved catalogue.
/// </summary>
internal readonly struct BiDiScriptModule
{
    private readonly BiDiClient client;

    /// <summary>Wraps a client.</summary>
    public BiDiScriptModule(BiDiClient client)
    {
        this.client = client;
    }

    /// <summary><c>script.evaluate</c> in a tab's page realm, awaiting promises, with a user activation, owning nothing.</summary>
    public Task<JsonElement> EvaluateAsync(string context, string expression, CancellationToken cancellationToken)
        => client.SendAsync("script.evaluate", new JsonObject
        {
            ["expression"] = expression,
            ["target"] = new JsonObject { ["context"] = context },
            ["awaitPromise"] = true,
            ["resultOwnership"] = "none",
            ["userActivation"] = true,
            ["serializationOptions"] = new JsonObject { ["maxDomDepth"] = 0, ["includeShadowTree"] = "none" },
        }, System.Threading.Timeout.InfiniteTimeSpan, cancellationToken);

    /// <summary><c>script.callFunction</c> of a function text in a tab's page realm (no <c>this</c>), awaiting promises.</summary>
    public Task<JsonElement> CallFunctionAsync(string context, string functionDeclaration, JsonNode argument, CancellationToken cancellationToken)
    {
        var arguments = new JsonArray();
        if (argument != null)
        {
            arguments.Add(argument);
        }
        return client.SendAsync("script.callFunction", new JsonObject
        {
            ["functionDeclaration"] = functionDeclaration,
            ["target"] = new JsonObject { ["context"] = context },
            ["arguments"] = arguments,
            ["awaitPromise"] = true,
            ["resultOwnership"] = "none",
            ["userActivation"] = true,
            ["serializationOptions"] = new JsonObject { ["maxDomDepth"] = 0, ["includeShadowTree"] = "none" },
        }, System.Threading.Timeout.InfiniteTimeSpan, cancellationToken);
    }
}

/// <summary>Typed <c>emulation</c> commands, each for one tab or for a whole user context (present and future tabs).</summary>
internal readonly struct BiDiEmulationModule
{
    private readonly BiDiClient client;

    /// <summary>Wraps a client.</summary>
    public BiDiEmulationModule(BiDiClient client)
    {
        this.client = client;
    }

    /// <summary><c>emulation.setScreenSettingsOverride</c>: what <c>screen.width</c> / <c>screen.height</c> report.</summary>
    public Task SetScreenSettingsAsync(string context, string userContext, int width, int height, CancellationToken cancellationToken)
        => Send("emulation.setScreenSettingsOverride", "screenArea", new JsonObject { ["width"] = width, ["height"] = height }, context, userContext, cancellationToken);

    /// <summary><c>emulation.setScreenOrientationOverride</c> on a naturally landscape screen.</summary>
    public Task SetScreenOrientationAsync(string context, string userContext, bool portrait, CancellationToken cancellationToken)
        => Send("emulation.setScreenOrientationOverride", "screenOrientation",
            new JsonObject { ["natural"] = "landscape", ["type"] = portrait ? "portrait-primary" : "landscape-primary" }, context, userContext, cancellationToken);

    /// <summary>
    /// <c>emulation.setMediaFeaturesOverride</c> with <c>prefers-color-scheme</c> only (the one feature Firefox
    /// supports); null removes the override. Set it on the USER context for new tabs to follow it.
    /// </summary>
    public Task SetColorSchemeAsync(string context, string userContext, string colorScheme, CancellationToken cancellationToken)
        => Send("emulation.setMediaFeaturesOverride", "features",
            colorScheme == null ? null : new JsonObject { ["prefers-color-scheme"] = colorScheme }, context, userContext, cancellationToken);

    private Task Send(string method, string key, JsonNode value, string context, string userContext, CancellationToken cancellationToken)
    {
        var parameters = new JsonObject { [key] = value };
        BiDiBrowsingContextModule.Target(parameters, context, userContext);
        return client.SendAsync(method, parameters, null, cancellationToken);
    }
}
