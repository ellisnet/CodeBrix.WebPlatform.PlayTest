using System;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Emulation;
using CodeBrix.WebPlatform.PlayTest.Internal;
using CodeBrix.WebPlatform.PlayTest.Protocols;

namespace CodeBrix.WebPlatform.PlayTest.Engine;

/// <summary>
/// <see cref="IPage"/>: one tab. This part holds navigation and its waits, title and address, the emulated
/// viewport and colour scheme, the developer's <c>EvaluateAsync</c>, closing, the default time limits and the
/// page's own events. Locators are in <c>PageImpl.Locators.cs</c>, the page's surroundings in
/// <c>PageImpl.Surroundings.cs</c>, its network, console and errors in <c>PageImpl.Network.cs</c>, screenshots in
/// <c>PageImpl.Screenshots.cs</c> and the stylesheet waits in <c>PageImpl.Stylesheets.cs</c>.
/// </summary>
internal sealed partial class PageImpl : IPage
{
    private readonly TaskCompletionSource<bool> closeDone = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
    private int closing;
    private string closeReason;
    private EmulationSettings settings;

    /// <summary>Wraps a created back-end page.</summary>
    /// <param name="context">The context.</param>
    /// <param name="backendPage">The back-end page.</param>
    /// <param name="label">"page 1", "page 2", ... within the context, for the event stream.</param>
    public PageImpl(BrowserContextImpl context, BackendPage backendPage, string label)
    {
        ContextImpl = context;
        BackendPage = backendPage;
        Label = label;
        settings = context.Settings;
        Timeouts = new TimeoutSettings(context.Timeouts);
        KeyboardImpl = new KeyboardImpl(this);
        MouseImpl = new MouseImpl(this, KeyboardImpl);
        TouchscreenImpl = new TouchscreenImpl(this, KeyboardImpl);
        fileChooserWaiters.CountChanged += _ => UpdateFileChooserInterception();
        backendPage.Lifecycle.Changed += OnLifecycleChanged;
        if (backendPage.Lifecycle.IsClosed)
        {
            OnLifecycleChanged(PageLifecycleChange.Closed, null);
        }
    }

    /// <inheritdoc/>
    public event EventHandler<IPage> Close;

    /// <inheritdoc/>
    public event EventHandler<IPage> DOMContentLoaded;

    /// <inheritdoc/>
    public event EventHandler<IPage> Load;

    /// <inheritdoc/>
    public IBrowserContext Context => ContextImpl;

    /// <summary>The context.</summary>
    internal BrowserContextImpl ContextImpl { get; }

    /// <summary>The back-end page.</summary>
    internal BackendPage BackendPage { get; }

    /// <summary>The page's label in its context's event stream.</summary>
    internal string Label { get; }

    /// <summary>The page's default time limits (falling back to the context's).</summary>
    internal TimeoutSettings Timeouts { get; }

    /// <summary>The page's current emulation settings.</summary>
    internal EmulationSettings Settings => Volatile.Read(ref settings);

    /// <summary>The back end.</summary>
    internal IBrowserBackend Backend => ContextImpl.BrowserImpl.Backend;

    private PageLifecycle Lifecycle => BackendPage.Lifecycle;

    /// <inheritdoc/>
    public bool IsClosed => Volatile.Read(ref closing) != 0 || BackendPage.IsClosed || ContextImpl.IsClosed;

    /// <inheritdoc/>
    public string Url => Lifecycle.Url;

    /// <inheritdoc/>
    public PageViewportSizeResult ViewportSize
    {
        get
        {
            var current = Settings;
            return new PageViewportSizeResult { Width = current.ViewportWidth, Height = current.ViewportHeight };
        }
    }

    // ------------------------------------------------------------------ navigation

