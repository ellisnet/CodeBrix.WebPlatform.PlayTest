using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Protocols;

namespace CodeBrix.WebPlatform.PlayTest.Engine;

/// <summary>
/// The context's pages and surroundings (phase 5): pages the browser opened (popups) adopted with the context's
/// settings, the Page event and its waiters, dialogs of every page (the Dialog handlers of the context and of the page,
/// or the familiar default answer when nobody listens), downloads, and the context's temporary folder.
/// </summary>
internal sealed partial class BrowserContextImpl
{
    private readonly EventWaiters<IPage> pageWaiters = new EventWaiters<IPage>("page");
    private readonly List<DownloadImpl> downloads = new List<DownloadImpl>();
    private readonly HashSet<string> visitedOrigins = new HashSet<string>(StringComparer.Ordinal);
    private EventHandler<IDialog> dialogHandlers;
    private EventHandler<IDialog> dialogClosedHandlers;

    /// <inheritdoc/>
    public event EventHandler<IDialog> Dialog
    {
        add
        {
            lock (gate)
            {
                dialogHandlers += value;
            }
        }
        remove
        {
            lock (gate)
            {
                dialogHandlers -= value;
            }
        }
    }

    /// <inheritdoc/>
    public event EventHandler<IDialog> DialogClosed
    {
        add
        {
            lock (gate)
            {
                dialogClosedHandlers += value;
            }
        }
        remove
        {
            lock (gate)
            {
                dialogClosedHandlers -= value;
            }
        }
    }

    /// <inheritdoc/>
    public event EventHandler<IDownload> Download;

    /// <summary>The context's temporary folder (downloads, file payloads), removed when it closes.</summary>
    internal ContextFolders Folders { get; private set; }

    /// <summary>False when the context refuses downloads (AcceptDownloads = false).</summary>
    internal bool AcceptDownloads { get; private set; } = true;

    /// <summary>The origins the context's pages have shown (their localStorage belongs to a saved state).</summary>
    internal IReadOnlyCollection<string> VisitedOrigins
    {
        get
        {
            lock (gate)
            {
                return new List<string>(visitedOrigins);
            }
        }
    }

    /// <inheritdoc/>
    public Task<IPage> WaitForPageAsync(BrowserContextWaitForPageOptions options = default)
    {
        ThrowIfClosed();
        return pageWaiters.WaitAsync(options?.Predicate, Timeouts.ActionTimeout(options?.Timeout), WaiterClosedReason);
    }

    /// <inheritdoc/>
    public async Task<IPage> RunAndWaitForPageAsync(Func<Task> action, BrowserContextRunAndWaitForPageOptions options = default)
    {
        ArgumentNullException.ThrowIfNull(action);
        ThrowIfClosed();
        var waiting = pageWaiters.WaitAsync(options?.Predicate, Timeouts.ActionTimeout(options?.Timeout), WaiterClosedReason);
        try
        {
            await action().ConfigureAwait(false);
        }
        catch
        {
            _ = waiting.ContinueWith(t => _ = t.Exception, CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);
            throw;
        }
        return await waiting.ConfigureAwait(false);
    }

    /// <summary>
    /// Prepares the context's downloads folder and download behaviour (the familiar default accepts downloads), right
    /// after the context was created and before its first page.
    /// </summary>
    /// <param name="acceptDownloads">The AcceptDownloads option, or null for the default (accept).</param>
    /// <returns>The work.</returns>
    internal async Task SetUpDownloadsAsync(bool? acceptDownloads)
    {
        Folders = new ContextFolders(BrowserImpl.Backend.Process.Folder.FullPath);
        AcceptDownloads = acceptDownloads ?? true;
        var folder = AcceptDownloads ? Folders.CreateDownloads() : null;
        await BrowserImpl.Backend.SetDownloadBehaviorAsync(BackendContext, folder, CancellationToken.None).ConfigureAwait(false);
    }

    /// <summary>A page of this context was created (by NewPageAsync or adopted): waiters first, then the Page event.</summary>
    /// <param name="page">The page.</param>
    internal void AnnouncePage(PageImpl page)
    {
        pageWaiters.Publish(page);
        BrowserImpl.Raise(() => Page?.Invoke(this, page), Events);
    }

    /// <summary>
    /// Adopts a page the browser opened (a popup, a link to a new tab): it gets the context's settings and time limits
    /// (the back end applied the emulation before the page ran), joins <see cref="Pages"/>, and the Page event and its
    /// opener's Popup event are raised.
    /// </summary>
    /// <param name="backendPage">The new page.</param>
    /// <param name="opener">The page that opened it, or null.</param>
    internal void AdoptPage(BackendPage backendPage, PageImpl opener)
    {
        if (IsClosed)
        {
            return;
        }
        var page = new PageImpl(this, backendPage, "page " + Interlocked.Increment(ref pageNumber)) { OpenerImpl = opener };
        lock (gate)
        {
            pages.Add(page);
        }
        BrowserImpl.Track(page);
        if (Routes.Count > 0)
        {
            // The back end paused the popup's requests from its start; the page's state follows.
            _ = page.UpdateInterceptionAsync().ContinueWith(t => _ = t.Exception, CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);
        }
        Events.Record(EventKind.Lifecycle, "page opened by the browser", opener != null ? "opener " + opener.Label : "no opener", page.Label);
        AnnouncePage(page);
        opener?.OnPopup(page);
    }

