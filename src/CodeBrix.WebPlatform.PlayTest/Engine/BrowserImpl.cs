using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Emulation;
using CodeBrix.WebPlatform.PlayTest.Protocols;

namespace CodeBrix.WebPlatform.PlayTest.Engine;

/// <summary>
/// <see cref="IBrowser"/>: one launched browser process and its protocol back end. It holds isolated
/// contexts (a Chromium browser context or a BiDi user context each).
/// </summary>
internal sealed class BrowserImpl : IBrowser, IBackendEventSink
{
    private readonly object gate = new object();
    private readonly ConcurrentDictionary<BackendPage, PageImpl> pageImpls = new ConcurrentDictionary<BackendPage, PageImpl>(ReferenceEqualityComparer.Instance);
    private readonly ConcurrentDictionary<string, DownloadImpl> downloadsInFlight = new ConcurrentDictionary<string, DownloadImpl>(StringComparer.Ordinal);
    private readonly List<BrowserContextImpl> contexts = new List<BrowserContextImpl>();
    private readonly PlayTestImpl playTest;
    private readonly TaskCompletionSource<bool> closeDone = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
    private int closing;
    private int disconnectedRaised;
    private string closeReason;

    /// <summary>Wraps a launched back end.</summary>
    /// <param name="playTest">The launcher.</param>
    /// <param name="browserType">The browser type that launched it.</param>
    /// <param name="backend">The back end.</param>
    /// <param name="slowMo">The pause before every operation, in milliseconds.</param>
    public BrowserImpl(PlayTestImpl playTest, BrowserTypeImpl browserType, IBrowserBackend backend, float slowMo)
    {
        this.playTest = playTest;
        BrowserType = browserType;
        Backend = backend;
        SlowMo = slowMo;
        Dispatcher = new EventDispatcher();
        backend.EventSink = this;
        _ = backend.ConnectionClosed.ContinueWith(t => OnConnectionClosed(t.Result), CancellationToken.None,
            TaskContinuationOptions.ExecuteSynchronously | TaskContinuationOptions.OnlyOnRanToCompletion, TaskScheduler.Default);
    }

    /// <inheritdoc/>
    public event EventHandler<IBrowserContext> Context;

    /// <inheritdoc/>
    public event EventHandler<IBrowser> Disconnected;

    /// <inheritdoc/>
    public IBrowserType BrowserType { get; }

    /// <summary>The back end.</summary>
    internal IBrowserBackend Backend { get; }

    /// <summary>Chrome, Edge or Firefox.</summary>
    internal Browser Kind => Backend.Browser;

    /// <summary>The pause before every operation, in milliseconds.</summary>
    internal float SlowMo { get; }

    /// <summary>The launcher this browser belongs to.</summary>
    internal PlayTestImpl PlayTest => playTest;

    /// <summary>The queue the public events are raised on.</summary>
    internal EventDispatcher Dispatcher { get; }

    /// <summary>True once closed or disconnected.</summary>
    internal bool IsClosed => Volatile.Read(ref closing) != 0 || !Backend.IsConnected;

    /// <summary>The reason given to <see cref="CloseAsync"/>, or null.</summary>
    internal string CloseReason => closeReason;

    /// <inheritdoc/>
    public IReadOnlyList<IBrowserContext> Contexts
    {
        get
        {
            lock (gate)
            {
                return contexts.ToArray();
            }
        }
    }

    /// <inheritdoc/>
    public bool IsConnected => Volatile.Read(ref closing) == 0 && Backend.IsConnected;

    /// <inheritdoc/>
    public string Version => Backend.ProductVersion;