    /// <inheritdoc/>
    public Task<IResponse> GotoAsync(string url, PageGotoOptions options = default)
    {
        ArgumentNullException.ThrowIfNull(url);
        var referer = options?.Referer;
        if (referer != null)
        {
            // The familiar rule: a Referer among the extra headers and a different one given here cannot both win.
            var headerReferer = Network.ExtraHeaders.Find(PageExtraHeaders, "referer") ?? Network.ExtraHeaders.Find(ContextImpl.ExtraHeaders, "referer");
            if (headerReferer != null && !string.Equals(headerReferer, referer, StringComparison.Ordinal))
            {
                throw new PlayTestException("\"referer\" is already specified as extra HTTP header");
            }
        }
        var target = UrlMatcher.Resolve(ContextImpl.BaseUrl, url);
        var waitUntil = options?.WaitUntil ?? WaitUntilState.Load;
        return NavigateAsync("page.goto", target, "navigating to \"" + target + "\", waiting until \"" + Word(waitUntil) + "\"",
            options?.Timeout, waitUntil, async token =>
            {
                // What the new origin needs before its document runs (permissions granted for every origin, on BiDi).
                await Backend.PrepareNavigationAsync(BackendPage, target, token).ConfigureAwait(false);
                return await Backend.StartNavigationAsync(BackendPage, target, referer, token).ConfigureAwait(false);
            });
    }

    /// <inheritdoc/>
    public Task<IResponse> ReloadAsync(PageReloadOptions options = default)
    {
        var waitUntil = options?.WaitUntil ?? WaitUntilState.Load;
        return NavigateAsync("page.reload", Url, "reloading, waiting until \"" + Word(waitUntil) + "\"",
            options?.Timeout, waitUntil, token => Backend.StartReloadAsync(BackendPage, token));
    }

    /// <inheritdoc/>
    public Task<IResponse> GoBackAsync(PageGoBackOptions options = default)
    {
        var waitUntil = options?.WaitUntil ?? WaitUntilState.Load;
        return NavigateAsync("page.goBack", Url, "going back, waiting until \"" + Word(waitUntil) + "\"",
            options?.Timeout, waitUntil, token => Backend.StartHistoryNavigationAsync(BackendPage, -1, token));
    }

    /// <inheritdoc/>
    public Task<IResponse> GoForwardAsync(PageGoForwardOptions options = default)
    {
        var waitUntil = options?.WaitUntil ?? WaitUntilState.Load;
        return NavigateAsync("page.goForward", Url, "going forward, waiting until \"" + Word(waitUntil) + "\"",
            options?.Timeout, waitUntil, token => Backend.StartHistoryNavigationAsync(BackendPage, 1, token));
    }

    /// <inheritdoc/>
    public Task WaitForLoadStateAsync(LoadState? state = default, PageWaitForLoadStateOptions options = default)
    {
        var wanted = state ?? LoadState.Load;
        var documentState = wanted switch
        {
            LoadState.DOMContentLoaded => DocumentState.DomContentLoaded,
            LoadState.NetworkIdle => DocumentState.NetworkIdle,
            _ => DocumentState.Load,
        };
        var word = Word(wanted);
        return RunAsync("page.waitForLoadState", word, async action =>
        {
            action.Step("waiting for the \"" + word + "\" load state");
            var deadline = new Deadline(Timeouts.NavigationTimeout(options?.Timeout));
            await Waiter.UntilAsync(() =>
            {
                var snapshot = Lifecycle.Snapshot();
                ThrowIfLifecycleClosed(snapshot);
                return snapshot.HasReached(documentState);
            }, Lifecycle.WhenChanged, deadline, "the \"" + word + "\" load state", action.CallLog, CancellationToken.None).ConfigureAwait(false);
            return true;
        });
    }

    /// <inheritdoc/>
    public Task WaitForURLAsync(string url, PageWaitForURLOptions options = default)
        => WaitForUrlAsync(UrlMatcher.Glob(url, ContextImpl.BaseUrl), options);

    /// <inheritdoc/>
    public Task WaitForURLAsync(Regex url, PageWaitForURLOptions options = default)
        => WaitForUrlAsync(UrlMatcher.Pattern(url), options);

    /// <inheritdoc/>
    public Task WaitForURLAsync(Func<string, bool> url, PageWaitForURLOptions options = default)
        => WaitForUrlAsync(UrlMatcher.Predicate(url), options);

    /// <inheritdoc/>
    public Task WaitForTimeoutAsync(float timeout)
    {
        ThrowIfClosed();
        return Task.Delay(TimeSpan.FromMilliseconds(Math.Max(0, timeout)));
    }

    // ------------------------------------------------------------------ reading the page

    /// <inheritdoc/>
    public Task<string> TitleAsync()
        => RunAsync("page.title", null, action => Backend.GetTitleAsync(BackendPage, CancellationToken.None));

