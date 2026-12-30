using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Browsers;
using CodeBrix.WebPlatform.PlayTest.Emulation;

namespace CodeBrix.WebPlatform.PlayTest.Protocols.Chromium;

/// <summary>
/// <see cref="IBrowserBackend"/> for Chrome and Edge over the Chromium DevTools protocol. Every page
/// target is auto-attached paused (browser-level <c>Target.setAutoAttach</c>, flat sessions), set up
/// (Page domain, lifecycle events) and only then resumed, so a page, ours or a popup, never runs
/// ahead of PlayTest's event listeners.
/// </summary>
internal sealed partial class ChromiumBackend : IBrowserBackend
{
    private readonly ConcurrentDictionary<string, Task> pageSetups = new ConcurrentDictionary<string, Task>(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, BackendPage> pages = new ConcurrentDictionary<string, BackendPage>(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, PageLifecycle> lifecycles = new ConcurrentDictionary<string, PageLifecycle>(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, List<ProtocolSubscription>> pageSubscriptions = new ConcurrentDictionary<string, List<ProtocolSubscription>>(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, EmulationSettings> contextEmulation = new ConcurrentDictionary<string, EmulationSettings>(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, BackendContext> contexts = new ConcurrentDictionary<string, BackendContext>(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, int> pendingCreates = new ConcurrentDictionary<string, int>(StringComparer.Ordinal);
    private readonly List<ProtocolSubscription> browserSubscriptions = new List<ProtocolSubscription>();
    private ChromiumClient client;

    private ChromiumBackend(BrowserProcess process)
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

    /// <summary>The protocol client (for the engine's later domains and for tests).</summary>
    internal ChromiumClient Client => client;

    /// <summary>Starts the browser, connects, and turns on target tracking.</summary>
    /// <param name="installation">Chrome or Edge.</param>
    /// <param name="options">The launch options.</param>
    /// <param name="cancellationToken">Cancels the launch.</param>
    /// <returns>The ready back end.</returns>
    public static async Task<ChromiumBackend> LaunchAsync(BrowserInstallation installation, BrowserLaunchOptions options, CancellationToken cancellationToken)
    {
        var process = await BrowserProcess.StartAsync(installation, options, cancellationToken).ConfigureAwait(false);
        var backend = new ChromiumBackend(process);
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
        // disposeOnDetach: the context goes with the connection, so a lost connection leaves no context behind.
        var id = await BrowserLevel().Target.CreateBrowserContextAsync(disposeOnDetach: true, cancellationToken).ConfigureAwait(false);
        var context = new BackendContext(id);
        contexts[id] = context;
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
        await BrowserLevel().Target.DisposeBrowserContextAsync(context.Id, cancellationToken).ConfigureAwait(false);
        context.IsClosed = true;
        contextEmulation.TryRemove(context.Id, out _);
        contextNetwork.TryRemove(context.Id, out _);
        contexts.TryRemove(context.Id, out _);
        downloadFolders.TryRemove(context.Id, out _);
        foreach (var page in pages.Values)
        {
            if (ReferenceEquals(page.Context, context))
            {
                page.IsClosed = true;
                pages.TryRemove(page.Id, out _);
                pageNetworks.TryRemove(page.Id, out _);
                audio.TryRemove(page.Id, out _);
                client.Forget(page.Id);
            }
        }
    }

    /// <inheritdoc/>
    public async Task<BackendPage> CreatePageAsync(BackendContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        // While this create is on its way, a new page of the context that has no opener is this one (the attach event
        // can come before the reply), not a page the browser opened by itself.
        pendingCreates.AddOrUpdate(context.Id, 1, (_, n) => n + 1);
        string targetId;
        ChromiumSession session;
        try
        {
            targetId = await BrowserLevel().Target.CreateTargetAsync("about:blank", context.Id, cancellationToken).ConfigureAwait(false);
            session = await client.WaitForSessionAsync(targetId, client.Connection.CommandTimeout, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            pendingCreates.AddOrUpdate(context.Id, 0, (_, n) => Math.Max(0, n - 1));
        }
        if (pageSetups.TryGetValue(targetId, out var setup))
        {
            await setup.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        // For a page target, the main frame id is the target id.
        return pages.GetOrAdd(targetId, _ => new BackendPage(context, targetId, targetId, session.SessionId, lifecycles.GetOrAdd(targetId, _ => new PageLifecycle(computesNetworkIdle: false, reportsFirstPaint: true))));
    }

    /// <inheritdoc/>
    public async Task ClosePageAsync(BackendPage page, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(page);
        if (page.IsClosed)
        {
            return;
        }
        await BrowserLevel().Target.CloseTargetAsync(page.Id, cancellationToken).ConfigureAwait(false);
        page.IsClosed = true;
        pages.TryRemove(page.Id, out _);
        pageSetups.TryRemove(page.Id, out _);
        audio.TryRemove(page.Id, out _);
        client.Forget(page.Id);
    }

    /// <inheritdoc/>
    public async Task<BackendNavigation> NavigateAsync(BackendPage page, string url, TimeSpan timeout, CancellationToken cancellationToken)
    {
        var session = SessionOf(page);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        // Listen BEFORE navigating: the load event can arrive right behind the navigate reply.
        var loads = new ConcurrentQueue<string>();
        using var signal = new SemaphoreSlim(0);
        using var subscription = session.Subscribe("Page.lifecycleEvent", e =>
        {
            var p = e.Params;
            if (p.TryGetProperty("name", out var name) && name.GetString() == "load"
                && p.TryGetProperty("frameId", out var frame) && frame.GetString() == page.MainFrameId)
            {
                loads.Enqueue(p.TryGetProperty("loaderId", out var loader) ? loader.GetString() : null);
                signal.Release();
            }
        });

        var result = await session.Page.NavigateAsync(url, timeout, cancellationToken).ConfigureAwait(false);
        if (!string.IsNullOrEmpty(result.ErrorText))
        {
            // Phase 3 note: net::ERR_HTTP_RESPONSE_CODE_FAILURE (an empty-body error status) is a completed
            // navigation for GotoAsync, with the status read from Network.responseReceived.
            throw new PlayTestException("Navigating to " + url + " failed in " + Process.Label + ": " + result.ErrorText + ".");
        }
        if (string.IsNullOrEmpty(result.LoaderId))
        {
            return new BackendNavigation(url, null);
        }
        while (true)
        {
            while (loads.TryDequeue(out var loaderId))
            {
                if (string.Equals(loaderId, result.LoaderId, StringComparison.Ordinal))
                {
                    return new BackendNavigation(url, result.LoaderId);
                }
            }
            var left = timeout - clock.Elapsed;
            if (left <= TimeSpan.Zero)
            {
                throw new PlayTestException("Navigating to " + url + " in " + Process.Label + ": the page did not finish loading within "
                                            + ((long)timeout.TotalMilliseconds).ToString(CultureInfo.InvariantCulture) + " ms.");
            }
            var waitForLoad = signal.WaitAsync(left, cancellationToken);
            var finished = await Task.WhenAny(waitForLoad, client.Connection.Closed).ConfigureAwait(false);
            if (finished != waitForLoad)
            {
                throw new ConnectionClosedException("The connection to " + client.Connection.Label + " was closed while waiting for " + url + " to load: " + client.Connection.CloseReason);
            }
            await waitForLoad.ConfigureAwait(false);
        }
    }

    /// <inheritdoc/>
    public Task FlushEventsAsync(CancellationToken cancellationToken)
        => client == null ? Task.CompletedTask : client.Connection.FlushEventsAsync(cancellationToken);

    /// <inheritdoc/>
    public Task ApplyContextEmulationAsync(BackendContext context, EmulationSettings settings, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(settings);
        // Applied by SetUpPageAsync to every page of the context while it is still paused.
        contextEmulation[context.Id] = settings;
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task ApplyPageEmulationAsync(BackendPage page, EmulationSettings settings, CancellationToken cancellationToken)
    {
        var session = SessionOf(page);
        pageEmulation[page.Id] = settings;
        return ApplyEmulationAsync(session, settings, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<BackendNavigationStart> StartNavigationAsync(BackendPage page, string url, string referer, CancellationToken cancellationToken)
    {
        var session = SessionOf(page);
        // The reply comes when the response has started (or failed): no time limit of its own beyond the engine's. A
        // referrer is sent as given (policy unsafeUrl), as the familiar API does.
        var result = await session.Page.NavigateAsync(url, referer, System.Threading.Timeout.InfiniteTimeSpan, cancellationToken).ConfigureAwait(false);
        if (!string.IsNullOrEmpty(result.ErrorText))
        {
            // An error status with an empty body: Chrome shows its own error page, but the navigation completed and
            // its status is in Network.responseReceived (proved in phase 1). It is not a failure.
            if (string.Equals(result.ErrorText, "net::ERR_HTTP_RESPONSE_CODE_FAILURE", StringComparison.Ordinal) && !string.IsNullOrEmpty(result.LoaderId))
            {
                return BackendNavigationStart.NewDocument(result.LoaderId);
            }
            throw new PlayTestException(result.ErrorText + " at " + url);
        }
        return string.IsNullOrEmpty(result.LoaderId) ? BackendNavigationStart.SameDocument : BackendNavigationStart.NewDocument(result.LoaderId);
    }

    /// <inheritdoc/>
    public async Task<BackendNavigationStart> StartReloadAsync(BackendPage page, CancellationToken cancellationToken)
    {
        var session = SessionOf(page);
        await FlushEventsAsync(cancellationToken).ConfigureAwait(false);
        var before = page.Lifecycle.Snapshot();
        await session.Page.ReloadAsync(cancellationToken).ConfigureAwait(false);
        return BackendNavigationStart.Unidentified(before, null);
    }

    /// <inheritdoc/>
    public async Task<BackendNavigationStart> StartHistoryNavigationAsync(BackendPage page, int delta, CancellationToken cancellationToken)
    {
        var session = SessionOf(page);
        var history = await session.Page.GetNavigationHistoryAsync(cancellationToken).ConfigureAwait(false);
        int index = history.CurrentIndex + delta;
        if (history.Entries == null || index < 0 || index >= history.Entries.Count)
        {
            return null;
        }
        await FlushEventsAsync(cancellationToken).ConfigureAwait(false);
        var before = page.Lifecycle.Snapshot();
        await session.Page.NavigateToHistoryEntryAsync(history.Entries[index].Id, cancellationToken).ConfigureAwait(false);
        return BackendNavigationStart.Unidentified(before, history.Entries[index].Url);
    }

    /// <inheritdoc/>
    public Task BringToFrontAsync(BackendPage page, CancellationToken cancellationToken)
        => SessionOf(page).Page.BringToFrontAsync(cancellationToken);

    /// <inheritdoc/>
    public async Task<BackendEvaluation> EvaluateAsync(BackendPage page, string expression, JsonElement? argument, CancellationToken cancellationToken)
    {
        // The developer's own script, passed through (plan 5.4). Deep serialisation gives the same value shape as
        // WebDriver BiDi. Evaluating a function expression only creates the function; it is then called, from its
        // own text, in the realm of the function object, with the argument.
        var session = SessionOf(page);
        const string group = "codebrix-playtest-evaluate";
        try
        {
            var evaluated = await session.Runtime.EvaluateDeepAsync(expression, group, System.Threading.Timeout.InfiniteTimeSpan, cancellationToken).ConfigureAwait(false);
            if (evaluated.ExceptionDetails != null)
            {
                return new BackendEvaluation { PageError = ExceptionText(evaluated.ExceptionDetails) };
            }
            var result = evaluated.Result;
            if (result != null && string.Equals(result.Type, "function", StringComparison.Ordinal) && !string.IsNullOrEmpty(result.ObjectId))
            {
                var called = await session.Runtime.CallFunctionDeepAsync(expression.Trim(), result.ObjectId, argument, group, System.Threading.Timeout.InfiniteTimeSpan, cancellationToken).ConfigureAwait(false);
                if (called.ExceptionDetails != null)
                {
                    return new BackendEvaluation { PageError = ExceptionText(called.ExceptionDetails) };
                }
                result = called.Result;
            }
            if (result == null)
            {
                return new BackendEvaluation { RemoteValue = RemoteValues.Undefined() };
            }
            return new BackendEvaluation { RemoteValue = RemoteValues.FromChromium(result.Type, result.DeepSerializedValue, result.Value, result.UnserializableValue).Clone() };
        }
        finally
        {
            if (!session.IsDetached && !client.Connection.IsClosed)
            {
                try
                {
                    await session.Runtime.ReleaseObjectGroupAsync(group, CancellationToken.None).ConfigureAwait(false);
                }
                catch (PlayTestException)
                {
                    // The page went away; nothing to release.
                }
            }
        }
    }

    /// <inheritdoc/>
    public async Task<string> GetTitleAsync(BackendPage page, CancellationToken cancellationToken)
    {
        // document.title for an HTML document: the child text of the first HTML <title> element, whitespace
        // stripped and collapsed. Read through DOM commands, no script. (Target.getTargetInfo's title is the
        // browser's tab title, which falls back to the URL when the document has no title.)
        var session = SessionOf(page);
        var document = await session.Dom.GetDocumentAsync(0, false, cancellationToken).ConfigureAwait(false);
        var candidates = await session.Dom.QuerySelectorAllAsync(document.NodeId, "title", cancellationToken).ConfigureAwait(false);
        foreach (var nodeId in candidates)
        {
            var node = await session.Dom.DescribeNodeAsync(nodeId, 1, cancellationToken).ConfigureAwait(false);
            // An HTML <title> reports the upper-case node name; an SVG <title> keeps its lower-case one.
            if (!string.Equals(node.NodeName, "TITLE", StringComparison.Ordinal))
            {
                continue;
            }
            var text = new StringBuilder();
            if (node.Children != null)
            {
                foreach (var child in node.Children)
                {
                    if (child.NodeType == 3)
                    {
                        text.Append(child.NodeValue);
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
                    await current.BrowserSession.Browser.CloseAsync(timeout, CancellationToken.None).ConfigureAwait(false);
                }
            };
        }
        try
        {
            return await Process.TeardownAsync(graceful).ConfigureAwait(false);
        }
        finally
        {
            foreach (var subscription in browserSubscriptions)
            {
                subscription.Dispose();
            }
            foreach (var lifecycle in lifecycles.Values)
            {
                lifecycle.Close();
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
            (limit, token) => ChromiumClient.ConnectAsync(Process.Endpoint, Process.Label, options.ProtocolLog, limit, token),
            cancellationToken).ConfigureAwait(false);
        client.Connection.CloseReasonResolver = BackendSupport.CloseReasonResolver(Process);
        Process.UnexpectedExit = (p, code) => client.Connection.Abort(BackendSupport.CrashReason(p, code));
        if (Process.HasExited)
        {
            client.Connection.Abort(BackendSupport.CrashReason(Process, Process.Exited.Result));
        }
        client.TargetAttached = OnTargetAttached;
        browserSubscriptions.Add(client.Connection.Subscribe("Target.detachedFromTarget", OnTargetDetached, null));
        browserSubscriptions.Add(client.Connection.Subscribe("Target.targetDestroyed", OnTargetDestroyed, null));
        browserSubscriptions.Add(client.Connection.Subscribe("Browser.downloadWillBegin", OnDownloadWillBegin, null));
        browserSubscriptions.Add(client.Connection.Subscribe("Browser.downloadProgress", OnDownloadProgress, null));
        _ = client.Connection.Closed.ContinueWith(_ =>
        {
            foreach (var lifecycle in lifecycles.Values)
            {
                lifecycle.Close();
            }
        }, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);

        var left = Process.RemainingLaunchTime;
        var version = await client.BrowserSession.SendAsync<ChromiumBrowserVersion>("Browser.getVersion", null, left > TimeSpan.Zero ? left : TimeSpan.FromSeconds(1), cancellationToken).ConfigureAwait(false);
        UserAgent = version.UserAgent;
        var product = version.Product ?? "";
        int slash = product.IndexOf('/', StringComparison.Ordinal);
        ProductVersion = slash >= 0 ? product.Substring(slash + 1) : product;
        await client.EnableTargetTrackingAsync(waitForDebuggerOnStart: true, cancellationToken).ConfigureAwait(false);
    }

    private ChromiumSession BrowserLevel()
    {
        if (client == null)
        {
            throw new PlayTestException(Process.Label + " is not connected.");
        }
        return client.BrowserSession;
    }

    private ChromiumSession SessionOf(BackendPage page)
    {
        ArgumentNullException.ThrowIfNull(page);
        if (page.IsClosed)
        {
            throw new PlayTestException("The page has been closed.");
        }
        var session = client?.GetSession(page.SessionId);
        if (session == null || session.IsDetached)
        {
            if (client != null && client.Connection.IsClosed)
            {
                throw new ConnectionClosedException("The connection to " + client.Connection.Label + " is closed: " + client.Connection.CloseReason);
            }
            throw new PlayTestException("The page has been closed.");
        }
        return session;
    }

    private void OnTargetAttached(ChromiumAttachedTarget attached)
    {
        // On the dispatch task: wire the lifecycle events, start the set-up and return at once. The events are
        // subscribed BEFORE the set-up resumes the target, so nothing of its first document is missed.
        var targetId = attached.TargetInfo.TargetId;
        var lifecycle = lifecycles.GetOrAdd(targetId, _ => new PageLifecycle(computesNetworkIdle: false, reportsFirstPaint: true));
        var subscriptions = SubscribeLifecycle(attached.Session, targetId, lifecycle);
        // Web Audio contexts of the page (phase 7), per main-frame document.
        subscriptions.AddRange(SubscribeAudio(attached.Session, targetId));
        contextEmulation.TryGetValue(attached.TargetInfo.BrowserContextId ?? "", out var settings);
        BackendPage opened = null;
        ChromiumPageNetwork network = null;
        if (contexts.TryGetValue(attached.TargetInfo.BrowserContextId ?? "", out var context))
        {
            var page = pages.GetOrAdd(targetId, _ => new BackendPage(context, targetId, targetId, attached.Session.SessionId, lifecycle));
            subscriptions.AddRange(SubscribeSurroundings(attached.Session, page));
            network = new ChromiumPageNetwork(page, attached.Session);
            subscriptions.AddRange(SubscribeNetwork(attached.Session, network));
            var openerId = attached.TargetInfo.OpenerId;
            if (!string.IsNullOrEmpty(openerId) && pages.TryGetValue(openerId, out var opener))
            {
                page.Opener = opener;
                opened = page;
            }
            else if (pendingCreates.TryGetValue(context.Id, out var pending) && pending > 0)
            {
                // PlayTest's own new page (NewPageAsync or a storage page).
            }
            else
            {
                // Opened by the browser without an opener (a link clicked with a modifier, a noopener popup).
                opened = page;
            }
        }
        pageSubscriptions[attached.Session.SessionId] = subscriptions;
        pageSetups[targetId] = Task.Run(() => SetUpPageAsync(attached, settings, opened, network));
    }

    private static List<ProtocolSubscription> SubscribeLifecycle(ChromiumSession session, string mainFrameId, PageLifecycle lifecycle)
    {
        bool IsMainFrame(JsonElement p, string name)
            => p.TryGetProperty(name, out var frame) && frame.ValueKind == JsonValueKind.String && frame.GetString() == mainFrameId;

        return new List<ProtocolSubscription>
        {
            session.Subscribe("Page.lifecycleEvent", e =>
            {
                var p = e.Params;
                if (!IsMainFrame(p, "frameId"))
                {
                    return;
                }
                var loaderId = Text(p, "loaderId");
                // The new document is committed by Page.frameNavigated, which carries its address ("init" can come first).
                switch (Text(p, "name"))
                {
                    case "DOMContentLoaded":
                        lifecycle.Reach(loaderId, DocumentState.DomContentLoaded);
                        break;
                    case "load":
                        lifecycle.Reach(loaderId, DocumentState.Load);
                        break;
                    case "networkIdle":
                        lifecycle.Reach(loaderId, DocumentState.NetworkIdle);
                        break;
                    case "firstPaint":
                    case "firstContentfulPaint":
                        lifecycle.Paint(loaderId);
                        break;
                }
            }),
            session.Subscribe("Page.frameNavigated", e =>
            {
                if (!e.Params.TryGetProperty("frame", out var frame) || frame.TryGetProperty("parentId", out _)
                    || Text(frame, "id") != mainFrameId)
                {
                    return;
                }
                // Chrome's own error page reports the address that failed as unreachableUrl.
                var url = Text(frame, "unreachableUrl") ?? ((Text(frame, "url") ?? "") + (Text(frame, "urlFragment") ?? ""));
                lifecycle.Commit(Text(frame, "loaderId"), url);
            }),
            session.Subscribe("Page.navigatedWithinDocument", e =>
            {
                if (IsMainFrame(e.Params, "frameId"))
                {
                    lifecycle.SetUrl(Text(e.Params, "url"), sameDocument: true);
                }
            }),
            session.Subscribe("Network.responseReceived", e =>
            {
                var p = e.Params;
                if (Text(p, "type") != "Document" || !IsMainFrame(p, "frameId") || !p.TryGetProperty("response", out var response))
                {
                    return;
                }
                lifecycle.RecordResponse(Text(p, "loaderId"), ReadResponse(response));
            }),
        };
    }

    private static BackendResponse ReadResponse(JsonElement response)
    {
        var headers = new List<KeyValuePair<string, string>>();
        if (response.TryGetProperty("headers", out var h) && h.ValueKind == JsonValueKind.Object)
        {
            foreach (var header in h.EnumerateObject())
            {
                // Chromium joins repeated headers with a newline.
                foreach (var value in (header.Value.GetString() ?? "").Split('\n'))
                {
                    headers.Add(new KeyValuePair<string, string>(header.Name, value));
                }
            }
        }
        int status = response.TryGetProperty("status", out var s) && s.ValueKind == JsonValueKind.Number ? (int)s.GetDouble() : 0;
        return new BackendResponse(Text(response, "url"), status, Text(response, "statusText"), headers);
    }

    private void OnTargetDetached(ProtocolEvent protocolEvent)
    {
        var p = protocolEvent.Params;
        var sessionId = Text(p, "sessionId");
        if (sessionId != null && pageSubscriptions.TryRemove(sessionId, out var subscriptions))
        {
            foreach (var subscription in subscriptions)
            {
                subscription.Dispose();
            }
        }
        var targetId = Text(p, "targetId");
        if (targetId != null)
        {
            MarkTargetGone(targetId);
        }
        if (sessionId != null)
        {
            // After the page is marked closed, so that whoever waited for an answer finds it closed.
            client.Connection.FailSession(sessionId);
        }
    }

    private void OnTargetDestroyed(ProtocolEvent protocolEvent)
    {
        var targetId = Text(protocolEvent.Params, "targetId");
        if (targetId != null)
        {
            MarkTargetGone(targetId);
        }
    }

    private void MarkTargetGone(string targetId)
    {
        if (pages.TryRemove(targetId, out var page))
        {
            page.IsClosed = true;
        }
        if (lifecycles.TryRemove(targetId, out var lifecycle))
        {
            lifecycle.Close();
        }
        pageSetups.TryRemove(targetId, out _);
        drags.TryRemove(targetId, out _);
        isolatedWorlds.TryRemove(targetId, out _);
        pageNetworks.TryRemove(targetId, out _);
        audio.TryRemove(targetId, out _);
        pageEmulation.TryRemove(targetId, out _);
    }

    private static string Text(JsonElement element, string name)
        => element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static string ExceptionText(ChromiumExceptionDetails details)
    {
        var exception = details.Exception;
        if (exception != null)
        {
            if (!string.IsNullOrEmpty(exception.Description) && (exception.Subtype == "error" || exception.Type == "object"))
            {
                return exception.Description;
            }
            if (exception.Value.ValueKind == JsonValueKind.String)
            {
                return exception.Value.GetString();
            }
            if (exception.Value.ValueKind != JsonValueKind.Undefined)
            {
                return exception.Value.GetRawText();
            }
            if (!string.IsNullOrEmpty(exception.Description))
            {
                return exception.Description;
            }
        }
        return details.Text ?? "The script failed.";
    }

    private Task ApplyEmulationAsync(ChromiumSession session, EmulationSettings settings, CancellationToken cancellationToken)
        => Task.WhenAll(EmulationCommands(session, settings, cancellationToken));

    /// <summary>The emulation commands of the settings, each sent at once, in order.</summary>
    private List<Task> EmulationCommands(ChromiumSession session, EmulationSettings settings, CancellationToken cancellationToken = default)
    {
        var commands = new List<Task>
        {
            session.Emulation.SetDeviceMetricsOverrideAsync(settings.ViewportWidth, settings.ViewportHeight, settings.IsPortrait, cancellationToken),
            session.Emulation.SetEmulatedColorSchemeAsync(ColorSchemeValue(settings.Scheme), cancellationToken),
        };
        if (settings.HasTouch)
        {
            // A touch-enabled context (HasTouch): the page sees a touch screen and taps reach it as touch events.
            commands.Add(session.SendAsync("Emulation.setTouchEmulationEnabled", new { enabled = true, maxTouchPoints = 1 }, null, cancellationToken));
        }
        commands.AddRange(LocaleAndTimeZoneCommands(session, settings, cancellationToken));
        return commands;
    }

    private static string ColorSchemeValue(ColorScheme? scheme) => scheme switch
    {
        ColorScheme.Light => "light",
        ColorScheme.Dark => "dark",
        ColorScheme.NoPreference => "no-preference",
        _ => "",
    };

    private async Task SetUpPageAsync(ChromiumAttachedTarget attached, EmulationSettings settings, BackendPage opened, ChromiumPageNetwork network)
    {
        // Every set-up command is SENT before the target is resumed, in order, but the answers are awaited only after
        // the resume: a page that starts in a new renderer process (a popup without an opener) answers Page.enable only
        // once it runs, and the commands are applied in the order sent, before its first document runs.
        var session = attached.Session;
        var steps = new List<Task>
        {
            session.Page.EnableAsync(CancellationToken.None),
            session.Page.SetLifecycleEventsEnabledAsync(true, CancellationToken.None),
            // The document's HTTP status (GotoAsync's response) comes from the network events.
            session.Network.EnableAsync(CancellationToken.None),
            // Every page behaves as the focused one (focus and blur events, :focus), also with several tabs at once.
            session.SendAsync("Emulation.setFocusEmulationEnabled", new { enabled = true }, null, CancellationToken.None),
            // Web Audio observation (phase 7): enabled before the page runs, so its first audio context is reported.
            session.SendAsync("WebAudio.enable", null, null, CancellationToken.None),
        };
        if (settings != null)
        {
            pageEmulation[attached.TargetInfo.TargetId] = settings;
            steps.AddRange(EmulationCommands(session, settings));
        }
        // Console and errors; the context's extra headers and offline state; interception of a popup of a context with routes.
        steps.AddRange(NetworkSetUpCommands(session, network, opened != null));
        if (opened != null)
        {
            // A page the browser opened: the engine adopts it (with the context's settings, time limits and listeners)
            // while it is still paused, so nothing it does is missed.
            EventSink?.OnPageOpened(opened, opened.Opener);
        }
        if (attached.WaitingForDebugger)
        {
            steps.Add(ResumeAsync(session));
        }
        await Task.WhenAll(steps).ConfigureAwait(false);
    }

    private static async Task ResumeAsync(ChromiumSession session)
    {
        try
        {
            await session.Runtime.RunIfWaitingForDebuggerAsync(CancellationToken.None).ConfigureAwait(false);
        }
        catch (PlayTestException)
        {
            // The target went away before it could be resumed.
        }
    }
}
