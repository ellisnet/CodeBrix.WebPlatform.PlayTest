using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Emulation;
using CodeBrix.WebPlatform.PlayTest.Protocols;

namespace CodeBrix.WebPlatform.PlayTest.Engine;

/// <summary>
/// <see cref="IBrowserContext"/>: an isolated context (own cookies and storage) with its emulation settings,
/// its default time limits and its event stream. Its pages and surroundings are in
/// <c>BrowserContextImpl.Surroundings.cs</c>, cookies, saved state and permissions in
/// <c>BrowserContextImpl.State.cs</c>, its network, routes and console in <c>BrowserContextImpl.Network.cs</c>.
/// </summary>
internal sealed partial class BrowserContextImpl : IBrowserContext
{
    private readonly object gate = new object();
    private readonly List<PageImpl> pages = new List<PageImpl>();
    private readonly TaskCompletionSource<bool> closeDone = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
    private int pageNumber;
    private int closing;
    private string closeReason;

    /// <summary>Wraps a created back-end context.</summary>
    /// <param name="browser">The browser.</param>
    /// <param name="backendContext">The back-end context.</param>
    /// <param name="settings">The context's emulation settings.</param>
    /// <param name="baseUrl">The base URL for relative addresses, or null.</param>
    public BrowserContextImpl(BrowserImpl browser, BackendContext backendContext, EmulationSettings settings, string baseUrl)
    {
        BrowserImpl = browser;
        BackendContext = backendContext;
        Settings = settings;
        BaseUrl = baseUrl;
        Timeouts = new TimeoutSettings(null);
        Events = new EventStream();
        Created = DateTimeOffset.UtcNow;
        // The test whose flow made the context owns it (its evidence shows the context's pages).
        Number = Evidence.TestScopes.OnContextCreated(this);
    }

    /// <summary>When the context was made.</summary>
    internal DateTimeOffset Created { get; }

    /// <summary>The context's number within the process, for evidence reports.</summary>
    internal int Number { get; }

    /// <summary>The test scope that owns the context, or null while none has claimed it.</summary>
    internal Evidence.TestScope Owner { get; set; }

    /// <summary>True when <see cref="Owner"/> made the context or acted on it; false when it took it by time only.</summary>
    internal bool OwnerIsCertain { get; set; }

    /// <inheritdoc/>
    public event EventHandler<IBrowserContext> Close;

    /// <inheritdoc/>
    public event EventHandler<IPage> Page;

    /// <inheritdoc/>
    public event EventHandler<IPage> PageClose;

    /// <inheritdoc/>
    public event EventHandler<IPage> PageLoad;

    /// <inheritdoc/>
    public IBrowser Browser => BrowserImpl;

    /// <summary>The browser.</summary>
    internal BrowserImpl BrowserImpl { get; }

    /// <summary>The back-end context.</summary>
    internal BackendContext BackendContext { get; }

    /// <summary>The emulation settings every page starts with.</summary>
    internal EmulationSettings Settings { get; }

    /// <summary>The base URL for relative addresses, or null.</summary>
    internal string BaseUrl { get; }

    /// <summary>The context's default time limits.</summary>
    internal TimeoutSettings Timeouts { get; }

    /// <summary>The record of everything done in this context (plan 5.7).</summary>
    internal EventStream Events { get; }

    /// <summary>True when the page's selector-string shortcuts (<c>IPage.ClickAsync(selector)</c>, ...) are strict, as locators are.</summary>
    internal bool StrictSelectors { get; init; }

    /// <summary>The page this context was created for by <see cref="IBrowser.NewPageAsync"/>, or null.</summary>
    internal PageImpl OwnerPage { get; set; }

    /// <summary>The reason given when the context was closed, or null.</summary>
    internal string CloseReason => closeReason;

    /// <inheritdoc/>
    public bool IsClosed => Volatile.Read(ref closing) != 0 || BrowserImpl.IsClosed;

    /// <inheritdoc/>
    public IReadOnlyList<IPage> Pages
    {
        get
        {
            lock (gate)
            {
                return pages.ToArray();
            }
        }
    }

