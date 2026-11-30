using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Browsers;
using CodeBrix.WebPlatform.PlayTest.Emulation;

namespace CodeBrix.WebPlatform.PlayTest.Protocols.BiDi;

/// <summary>
/// <see cref="IBrowserBackend"/> for Firefox over WebDriver BiDi: one session per browser process,
/// isolation by user context, pages as top-level browsing contexts (proved in phase 1).
/// </summary>
internal sealed partial class BiDiBackend : IBrowserBackend
{
    private const string Xhtml = "http://www.w3.org/1999/xhtml";
    private readonly ConcurrentDictionary<string, BackendPage> pages = new ConcurrentDictionary<string, BackendPage>(StringComparer.Ordinal);
    private readonly List<ProtocolSubscription> subscriptions = new List<ProtocolSubscription>();
    private readonly ConcurrentDictionary<string, BackendContext> contexts = new ConcurrentDictionary<string, BackendContext>(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, int> pendingCreates = new ConcurrentDictionary<string, int>(StringComparer.Ordinal);
    private BiDiClient client;

    private BiDiBackend(BrowserProcess process)
    {
        Process = process;
        Capabilities = new BrowserCapabilities(process.Browser);
    }

    /// <inheritdoc/>
    public Browser Browser => Process.Browser;

    /// <inheritdoc/>
    public BrowserInstallation Installation => Process.Installation;

    /// <inheritdoc/>
    public string ProductVersion { get; private set; }

    /// <inheritdoc/>
    public string UserAgent { get; private set; }

    /// <inheritdoc/>
    public BrowserCapabilities Capabilities { get; }

    /// <inheritdoc/>
    public BrowserProcess Process { get; }

    /// <inheritdoc/>
    public bool IsConnected => client != null && !client.Connection.IsClosed;

    /// <inheritdoc/>
    public Task<string> ConnectionClosed => client?.Connection.Closed ?? Task.FromResult("not connected");

    /// <summary>The protocol client (for the engine's later modules and for tests).</summary>
    internal BiDiClient Client => client;

    /// <summary>Starts Firefox, connects to <c>/session</c>, and opens the session.</summary>
    /// <param name="installation">Firefox.</param>
    /// <param name="options">The launch options.</param>
    /// <param name="cancellationToken">Cancels the launch.</param>
    /// <returns>The ready back end.</returns>
    public static async Task<BiDiBackend> LaunchAsync(BrowserInstallation installation, BrowserLaunchOptions options, CancellationToken cancellationToken)
    {
        var process = await BrowserProcess.StartAsync(installation, options, cancellationToken).ConfigureAwait(false);
        var backend = new BiDiBackend(process);
        try
        {
            await backend.ConnectAsync(options ?? new BrowserLaunchOptions(), cancellationToken).ConfigureAwait(false);
            return backend;
        }
        catch (Exception ex)
        {
            await backend.CloseAsync().ConfigureAwait(false);
            if (ex is OperationCanceledException && cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            throw new PlayTestException(process.FailureMessage("started, but PlayTest could not take control of it: " + ex.Message), ex);
        }
    }

    /// <inheritdoc/>
    public async Task<BackendContext> CreateContextAsync(CancellationToken cancellationToken)
    {
        var context = new BackendContext(await Connected().Browser.CreateUserContextAsync(cancellationToken).ConfigureAwait(false));
        contexts[context.Id] = context;
        // Request and response bodies of the context's pages are kept for IRequest.PostData and IResponse.BodyAsync.
        await AddDataCollectorAsync(context.Id, cancellationToken).ConfigureAwait(false);
        return context;
    }

    /// <inheritdoc/>
    public async Task CloseContextAsync(BackendContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.IsClosed)
        {
            return;
        }
        await Connected().Browser.RemoveUserContextAsync(context.Id, cancellationToken).ConfigureAwait(false);
        context.IsClosed = true;
        contexts.TryRemove(context.Id, out _);
        permissionGrants.TryRemove(context.Id, out _);
        contextNetwork.TryRemove(context.Id, out _);
        foreach (var page in pages.Values)
        {
            if (ReferenceEquals(page.Context, context))
            {
                page.IsClosed = true;
                pages.TryRemove(page.Id, out _);
                ForgetPageNetwork(page.Id);
            }
        }
    }

    /// <inheritdoc/>
    public async Task<BackendPage> CreatePageAsync(BackendContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        // Every page is a WINDOW of its own (phase 5; it was a tab beside Firefox's first tab): tabs of one window hide
        // each other, so with tests in parallel one test's new tab or BringToFrontAsync made another test's page
        // "hidden" (document.visibilityState). A window's tabs are only its own page and the popups that page opens.
        // DiscardedBrowsingContextError, seen when a tab was created while another context's tabs were closing, is
        // still retried.
        string id = null;
        // While this create is on its way, a new tab of the user context that has no opener is this one, not a page
        // the browser opened by itself; the count drops only after the creation event has been handled.
        pendingCreates.AddOrUpdate(context.Id, 1, (_, n) => n + 1);
        try
        {
            for (int attempt = 1; id == null; attempt++)
            {
                try
                {
                    id = await Connected().BrowsingContext.CreateAsync("window", context.Id, null, cancellationToken).ConfigureAwait(false);
                }
                catch (ProtocolErrorException ex) when (attempt < 3 && ex.ProtocolMessage != null
                                                         && ex.ProtocolMessage.Contains("DiscardedBrowsingContextError", StringComparison.Ordinal))
                {
                    await Task.Delay(50 * attempt, cancellationToken).ConfigureAwait(false);
                }
            }
            await FlushEventsAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            pendingCreates.AddOrUpdate(context.Id, 0, (_, n) => Math.Max(0, n - 1));
        }
        // A top-level browsing context is its own main frame. The idle stage is computed from the network events.
        return pages.GetOrAdd(id, _ => new BackendPage(context, id, id, null, new PageLifecycle(computesNetworkIdle: true)));
    }

    /// <inheritdoc/>
    public async Task ClosePageAsync(BackendPage page, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(page);
        if (page.IsClosed)
        {
            return;
        }
        await Connected().BrowsingContext.CloseAsync(page.Id, cancellationToken).ConfigureAwait(false);
        page.IsClosed = true;
        pages.TryRemove(page.Id, out _);
        ForgetPageNetwork(page.Id);
    }

    /// <inheritdoc/>
    public async Task<BackendNavigation> NavigateAsync(BackendPage page, string url, TimeSpan timeout, CancellationToken cancellationToken)
    {
        EnsureOpen(page);
        try
        {
            // wait "complete": the answer comes after the load event (proved; an HTTP error status still succeeds).
            var result = await Connected().BrowsingContext.NavigateAsync(page.Id, url, "complete", timeout, cancellationToken).ConfigureAwait(false);
            return new BackendNavigation(result.Url ?? url, result.Navigation);
        }
        catch (ProtocolErrorException ex)
        {
            throw new PlayTestException("Navigating to " + url + " failed in " + Process.Label + ": " + ex.ProtocolMessage + " (" + ex.Code + ").", ex);
        }
    }

    /// <inheritdoc/>
    public Task FlushEventsAsync(CancellationToken cancellationToken)
        => client == null ? Task.CompletedTask : client.Connection.FlushEventsAsync(cancellationToken);

    /// <inheritdoc/>
    public Task ApplyContextEmulationAsync(BackendContext context, EmulationSettings settings, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        // Per user context: tabs created in it afterwards follow (proved in phase 1; a tab-scoped override does not).
        return ApplyEmulationAsync(null, context.Id, settings, cancellationToken);
    }

    /// <inheritdoc/>
    public Task ApplyPageEmulationAsync(BackendPage page, EmulationSettings settings, CancellationToken cancellationToken)
    {
        EnsureOpen(page);
        return ApplyEmulationAsync(page.Id, null, settings, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<BackendNavigationStart> StartNavigationAsync(BackendPage page, string url, string referer, CancellationToken cancellationToken)
    {
        EnsureOpen(page);
        if (referer != null)
        {
            return await WithRefererAsync(page, referer, () => StartNavigationCoreAsync(page, url, cancellationToken), start => start?.NavigationId, cancellationToken).ConfigureAwait(false);
        }
        return await StartNavigationCoreAsync(page, url, cancellationToken).ConfigureAwait(false);
    }

    private async Task<BackendNavigationStart> StartNavigationCoreAsync(BackendPage page, string url, CancellationToken cancellationToken)
    {
        bool fragmentOnly = IsFragmentChange(page.Lifecycle.Url, url);
        long responsesBefore = page.Lifecycle.ResponseCount;
        try
        {
            // wait "none": the answer comes as the navigation starts; the stages come as events.
            var result = await Connected().BrowsingContext.NavigateAsync(page.Id, url, "none", null, cancellationToken).ConfigureAwait(false);
            if (fragmentOnly || string.IsNullOrEmpty(result.Navigation))
            {
                return BackendNavigationStart.SameDocument;
            }
            return BackendNavigationStart.NewDocument(result.Navigation);
        }
        catch (ProtocolErrorException ex) when (ex.ProtocolMessage != null && ex.ProtocolMessage.Contains("NS_ERROR_NET_ERROR_RESPONSE", StringComparison.Ordinal))
        {
            // Firefox ends a navigation whose HTTP error response it will not display (for example a 404 with a JSON
            // body) with this error, AFTER the response arrived: a completed navigation, its status in the network
            // events (which come before the error reply).
            var navigation = await WaitForResponseAfterAsync(page, responsesBefore, url, cancellationToken).ConfigureAwait(false);
            if (navigation != null)
            {
                page.Lifecycle.SetUrl(url, sameDocument: false);
                return BackendNavigationStart.Finished(navigation);
            }
            throw new PlayTestException(ex.ProtocolMessage + " at " + url, ex);
        }
        catch (ProtocolErrorException ex)
        {
            throw new PlayTestException(ex.ProtocolMessage + " at " + url, ex);
        }
    }

    private async Task<string> WaitForResponseAfterAsync(BackendPage page, long responsesBefore, string url, CancellationToken cancellationToken)
    {
        var limit = DateTime.UtcNow + TimeSpan.FromSeconds(5);
        while (DateTime.UtcNow < limit)
        {
            var changed = page.Lifecycle.WhenChanged();
            await FlushEventsAsync(cancellationToken).ConfigureAwait(false);
            if (page.Lifecycle.ResponseCount > responsesBefore)
            {
                var navigation = page.Lifecycle.LatestResponseNavigation;
                var response = page.Lifecycle.ResponseFor(navigation);
                if (response != null && string.Equals(response.Url, url, StringComparison.Ordinal))
                {
                    return navigation;
                }
            }
            await Task.WhenAny(changed, Task.Delay(50, cancellationToken)).ConfigureAwait(false);
        }
        return null;
    }

    /// <inheritdoc/>
    public async Task<BackendNavigationStart> StartReloadAsync(BackendPage page, CancellationToken cancellationToken)
    {
        EnsureOpen(page);
        var result = await Connected().BrowsingContext.ReloadAsync(page.Id, "none", cancellationToken).ConfigureAwait(false);
        if (string.IsNullOrEmpty(result.Navigation))
        {
            return BackendNavigationStart.Unidentified(page.Lifecycle.Snapshot(), null);
        }
        return BackendNavigationStart.NewDocument(result.Navigation);
    }

    /// <inheritdoc/>
    public async Task<BackendNavigationStart> StartHistoryNavigationAsync(BackendPage page, int delta, CancellationToken cancellationToken)
    {
        EnsureOpen(page);
        await FlushEventsAsync(cancellationToken).ConfigureAwait(false);
        var before = page.Lifecycle.Snapshot();
        try
        {
            await Connected().BrowsingContext.TraverseHistoryAsync(page.Id, delta, cancellationToken).ConfigureAwait(false);
        }
        catch (ProtocolErrorException ex) when (string.Equals(ex.Code, "no such history entry", StringComparison.Ordinal))
        {
            return null;
        }
        return BackendNavigationStart.Unidentified(before, null);
    }

    /// <inheritdoc/>
    public Task BringToFrontAsync(BackendPage page, CancellationToken cancellationToken)
    {
        EnsureOpen(page);
        return Connected().BrowsingContext.ActivateAsync(page.Id, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<BackendEvaluation> EvaluateAsync(BackendPage page, string expression, JsonElement? argument, CancellationToken cancellationToken)
    {
        // The developer's own script, passed through (plan 5.4). Evaluating a function expression only creates the
        // function (resultOwnership none: no handle); it is then called from its own text with the argument.
        EnsureOpen(page);
        var connected = Connected();
        var evaluated = await connected.Script.EvaluateAsync(page.Id, expression, cancellationToken).ConfigureAwait(false);
        if (IsException(evaluated, out var error))
        {
            return new BackendEvaluation { PageError = error };
        }
        var value = evaluated.GetProperty("result");
        if (RemoteValues.TypeOf(value) == "function")
        {
            var called = await connected.Script.CallFunctionAsync(page.Id, expression.Trim(), argument == null ? null : RemoteValues.ToLocalValue(argument.Value), cancellationToken).ConfigureAwait(false);
            if (IsException(called, out error))
            {
                return new BackendEvaluation { PageError = error };
            }
            value = called.GetProperty("result");
        }
        return new BackendEvaluation { RemoteValue = value.Clone() };
    }

    /// <inheritdoc/>
    public async Task<string> GetTitleAsync(BackendPage page, CancellationToken cancellationToken)
    {
        // document.title for an HTML document, through the protocol only: the CSS locator finds the <title>
        // elements; the node serialisation (one level deep) carries their text nodes. BiDi's getTree has no title.
        EnsureOpen(page);
        var nodes = await Connected().BrowsingContext.LocateByCssAsync(page.Id, "title", null, 1, cancellationToken).ConfigureAwait(false);
        foreach (var node in nodes)
        {
            var value = node.Value;
            if (value == null || !string.Equals(value.NamespaceUri, Xhtml, StringComparison.Ordinal))
            {
                continue;
            }
            var text = new StringBuilder();
            if (value.Children != null)
            {
                foreach (var child in value.Children)
                {
                    if (child.Value != null && child.Value.NodeType == 3)
                    {
                        text.Append(child.Value.NodeValue);
                    }
                }
            }
            return BackendSupport.NormalizeTitle(text.ToString());
        }
        return "";
    }

    /// <inheritdoc/>
    public async Task<BrowserTeardownReport> CloseAsync()
    {
        var current = client;
        Func<TimeSpan, Task> graceful = null;
        if (current != null)
        {
            graceful = async timeout =>
            {
                if (!current.Connection.IsClosed)
                {
                    // browser.close answers, closes the socket and exits (code 0); no session.end needed first.
                    await current.Browser.CloseAsync(timeout, CancellationToken.None).ConfigureAwait(false);
                }
            };
        }
        try
        {
            return await Process.TeardownAsync(graceful).ConfigureAwait(false);
        }
        finally
        {
            foreach (var subscription in subscriptions)
            {
                subscription.Dispose();
            }
            foreach (var page in pages.Values)
            {
                page.Lifecycle.Close();
            }
            if (current != null)
            {
                await current.DisposeAsync().ConfigureAwait(false);
            }
        }
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync() => await CloseAsync().ConfigureAwait(false);

    private async Task ConnectAsync(BrowserLaunchOptions options, CancellationToken cancellationToken)
    {
        client = await BackendSupport.ConnectWithRetryAsync(
            Process,
            (limit, token) => BiDiClient.ConnectAsync(Process.Endpoint, Process.Label, options.ProtocolLog, limit, token),
            cancellationToken).ConfigureAwait(false);
        client.Connection.CloseReasonResolver = BackendSupport.CloseReasonResolver(Process);
        Process.UnexpectedExit = (p, code) => client.Connection.Abort(BackendSupport.CrashReason(p, code));
        if (Process.HasExited)
        {
            client.Connection.Abort(BackendSupport.CrashReason(Process, Process.Exited.Result));
        }

        var capabilities = new JsonObject
        {
            ["acceptInsecureCerts"] = true,
            // Prompts are left open for the engine to handle (phase 5); nothing is accepted behind its back.
            ["unhandledPromptBehavior"] = new JsonObject { ["default"] = "ignore" },
        };
        var info = await client.Session.NewAsync(capabilities, cancellationToken).ConfigureAwait(false);
        ProductVersion = info.BrowserVersion;
        UserAgent = info.UserAgent;

        subscriptions.Add(client.Subscribe("browsingContext.contextCreated", OnContextCreated));
        subscriptions.Add(client.Subscribe("browsingContext.contextDestroyed", e =>
        {
            if (e.Params.TryGetProperty("context", out var id) && pages.TryRemove(id.GetString(), out var page))
            {
                page.IsClosed = true;
                ForgetPageNetwork(page.Id);
            }
        }));
        subscriptions.Add(client.Subscribe("browsingContext.navigationCommitted", e => Lifecycle(e)?.Commit(Text(e.Params, "navigation"), Text(e.Params, "url"))));
        subscriptions.Add(client.Subscribe("browsingContext.domContentLoaded", e => Lifecycle(e)?.Reach(Text(e.Params, "navigation"), DocumentState.DomContentLoaded)));
        subscriptions.Add(client.Subscribe("browsingContext.load", e => Lifecycle(e)?.Reach(Text(e.Params, "navigation"), DocumentState.Load)));
        subscriptions.Add(client.Subscribe("browsingContext.fragmentNavigated", e => Lifecycle(e)?.SetUrl(Text(e.Params, "url"), sameDocument: true)));
        subscriptions.Add(client.Subscribe("browsingContext.historyUpdated", e => Lifecycle(e)?.SetUrl(Text(e.Params, "url"), sameDocument: true)));
        subscriptions.Add(client.Subscribe("browsingContext.navigationFailed", e =>
            Lifecycle(e)?.RecordFailure(Text(e.Params, "navigation"), "the navigation to " + Text(e.Params, "url") + " failed")));
        subscriptions.Add(client.Subscribe("network.beforeRequestSent", e => Lifecycle(e)?.RequestStarted(RequestId(e.Params))));
        subscriptions.Add(client.Subscribe("network.responseStarted", e => RecordNavigationResponse(e)));
        subscriptions.Add(client.Subscribe("network.responseCompleted", e =>
        {
            RecordNavigationResponse(e);
            Lifecycle(e)?.RequestEnded(RequestId(e.Params));
        }));
        subscriptions.Add(client.Subscribe("network.fetchError", e => Lifecycle(e)?.RequestEnded(RequestId(e.Params))));
        SubscribeSurroundings();
        SubscribeNetwork();
        _ = client.Connection.Closed.ContinueWith(_ =>
        {
            foreach (var page in pages.Values)
            {
                page.Lifecycle.Close();
            }
        }, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        await client.Session.SubscribeAsync(new[]
        {
            "browsingContext.contextCreated", "browsingContext.contextDestroyed",
            "browsingContext.navigationCommitted", "browsingContext.navigationFailed",
            "browsingContext.domContentLoaded", "browsingContext.load",
            "browsingContext.fragmentNavigated", "browsingContext.historyUpdated",
            "network.beforeRequestSent", "network.responseStarted", "network.responseCompleted", "network.fetchError",
            "browsingContext.navigationStarted", "browsingContext.userPromptOpened", "browsingContext.userPromptClosed",
            "browsingContext.downloadWillBegin", "browsingContext.downloadEnd", "input.fileDialogOpened",
            "log.entryAdded",
        }, null, null, cancellationToken).ConfigureAwait(false);
    }

    private PageLifecycle Lifecycle(ProtocolEvent protocolEvent)
    {
        var id = Text(protocolEvent.Params, "context");
        return id != null && pages.TryGetValue(id, out var page) ? page.Lifecycle : null;
    }

    private void RecordNavigationResponse(ProtocolEvent protocolEvent)
    {
        var p = protocolEvent.Params;
        var navigation = Text(p, "navigation");
        var lifecycle = Lifecycle(protocolEvent);
        // Only the navigation's own document request carries the navigation id.
        if (navigation == null || lifecycle == null || !p.TryGetProperty("response", out var response))
        {
            return;
        }
        var headers = new List<KeyValuePair<string, string>>();
        if (response.TryGetProperty("headers", out var list) && list.ValueKind == JsonValueKind.Array)
        {
            foreach (var header in list.EnumerateArray())
            {
                var name = Text(header, "name");
                if (name != null && header.TryGetProperty("value", out var value))
                {
                    headers.Add(new KeyValuePair<string, string>(name, Text(value, "value") ?? ""));
                }
            }
        }
        int status = response.TryGetProperty("status", out var s) && s.ValueKind == JsonValueKind.Number ? (int)s.GetDouble() : 0;
        lifecycle.RecordResponse(navigation, DocumentResponse(lifecycle, new BackendResponse(Text(response, "url"), status, Text(response, "statusText"), headers)));
    }

    /// <summary>
    /// The response of a navigation's document as the page got it. Firefox reports the server's 304 to its own
    /// revalidation of the document (a reload); the document shown is the stored response, which is what the navigation
    /// answers with (as Chrome and Edge report it, and as the Fetch standard defines the response): its status and status
    /// text, its headers updated by the 304's. Without a stored response of that address in this page, as reported.
    /// </summary>
    /// <param name="lifecycle">The page's lifecycle (its recorded navigation responses).</param>
    /// <param name="reported">The response as the protocol reported it.</param>
    /// <returns>The response.</returns>
    internal static BackendResponse DocumentResponse(PageLifecycle lifecycle, BackendResponse reported)
    {
        if (reported.Status != 304 || lifecycle == null)
        {
            return reported;
        }
        var stored = lifecycle.StoredResponseFor(reported.Url);
        if (stored == null)
        {
            return reported;
        }
        var merged = stored.Headers.Where(h => !reported.Headers.Any(n => string.Equals(n.Key, h.Key, StringComparison.OrdinalIgnoreCase)))
            .Concat(reported.Headers).ToList();
        return new BackendResponse(reported.Url, stored.Status, stored.StatusText, merged);
    }

    private static string RequestId(JsonElement parameters)
        => parameters.TryGetProperty("request", out var request) ? Text(request, "request") ?? "" : "";

    private static string Text(JsonElement element, string name)
        => element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static bool IsFragmentChange(string current, string target)
    {
        if (!Uri.TryCreate(current, UriKind.Absolute, out var from) || !Uri.TryCreate(target, UriKind.Absolute, out var to))
        {
            return false;
        }
        return !string.IsNullOrEmpty(to.Fragment)
               && string.Equals(from.GetLeftPart(UriPartial.Query), to.GetLeftPart(UriPartial.Query), StringComparison.Ordinal);
    }

    private static bool IsException(JsonElement result, out string message)
    {
        message = null;
        if (Text(result, "type") != "exception" || !result.TryGetProperty("exceptionDetails", out var details))
        {
            return false;
        }
        var text = Text(details, "text") ?? "The script failed.";
        var frames = new List<string>();
        if (details.TryGetProperty("stackTrace", out var stack) && stack.TryGetProperty("callFrames", out var callFrames) && callFrames.ValueKind == JsonValueKind.Array)
        {
            foreach (var frame in callFrames.EnumerateArray())
            {
                var function = Text(frame, "functionName");
                var location = (Text(frame, "url") ?? "") + ":" + Number(frame, "lineNumber") + ":" + Number(frame, "columnNumber");
                frames.Add("    at " + (string.IsNullOrEmpty(function) ? location : function + " (" + location + ")"));
            }
        }
        message = RemoteValues.ErrorMessage(text, frames.ToArray());
        return true;
    }

    private static string Number(JsonElement element, string name)
        => element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number ? value.GetRawText() : "0";

    private async Task ApplyEmulationAsync(string context, string userContext, EmulationSettings settings, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var connected = Connected();
        await connected.BrowsingContext.SetViewportAsync(context, userContext, settings.ViewportWidth, settings.ViewportHeight, cancellationToken).ConfigureAwait(false);
        await connected.Emulation.SetScreenSettingsAsync(context, userContext, settings.ViewportWidth, settings.ViewportHeight, cancellationToken).ConfigureAwait(false);
        await connected.Emulation.SetScreenOrientationAsync(context, userContext, settings.IsPortrait, cancellationToken).ConfigureAwait(false);
        string scheme = settings.Scheme switch
        {
            ColorScheme.Light => "light",
            ColorScheme.Dark => "dark",
            _ => null,
        };
        if (settings.Scheme == ColorScheme.NoPreference)
        {
            Capabilities.Require(Capability.ColorSchemeNoPreference);
        }
        await connected.Emulation.SetColorSchemeAsync(context, userContext, scheme, cancellationToken).ConfigureAwait(false);
        await ApplyLocaleAndTimeZoneAsync(context, userContext, settings, cancellationToken).ConfigureAwait(false);
    }

    private BiDiClient Connected()
    {
        if (client == null)
        {
            throw new PlayTestException(Process.Label + " is not connected.");
        }
        return client;
    }

    private static void EnsureOpen(BackendPage page)
    {
        ArgumentNullException.ThrowIfNull(page);
        if (page.IsClosed)
        {
            throw new PlayTestException("The page has been closed.");
        }
    }
}