    /// <summary>
    /// A dialog of one of the context's pages opened. With a Dialog handler on the context or the page, the handlers
    /// get it (context first, then page) and must answer it; with none, it is answered at once: dismissed, except
    /// beforeunload, which is accepted.
    /// </summary>
    /// <param name="page">The page.</param>
    /// <param name="backendDialog">The back end's dialog.</param>
    internal void OnDialogOpened(PageImpl page, BackendDialog backendDialog)
    {
        var dialog = new DialogImpl(page, backendDialog);
        page.NoteDialogOpened(dialog);
        EventHandler<IDialog> handlers;
        lock (gate)
        {
            handlers = dialogHandlers;
        }
        if (handlers == null && !page.HasDialogHandlers)
        {
            // Never awaited on the dispatch task: the answer is a protocol command.
            _ = dialog.AnswerByDefaultAsync().ContinueWith(t => Events.Record(EventKind.Lifecycle, "dialog default answer failed", t.Exception?.GetBaseException().Message, page.Label),
                CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);
            return;
        }
        BrowserImpl.Raise(() => handlers?.Invoke(this, dialog), Events);
        BrowserImpl.Raise(() => page.RaiseDialog(dialog), Events);
    }

    /// <summary>A dialog closed: the context's DialogClosed event, then the page's.</summary>
    /// <param name="dialog">The dialog.</param>
    internal void OnDialogClosed(DialogImpl dialog)
    {
        EventHandler<IDialog> handlers;
        lock (gate)
        {
            handlers = dialogClosedHandlers;
        }
        Events.Record(EventKind.Lifecycle, "dialog closed", dialog.Type, dialog.PageImpl.Label);
        BrowserImpl.Raise(() => handlers?.Invoke(this, dialog), Events);
        dialog.PageImpl.OnDialogClosed(dialog);
    }

    /// <summary>A download of one of the context's pages started.</summary>
    /// <param name="page">The page.</param>
    /// <param name="backendDownload">The back end's download.</param>
    /// <returns>The download.</returns>
    internal DownloadImpl OnDownloadStarted(PageImpl page, BackendDownload backendDownload)
    {
        var download = new DownloadImpl(page, backendDownload, AcceptDownloads);
        lock (gate)
        {
            downloads.Add(download);
        }
        page.OnDownload(download);
        return download;
    }

    /// <summary>Raises the context's Download event.</summary>
    /// <param name="download">The download.</param>
    internal void RaiseDownload(DownloadImpl download) => BrowserImpl.Raise(() => Download?.Invoke(this, download), Events);

    /// <summary>Records the origin of a document a page of the context showed.</summary>
    /// <param name="url">The document's address.</param>
    internal void AddVisitedOrigin(string url)
    {
        var origin = StorageStateOrigin.Normalize(url);
        if (origin == null)
        {
            return;
        }
        lock (gate)
        {
            visitedOrigins.Add(origin);
        }
    }

    /// <summary>
    /// Before the context closes: downloads still running are cancelled where the browser can cancel one, so the browser
    /// never disposes a context in the middle of writing a file (Edge 158 on Linux crashed doing that: the whole
    /// browser process ended at the next context it made). Failures are ignored: the context goes anyway.
    /// </summary>
    /// <returns>The cancellations.</returns>
    private async Task CancelRunningDownloadsAsync()
    {
        if (!BrowserImpl.Backend.Capabilities.Supports(Capability.CancelDownload))
        {
            return;
        }
        DownloadImpl[] running;
        lock (gate)
        {
            running = downloads.FindAll(d => !d.IsFinished).ToArray();
        }
        foreach (var download in running)
        {
            try
            {
                await download.CancelForCloseAsync().ConfigureAwait(false);
            }
            catch (PlayTestException)
            {
                // Ended meanwhile, or the browser refused: the context's closing ends it anyway.
            }
        }
    }

    /// <summary>After the context closed: pending waiters end, unfinished downloads are abandoned and the folder goes.</summary>
    private void ReleaseSurroundings()
    {
        pageWaiters.FailAll(Closed.Error(CloseReasonOrBrowsers()));
        ReleaseNetwork();
        DownloadImpl[] all;
        lock (gate)
        {
            all = downloads.ToArray();
        }
        foreach (var download in all)
        {
            download.Abandon();
            BrowserImpl.Forget(download);
        }
        var left = Folders?.Remove();
        if (left != null)
        {
            Events.Record(EventKind.Lifecycle, "context folder not removed", left, null);
        }
    }

    /// <summary>Removes the temporary folder of a context that could not be made.</summary>
    internal void DiscardFolders() => Folders?.Remove();

    private string WaiterClosedReason() => IsClosed ? CloseReasonOrBrowsers() ?? Closed.Message : null;
}