    /// <inheritdoc/>
    public async Task<IPage> NewPageAsync()
    {
        ThrowIfClosed();
        if (OwnerPage != null)
        {
            throw new PlayTestException("This context was created by IBrowser.NewPageAsync for one page; use IBrowser.NewContextAsync for a context that holds several pages.");
        }
        using var action = Events.Begin("browserContext.newPage", null, null);
        await BrowserImpl.PauseAsync().ConfigureAwait(false);
        try
        {
            var backendPage = await BrowserImpl.Backend.CreatePageAsync(BackendContext, CancellationToken.None).ConfigureAwait(false);
            var page = new PageImpl(this, backendPage, "page " + Interlocked.Increment(ref pageNumber));
            lock (gate)
            {
                pages.Add(page);
            }
            BrowserImpl.Track(page);
            if (Routes.Count > 0)
            {
                // The context's routes see the page's first request.
                await page.UpdateInterceptionAsync().ConfigureAwait(false);
            }
            action.Succeed(page.Label);
            AnnouncePage(page);
            return page;
        }
        catch (Exception ex)
        {
            action.Fail(ex);
            if (ex is PlayTestException && IsClosed)
            {
                throw Closed.Error(CloseReasonOrBrowsers(), ex);
            }
            throw;
        }
    }

    /// <inheritdoc/>
    public async Task CloseAsync(BrowserContextCloseOptions options = default)
    {
        if (Interlocked.Exchange(ref closing, 1) != 0)
        {
            await closeDone.Task.ConfigureAwait(false);
            return;
        }
        closeReason = options?.Reason;
        using var action = Events.Begin("browserContext.close", null, null);
        try
        {
            if (!BrowserImpl.IsClosed && !BackendContext.IsClosed)
            {
                // Keys and buttons a test left held are released first, so none leaks into what follows.
                foreach (var held in Pages)
                {
                    await ((PageImpl)held).ReleaseInputAsync().ConfigureAwait(false);
                }
            }
            foreach (var page in TakePages())
            {
                page.MarkClosed(closeReason);
            }
            if (!BrowserImpl.IsClosed && !BackendContext.IsClosed)
            {
                await CancelRunningDownloadsAsync().ConfigureAwait(false);
                try
                {
                    await BrowserImpl.Backend.CloseContextAsync(BackendContext, CancellationToken.None).ConfigureAwait(false);
                }
                catch (PlayTestException) when (BrowserImpl.IsClosed)
                {
                    // The browser went away meanwhile: the context went with it.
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
            ReleaseSurroundings();
            BrowserImpl.Remove(this);
            BrowserImpl.Raise(() => Close?.Invoke(this, this), Events);
            closeDone.TrySetResult(true);
        }
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync() => await CloseAsync().ConfigureAwait(false);

    /// <inheritdoc/>
    public void SetDefaultNavigationTimeout(float timeout) => Timeouts.SetDefaultNavigationTimeout(timeout);

    /// <inheritdoc/>
    public void SetDefaultTimeout(float timeout) => Timeouts.SetDefaultTimeout(timeout);

    /// <summary>Marks the context closed without protocol work (its browser closed or went away).</summary>
    /// <param name="reason">The reason, or null.</param>
    internal void MarkClosed(string reason)
    {
        if (Interlocked.Exchange(ref closing, 1) != 0)
        {
            return;
        }
        closeReason = reason;
        foreach (var page in TakePages())
        {
            page.MarkClosed(reason);
        }
        ReleaseSurroundings();
        BrowserImpl.Remove(this);
        Events.Record(EventKind.Lifecycle, "browserContext.closed", reason, null);
        BrowserImpl.Raise(() => Close?.Invoke(this, this), Events);
        closeDone.TrySetResult(true);
    }

    /// <summary>A page of this context closed: forget it and raise the context's page-close event.</summary>
    /// <param name="page">The page.</param>
    internal void OnPageClosed(PageImpl page)
    {
        lock (gate)
        {
            pages.Remove(page);
        }
        BrowserImpl.Untrack(page);
        BrowserImpl.Raise(() => PageClose?.Invoke(this, page), Events);
    }

    /// <summary>A page of this context fired its load event.</summary>
    /// <param name="page">The page.</param>
    internal void OnPageLoad(PageImpl page) => BrowserImpl.Raise(() => PageLoad?.Invoke(this, page), Events);

    /// <summary>Throws the familiar closed-target failure when the context is closed.</summary>
    internal void ThrowIfClosed()
    {
        if (IsClosed)
        {
            throw Closed.Error(CloseReasonOrBrowsers());
        }
    }

    /// <summary>The context's close reason, else the browser's.</summary>
    /// <returns>The reason, or null.</returns>
    internal string CloseReasonOrBrowsers() => closeReason ?? BrowserImpl.CloseReason;

    private PageImpl[] TakePages()
    {
        lock (gate)
        {
            var all = pages.ToArray();
            pages.Clear();
            return all;
        }
    }
}