    /// <inheritdoc/>
    public Task<T> EvaluateAsync<T>(string expression, object arg = default)
    {
        ArgumentNullException.ThrowIfNull(expression);
        var argument = Evaluation.SerializeArgument(arg);
        return RunAsync("page.evaluate", Shorten(expression), async action =>
        {
            var result = await Backend.EvaluateAsync(BackendPage, Evaluation.Normalize(expression), argument, CancellationToken.None).ConfigureAwait(false);
            if (result.PageError != null)
            {
                throw new PlayTestException(result.PageError);
            }
            return Evaluation.Convert<T>(result);
        });
    }

    /// <inheritdoc/>
    public Task<JsonElement?> EvaluateAsync(string expression, object arg = default) => EvaluateAsync<JsonElement?>(expression, arg);

    // ------------------------------------------------------------------ emulation

    /// <inheritdoc/>
    public Task SetViewportSizeAsync(int width, int height)
        => RunAsync("page.setViewportSize", width + "x" + height, async action =>
        {
            var next = Settings.WithViewport(width, height);
            await Backend.ApplyPageEmulationAsync(BackendPage, next, CancellationToken.None).ConfigureAwait(false);
            Volatile.Write(ref settings, next);
            return true;
        });

    /// <inheritdoc/>
    public Task EmulateMediaAsync(PageEmulateMediaOptions options = default)
    {
        var requested = options?.ColorScheme;
        return RunAsync("page.emulateMedia", requested?.ToString(), async action =>
        {
            if (requested == null)
            {
                return true;
            }
            // Null returns to the context's own setting.
            var next = Settings.WithColorScheme(requested == ColorScheme.Null ? ContextImpl.Settings.Scheme : requested);
            ContextImpl.BrowserImpl.RequireEmulation(next);
            await Backend.ApplyPageEmulationAsync(BackendPage, next, CancellationToken.None).ConfigureAwait(false);
            Volatile.Write(ref settings, next);
            return true;
        });
    }

    /// <inheritdoc/>
    public Task BringToFrontAsync()
        => RunAsync("page.bringToFront", null, async action =>
        {
            await Backend.BringToFrontAsync(BackendPage, CancellationToken.None).ConfigureAwait(false);
            return true;
        });

    // ------------------------------------------------------------------ time limits

    /// <inheritdoc/>
    public void SetDefaultNavigationTimeout(float timeout) => Timeouts.SetDefaultNavigationTimeout(timeout);

    /// <inheritdoc/>
    public void SetDefaultTimeout(float timeout) => Timeouts.SetDefaultTimeout(timeout);

    // ------------------------------------------------------------------ closing