    /// <inheritdoc/>
    public async Task<IBrowserContext> NewContextAsync(BrowserNewContextOptions options = default)
    {
        ThrowIfClosed();
        options ??= new BrowserNewContextOptions();
        if (options.ExtraHTTPHeaders != null)
        {
            // Checked before anything is created.
            Network.ExtraHeaders.Validate(options.ExtraHTTPHeaders);
        }
        if (options.StorageState != null && options.StorageStatePath != null)
        {
            throw new ArgumentException("Give a saved storage state either as StorageState or as StorageStatePath, not both.");
        }
        if (!string.IsNullOrEmpty(options.TimezoneId) && !TimeZoneInfo.TryFindSystemTimeZoneById(options.TimezoneId, out _))
        {
            // Refused at once, on every browser (Chromium would only refuse it when the first page is set up).
            throw new PlayTestException("Invalid timezone ID: " + options.TimezoneId);
        }
        var settings = RunEnvironment.ContextSettings(options.ViewportSize, options.ColorScheme).WithTouch(options.HasTouch == true)
            .WithLocaleAndTimeZone(options.Locale, options.TimezoneId);
        RequireEmulation(settings);
        var permissions = options.Permissions == null ? null : new List<string>(options.Permissions);
        foreach (var permission in permissions ?? new List<string>())
        {
            BackendPermissionNames.Check(permission);
        }
        await PauseAsync().ConfigureAwait(false);
        BackendContext backendContext = null;
        BrowserContextImpl context = null;
        try
        {
            backendContext = await Backend.CreateContextAsync(CancellationToken.None).ConfigureAwait(false);
            await Backend.ApplyContextEmulationAsync(backendContext, settings, CancellationToken.None).ConfigureAwait(false);
            context = new BrowserContextImpl(this, backendContext, settings, options.BaseURL) { StrictSelectors = options.StrictSelectors == true };
            await context.SetUpDownloadsAsync(options.AcceptDownloads).ConfigureAwait(false);
            if (permissions != null && permissions.Count > 0)
            {
                await Backend.GrantPermissionsAsync(backendContext, permissions, null, CancellationToken.None).ConfigureAwait(false);
            }
            if (options.StorageState != null || options.StorageStatePath != null)
            {
                lock (gate)
                {
                    contexts.Add(context);
                }
                await context.StartFromStorageStateAsync(options.StorageState, options.StorageStatePath).ConfigureAwait(false);
            }
            // Extra headers and offline after a saved state's storage pages, which must reach their origins.
            await context.SetUpNetworkAsync(options.ExtraHTTPHeaders, options.Offline).ConfigureAwait(false);
        }
        catch (PlayTestException ex)
        {
            if (context != null)
            {
                Remove(context);
            }
            if (backendContext != null && !IsClosed)
            {
                // Never leave a half-made context behind.
                try
                {
                    await Backend.CloseContextAsync(backendContext, CancellationToken.None).ConfigureAwait(false);
                }
                catch (PlayTestException)
                {
                    // The original failure is the one to report.
                }
            }
            context?.DiscardFolders();
            if (IsClosed)
            {
                throw Closed.Error(closeReason, ex);
            }
            throw;
        }
        lock (gate)
        {
            if (!contexts.Contains(context))
            {
                contexts.Add(context);
            }
        }
        context.Events.Record(EventKind.Lifecycle, "browser.newContext", settings.ToString(), null);
        Raise(() => Context?.Invoke(this, context), context.Events);
        return context;
    }

    /// <inheritdoc/>
    public async Task<IPage> NewPageAsync(BrowserNewPageOptions options = default)
    {
        options ??= new BrowserNewPageOptions();
        var contextOptions = new BrowserNewContextOptions
        {
            AcceptDownloads = options.AcceptDownloads,
            BaseURL = options.BaseURL,
            ColorScheme = options.ColorScheme,
            ExtraHTTPHeaders = options.ExtraHTTPHeaders,
            HasTouch = options.HasTouch,
            Locale = options.Locale,
            Offline = options.Offline,
            Permissions = options.Permissions,
            StorageState = options.StorageState,
            StorageStatePath = options.StorageStatePath,
            StrictSelectors = options.StrictSelectors,
            TimezoneId = options.TimezoneId,
            ViewportSize = options.ViewportSize,
        };
        var context = (BrowserContextImpl)await NewContextAsync(contextOptions).ConfigureAwait(false);
        try
        {
            var page = (PageImpl)await context.NewPageAsync().ConfigureAwait(false);
            context.OwnerPage = page;
            return page;
        }
        catch
        {
            await context.CloseAsync().ConfigureAwait(false);
            throw;
        }
    }