    /// <inheritdoc/>
    public async Task CloseAsync(PageCloseOptions options = default)
    {
        if (options?.RunBeforeUnload == true)
        {
            // As a user closes a tab: the page's beforeunload handler runs and may raise its dialog, which decides
            // whether the page closes. The familiar rule: this does not wait for the page to close.
            if (IsClosed)
            {
                return;
            }
            using var unload = ContextImpl.Events.Begin("page.close", "runBeforeUnload", Label);
            await Backend.StartClosingWithBeforeUnloadAsync(BackendPage, CancellationToken.None).ConfigureAwait(false);
            unload.Succeed();
            return;
        }
        if (Interlocked.Exchange(ref closing, 1) != 0)
        {
            await closeDone.Task.ConfigureAwait(false);
            return;
        }
        closeReason = options?.Reason;
        using var action = ContextImpl.Events.Begin("page.close", null, Label);
        try
        {
            if (!BackendPage.IsClosed && !ContextImpl.IsClosed)
            {
                try
                {
                    await Backend.ClosePageAsync(BackendPage, CancellationToken.None).ConfigureAwait(false);
                }
                catch (PlayTestException) when (ContextImpl.IsClosed || BackendPage.IsClosed)
                {
                    // Closed meanwhile with its context or browser.
                }
            }
            action.Succeed();
        }
        catch (Exception ex)
        {
            action.Fail(ex);
            throw;
        }
        finally
        {
            RaiseClosed();
        }
        if (ReferenceEquals(ContextImpl.OwnerPage, this))
        {
            // A page from IBrowser.NewPageAsync owns its context.
            await ContextImpl.CloseAsync().ConfigureAwait(false);
        }
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync() => await CloseAsync().ConfigureAwait(false);

    /// <summary>Marks the page closed without protocol work (its context or browser closed).</summary>
    /// <param name="reason">The reason, or null.</param>
    internal void MarkClosed(string reason)
    {
        if (Interlocked.Exchange(ref closing, 1) != 0)
        {
            return;
        }
        closeReason = reason;
        RaiseClosed();
    }

    /// <summary>Throws the familiar closed-target failure when the page is closed.</summary>
    internal void ThrowIfClosed()
    {
        if (IsClosed)
        {
            throw Closed.Error(CloseReason());
        }
    }

    // ------------------------------------------------------------------ the engine's own machinery

    /// <summary>
    /// Runs one public operation: closed check, SlowMo, an action in the event stream with its outcome, and
    /// the closed-target failure when the page, context or browser went away during the operation.
    /// </summary>
    internal async Task<T> RunAsync<T>(string name, string target, Func<ActionScope, Task<T>> body)
    {
        ThrowIfClosed();
        // Evidence (phase 7): the current test claims the page's context; an outermost operation is recorded.
        bool outermost = Evidence.EvidenceObserver.OperationStarting(this);
        try
        {
            using var action = ContextImpl.Events.Begin(name, target, Label);
            using var watched = TrackAction(action);
            try
            {
                await ContextImpl.BrowserImpl.PauseAsync().ConfigureAwait(false);
                var result = await body(action).ConfigureAwait(false);
                action.Succeed(result is IResponse response ? response.Status + " " + response.Url : null);
                return result;
            }
            catch (Exception ex)
            {
                action.Fail(ex);
                if (ex is PlayTestException && !(ex is TargetClosedException) && IsClosed)
                {
                    throw Closed.Error(CloseReason(), ex);
                }
                throw;
            }
        }
        finally
        {
            if (outermost)
            {
                await Evidence.EvidenceObserver.OperationFinishedAsync(this, name, target).ConfigureAwait(false);
            }
        }
    }

    private Task<IResponse> NavigateAsync(string name, string target, string step, float? timeout, WaitUntilState waitUntil,
                                          Func<CancellationToken, Task<BackendNavigationStart>> start)
        => RunAsync(name, target, async action =>
        {
            var deadline = new Deadline(Timeouts.NavigationTimeout(timeout));
            action.Step(step);
            var started = await Waiter.WithinAsync(start, deadline, "the navigation to start", action.CallLog).ConfigureAwait(false);
            return await FinishNavigationAsync(started, waitUntil, deadline, action).ConfigureAwait(false);
        });

    private async Task<IResponse> FinishNavigationAsync(BackendNavigationStart start, WaitUntilState waitUntil, Deadline deadline, ActionScope action)
    {
        if (start == null || start.IsSameDocument)
        {
            // No such history entry, or a navigation inside the document: there is no response.
            return null;
        }
        if (start.IsFinished)
        {
            // The browser ended the navigation at its error response (an error status the browser will not show).
            await Backend.FlushEventsAsync(CancellationToken.None).ConfigureAwait(false);
            return NavigationResponse(start.NavigationId, Lifecycle.ResponseFor(start.NavigationId));
        }
        var state = waitUntil switch
        {
            WaitUntilState.DOMContentLoaded => DocumentState.DomContentLoaded,
            WaitUntilState.NetworkIdle => DocumentState.NetworkIdle,
            WaitUntilState.Commit => DocumentState.Committed,
            _ => DocumentState.Load,
        };
        string navigationId = start.NavigationId;
        bool sameDocument = false;
        await Waiter.UntilAsync(() =>
        {
            var snapshot = Lifecycle.Snapshot();
            ThrowIfLifecycleClosed(snapshot);
            if (navigationId == null)
            {
                if (snapshot.DocumentCount > start.DocumentCountBefore)
                {
                    navigationId = snapshot.DocumentId;
                }
                else if (snapshot.SameDocumentCount > start.SameDocumentCountBefore && start.IsCompletedBySameDocumentChange(snapshot.Url))
                {
                    sameDocument = true;
                    return true;
                }
                else
                {
                    return false;
                }
            }
            var failure = Lifecycle.FailureFor(navigationId);
            if (failure != null)
            {
                throw new PlayTestException(failure);
            }
            return string.Equals(snapshot.DocumentId, navigationId, StringComparison.Ordinal) && snapshot.HasReached(state);
        }, Lifecycle.WhenChanged, deadline, "the navigation to reach \"" + Word(waitUntil) + "\"", action.CallLog, CancellationToken.None).ConfigureAwait(false);
        if (sameDocument)
        {
            return null;
        }
        // The response event can be queued behind the stage event that ended the wait.
        await Backend.FlushEventsAsync(CancellationToken.None).ConfigureAwait(false);
        // The same response object the page's Response event reported, with its request.
        return NavigationResponse(navigationId, Lifecycle.ResponseFor(navigationId));
    }

    private Task WaitForUrlAsync(UrlMatcher matcher, PageWaitForURLOptions options)
    {
        var waitUntil = options?.WaitUntil ?? WaitUntilState.Load;
        return RunAsync("page.waitForURL", matcher.Description, async action =>
        {
            var deadline = new Deadline(Timeouts.NavigationTimeout(options?.Timeout));
            action.Step("waiting for navigation to a " + matcher.Description + ", until \"" + Word(waitUntil) + "\"");
            var state = waitUntil switch
            {
                WaitUntilState.DOMContentLoaded => DocumentState.DomContentLoaded,
                WaitUntilState.NetworkIdle => DocumentState.NetworkIdle,
                WaitUntilState.Commit => DocumentState.Committed,
                _ => DocumentState.Load,
            };
            await Waiter.UntilAsync(() =>
            {
                var snapshot = Lifecycle.Snapshot();
                ThrowIfLifecycleClosed(snapshot);
                return matcher.Matches(snapshot.Url) && snapshot.HasReached(state);
            }, Lifecycle.WhenChanged, deadline, "a " + matcher.Description, action.CallLog, CancellationToken.None).ConfigureAwait(false);
            return true;
        });
    }

    private void ThrowIfLifecycleClosed(PageLifecycleSnapshot snapshot)
    {
        if (snapshot.IsClosed || IsClosed)
        {
            throw Closed.Error(CloseReason());
        }
    }

    private string CloseReason() => closeReason ?? ContextImpl.CloseReasonOrBrowsers();

    private void OnLifecycleChanged(PageLifecycleChange change, string detail)
    {
        // On the protocol's dispatch task: record, queue the public events, never block.
        var events = ContextImpl.Events;
        switch (change)
        {
            case PageLifecycleChange.DocumentCommitted:
                events.Record(EventKind.Lifecycle, "navigated to", detail ?? Lifecycle.Url, Label);
                MarkNewDocument();
                ContextImpl.AddVisitedOrigin(detail ?? Lifecycle.Url);
                break;
            case PageLifecycleChange.SameDocumentNavigation:
                events.Record(EventKind.Lifecycle, "navigated within the document to", detail, Label);
                break;
            case PageLifecycleChange.DomContentLoaded:
                events.Record(EventKind.Lifecycle, "\"domcontentloaded\" event fired", null, Label);
                ContextImpl.BrowserImpl.Raise(() => DOMContentLoaded?.Invoke(this, this), events);
                break;
            case PageLifecycleChange.Load:
                events.Record(EventKind.Lifecycle, "\"load\" event fired", null, Label);
                ContextImpl.BrowserImpl.Raise(() => Load?.Invoke(this, this), events);
                ContextImpl.OnPageLoad(this);
                break;
            case PageLifecycleChange.NavigationFailed:
                events.Record(EventKind.Lifecycle, "navigation failed", detail, Label);
                break;
            case PageLifecycleChange.Closed:
                // Closed by the application, the browser or with the context.
                if (Interlocked.Exchange(ref closing, 1) == 0)
                {
                    RaiseClosed();
                }
                break;
        }
    }

    private void RaiseClosed()
    {
        ContextImpl.Events.Record(EventKind.Lifecycle, "page closed", closeReason, Label);
        FailSurroundingsWaiters();
        ReleaseNetwork();
        ContextImpl.OnPageClosed(this);
        ContextImpl.BrowserImpl.Raise(() => Close?.Invoke(this, this), ContextImpl.Events);
        closeDone.TrySetResult(true);
    }

    private static string Word(WaitUntilState state) => state switch
    {
        WaitUntilState.DOMContentLoaded => "domcontentloaded",
        WaitUntilState.NetworkIdle => "networkidle",
        WaitUntilState.Commit => "commit",
        _ => "load",
    };

    private static string Word(LoadState state) => state switch
    {
        LoadState.DOMContentLoaded => "domcontentloaded",
        LoadState.NetworkIdle => "networkidle",
        _ => "load",
    };

    private static string Shorten(string text)
    {
        text = text.Trim();
        return text.Length <= 120 ? text : text.Substring(0, 120) + "...";
    }
}