    /// <inheritdoc/>
    public async Task CloseAsync(BrowserCloseOptions options = default)
    {
        if (Interlocked.Exchange(ref closing, 1) != 0)
        {
            // A second close waits for the first; closing twice is harmless.
            await closeDone.Task.ConfigureAwait(false);
            return;
        }
        closeReason = options?.Reason;
        try
        {
            foreach (var context in TakeContexts())
            {
                context.MarkClosed(closeReason);
            }
            await Backend.CloseAsync().ConfigureAwait(false);
        }
        finally
        {
            playTest.Remove(this);
            RaiseDisconnected();
            closeDone.TrySetResult(true);
        }
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync() => await CloseAsync().ConfigureAwait(false);

    /// <summary>Waits the SlowMo pause before an operation.</summary>
    /// <returns>The wait.</returns>
    internal Task PauseAsync() => SlowMo > 0 ? Task.Delay(TimeSpan.FromMilliseconds(SlowMo)) : Task.CompletedTask;

    /// <summary>Raises a public event on the event queue; a handler's exception is recorded in the stream.</summary>
    /// <param name="raise">The call.</param>
    /// <param name="events">The stream to record a failure in.</param>
    internal void Raise(Action raise, EventStream events)
        => Dispatcher.Post(raise, ex => events?.Record(EventKind.Lifecycle, "event handler failed", ex.GetType().Name + ": " + ex.Message, null));

    /// <summary>Forgets a closed context.</summary>
    /// <param name="context">The context.</param>
    internal void Remove(BrowserContextImpl context)
    {
        lock (gate)
        {
            contexts.Remove(context);
        }
    }

    /// <summary>Throws the familiar closed-target failure when the browser is closed.</summary>
    internal void ThrowIfClosed()
    {
        if (IsClosed)
        {
            throw Closed.Error(closeReason);
        }
    }

    /// <summary>Fails at once, before anything is created, when the browser cannot emulate the settings.</summary>
    /// <param name="settings">The settings.</param>
    internal void RequireEmulation(EmulationSettings settings)
    {
        if (settings.HasTouch)
        {
            // A touch-enabled context needs the page to see a touch screen (touch events, maxTouchPoints).
            Backend.Capabilities.Require(Capability.TouchScreenEmulation);
        }
        if (settings.Scheme == ColorScheme.NoPreference)
        {
            Backend.Capabilities.Require(Capability.ColorSchemeNoPreference);
        }
    }

    // ------------------------------------------------------------------ the back end's surroundings events (phase 5)

    /// <summary>Registers a page of one of this browser's contexts (its back-end page leads to it).</summary>
    /// <param name="page">The page.</param>
    internal void Track(PageImpl page) => pageImpls[page.BackendPage] = page;

    /// <summary>Forgets a closed page.</summary>
    /// <param name="page">The page.</param>
    internal void Untrack(PageImpl page) => pageImpls.TryRemove(page.BackendPage, out _);

    /// <summary>Forgets a download (its context closed).</summary>
    /// <param name="download">The download.</param>
    internal void Forget(DownloadImpl download) => downloadsInFlight.TryRemove(download.Id, out _);

    /// <inheritdoc/>
    public void OnPageOpened(BackendPage page, BackendPage opener)
    {
        var context = ContextOf(page.Context);
        if (context == null)
        {
            return;
        }
        PageImpl openerImpl = opener != null && pageImpls.TryGetValue(opener, out var found) ? found : null;
        context.AdoptPage(page, openerImpl);
    }

    /// <inheritdoc/>
    public void OnDialogOpened(BackendDialog dialog)
    {
        if (!pageImpls.TryGetValue(dialog.Page, out var page))
        {
            // A dialog of no page of the engine (a storage page): the familiar default answer.
            _ = Backend.HandleDialogAsync(dialog, dialog.Type == "beforeunload", null, CancellationToken.None)
                .ContinueWith(t => _ = t.Exception, CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);
            return;
        }
        page.ContextImpl.OnDialogOpened(page, dialog);
    }

    /// <inheritdoc/>
    public void OnDialogClosed(BackendPage page)
    {
        if (pageImpls.TryGetValue(page, out var pageImpl))
        {
            pageImpl.OnDialogsClosedByBrowser();
        }
    }

    /// <inheritdoc/>
    public void OnFileChooserOpened(BackendFileChooser chooser)
    {
        if (pageImpls.TryGetValue(chooser.Page, out var page))
        {
            page.OnFileChooserOpened(chooser);
        }
    }

    /// <inheritdoc/>
    public void OnDownloadStarted(BackendDownload download)
    {
        if (pageImpls.TryGetValue(download.Page, out var page) && !page.ContextImpl.IsClosed)
        {
            downloadsInFlight[download.Id] = page.ContextImpl.OnDownloadStarted(page, download);
        }
    }

    /// <inheritdoc/>
    public void OnDownloadFinished(string id, bool completed, string filePath)
    {
        if (id != null && downloadsInFlight.TryRemove(id, out var download))
        {
            download.Finish(completed, filePath);
        }
    }

    // ------------------------------------------------------------------ the back end's network events (phase 6)

    /// <inheritdoc/>
    public void OnRequest(BackendRequest request)
    {
        if (pageImpls.TryGetValue(request.Page, out var page))
        {
            page.OnNetworkRequest(request);
            return;
        }
        if (request.Interception != null)
        {
            // A paused request of no page of the engine (its page just closed): always released.
            _ = Backend.ContinueInterceptedAsync(request.Interception, null, CancellationToken.None)
                .ContinueWith(t => _ = t.Exception, CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);
        }
    }

    /// <inheritdoc/>
    public void OnRequestHeaders(BackendPage page, string requestId, IReadOnlyList<KeyValuePair<string, string>> headers)
    {
        if (pageImpls.TryGetValue(page, out var pageImpl))
        {
            pageImpl.OnRequestHeaders(requestId, headers);
        }
    }

    /// <inheritdoc/>
    public void OnResponseHeaders(BackendPage page, string requestId, IReadOnlyList<KeyValuePair<string, string>> headers)
    {
        if (pageImpls.TryGetValue(page, out var pageImpl))
        {
            pageImpl.OnResponseHeaders(requestId, headers);
        }
    }

    /// <inheritdoc/>
    public void OnResponse(BackendPage page, string requestId, BackendResponse response, bool hasExtraHeaders)
    {
        if (pageImpls.TryGetValue(page, out var pageImpl))
        {
            pageImpl.OnNetworkResponse(requestId, response, hasExtraHeaders);
        }
    }

    /// <inheritdoc/>
    public void OnRequestFinished(BackendPage page, string requestId)
    {
        if (pageImpls.TryGetValue(page, out var pageImpl))
        {
            pageImpl.OnNetworkRequestFinished(requestId);
        }
    }

    /// <inheritdoc/>
    public void OnRequestFailed(BackendPage page, string requestId, string errorText)
    {
        if (pageImpls.TryGetValue(page, out var pageImpl))
        {
            pageImpl.OnNetworkRequestFailed(requestId, errorText);
        }
    }

    /// <inheritdoc/>
    public void OnWebSocketCreated(BackendPage page, string id, string url)
    {
        if (pageImpls.TryGetValue(page, out var pageImpl))
        {
            pageImpl.OnWebSocketCreated(id, url);
        }
    }

    /// <inheritdoc/>
    public void OnWebSocketFrame(BackendPage page, string id, bool sent, int opcode, string payload)
    {
        if (pageImpls.TryGetValue(page, out var pageImpl))
        {
            pageImpl.OnWebSocketFrame(id, sent, opcode, payload);
        }
    }

    /// <inheritdoc/>
    public void OnWebSocketError(BackendPage page, string id, string message)
    {
        if (pageImpls.TryGetValue(page, out var pageImpl))
        {
            pageImpl.OnWebSocketError(id, message);
        }
    }

    /// <inheritdoc/>
    public void OnWebSocketClosed(BackendPage page, string id)
    {
        if (pageImpls.TryGetValue(page, out var pageImpl))
        {
            pageImpl.OnWebSocketClosed(id);
        }
    }

    /// <inheritdoc/>
    public void OnConsoleMessage(BackendConsoleMessage message)
    {
        if (pageImpls.TryGetValue(message.Page, out var pageImpl))
        {
            pageImpl.OnConsoleMessage(message);
        }
    }

    /// <inheritdoc/>
    public void OnPageError(BackendPage page, string error)
    {
        if (pageImpls.TryGetValue(page, out var pageImpl))
        {
            pageImpl.OnPageError(error);
        }
    }

    private BrowserContextImpl ContextOf(BackendContext backendContext)
    {
        lock (gate)
        {
            foreach (var context in contexts)
            {
                if (ReferenceEquals(context.BackendContext, backendContext))
                {
                    return context;
                }
            }
        }
        return null;
    }

    private BrowserContextImpl[] TakeContexts()
    {
        lock (gate)
        {
            var all = contexts.ToArray();
            contexts.Clear();
            return all;
        }
    }

    private void OnConnectionClosed(string reason)
    {
        // The browser went away (closed by us, or crashed): every context and page is closed with it.
        foreach (var context in TakeContexts())
        {
            context.MarkClosed(closeReason ?? reason);
        }
        playTest.Remove(this);
        RaiseDisconnected();
    }

    private void RaiseDisconnected()
    {
        if (Interlocked.Exchange(ref disconnectedRaised, 1) == 0)
        {
            Raise(() => Disconnected?.Invoke(this, this), null);
        }
    }
}
