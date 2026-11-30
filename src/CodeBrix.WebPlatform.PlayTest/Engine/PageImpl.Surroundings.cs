using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Protocols;

namespace CodeBrix.WebPlatform.PlayTest.Engine;

/// <summary>
/// The page's surroundings (phase 5): its popups and opener, its dialogs, its file choosers and file inputs, its
/// downloads. Events arrive from the back end on the protocol's dispatch task; waiters are served first, then the
/// public event is raised on the event queue.
/// </summary>
internal sealed partial class PageImpl
{
    private readonly object surroundingsGate = new object();
    private readonly EventWaiters<IPage> popupWaiters = new EventWaiters<IPage>("popup");
    private readonly EventWaiters<IDownload> downloadWaiters = new EventWaiters<IDownload>("download");
    private readonly EventWaiters<IFileChooser> fileChooserWaiters = new EventWaiters<IFileChooser>("filechooser");
    private readonly ConcurrentDictionary<ActionScope, byte> actionsInFlight = new ConcurrentDictionary<ActionScope, byte>();
    private readonly List<DialogImpl> openDialogs = new List<DialogImpl>();
    private EventHandler<IDialog> dialogHandlers;
    private EventHandler<IDialog> dialogClosedHandlers;
    private EventHandler<IFileChooser> fileChooserHandlers;
    private bool fileChoosersIntercepted;
    private Task interception = Task.CompletedTask;

    /// <inheritdoc/>
    public event EventHandler<IDialog> Dialog
    {
        add
        {
            lock (surroundingsGate)
            {
                dialogHandlers += value;
            }
        }
        remove
        {
            lock (surroundingsGate)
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
            lock (surroundingsGate)
            {
                dialogClosedHandlers += value;
            }
        }
        remove
        {
            lock (surroundingsGate)
            {
                dialogClosedHandlers -= value;
            }
        }
    }

    /// <inheritdoc/>
    public event EventHandler<IDownload> Download;

    /// <inheritdoc/>
    public event EventHandler<IFileChooser> FileChooser
    {
        add
        {
            lock (surroundingsGate)
            {
                fileChooserHandlers += value;
            }
            UpdateFileChooserInterception();
        }
        remove
        {
            lock (surroundingsGate)
            {
                fileChooserHandlers -= value;
            }
            UpdateFileChooserInterception();
        }
    }

    /// <inheritdoc/>
    public event EventHandler<IPage> Popup;

    /// <summary>The page that opened this one (a popup opened by script or by a link), or null.</summary>
    internal PageImpl OpenerImpl { get; set; }

    /// <summary>True when a Dialog handler is attached to this page.</summary>
    internal bool HasDialogHandlers
    {
        get
        {
            lock (surroundingsGate)
            {
                return dialogHandlers != null;
            }
        }
    }

    /// <inheritdoc/>
    public Task<IPage> OpenerAsync()
    {
        var opener = OpenerImpl;
        return Task.FromResult<IPage>(opener != null && !opener.IsClosed ? opener : null);
    }

    /// <inheritdoc/>
    public Task<IPage> WaitForPopupAsync(PageWaitForPopupOptions options = default)
        => WaitAsync(popupWaiters, "page.waitForPopup", options?.Predicate, options?.Timeout);

    /// <inheritdoc/>
    public Task<IPage> RunAndWaitForPopupAsync(Func<Task> action, PageRunAndWaitForPopupOptions options = default)
        => RunAndWaitAsync(popupWaiters, "page.waitForPopup", action, options?.Predicate, options?.Timeout);

    /// <inheritdoc/>
    public Task<IDownload> WaitForDownloadAsync(PageWaitForDownloadOptions options = default)
        => WaitAsync(downloadWaiters, "page.waitForDownload", options?.Predicate, options?.Timeout);

    /// <inheritdoc/>
    public Task<IDownload> RunAndWaitForDownloadAsync(Func<Task> action, PageRunAndWaitForDownloadOptions options = default)
        => RunAndWaitAsync(downloadWaiters, "page.waitForDownload", action, options?.Predicate, options?.Timeout);

    /// <inheritdoc/>
    public Task<IFileChooser> WaitForFileChooserAsync(PageWaitForFileChooserOptions options = default)
        => WaitAsync(fileChooserWaiters, "page.waitForFileChooser", options?.Predicate, options?.Timeout);

    /// <inheritdoc/>
    public async Task<IFileChooser> RunAndWaitForFileChooserAsync(Func<Task> action, PageRunAndWaitForFileChooserOptions options = default)
    {
        ArgumentNullException.ThrowIfNull(action);
        ThrowIfClosed();
        var waiting = fileChooserWaiters.WaitAsync(options?.Predicate, Timeouts.ActionTimeout(options?.Timeout), WaiterClosedReason);
        // The chooser must be intercepted before the action opens it.
        await CurrentInterception().ConfigureAwait(false);
        return await FinishRunAndWaitAsync(waiting, action, "page.waitForFileChooser").ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public Task SetInputFilesAsync(string selector, string files, PageSetInputFilesOptions options = default)
        => Shortcut(selector, options?.Strict).SetInputFilesCoreAsync("page.setInputFiles", InputFiles.FromPaths(new[] { files }), options?.Timeout);

    /// <inheritdoc/>
    public Task SetInputFilesAsync(string selector, IEnumerable<string> files, PageSetInputFilesOptions options = default)
        => Shortcut(selector, options?.Strict).SetInputFilesCoreAsync("page.setInputFiles", InputFiles.FromPaths(files), options?.Timeout);

    /// <inheritdoc/>
    public Task SetInputFilesAsync(string selector, FilePayload files, PageSetInputFilesOptions options = default)
        => Shortcut(selector, options?.Strict).SetInputFilesCoreAsync("page.setInputFiles", InputFiles.FromPayloads(new[] { files }), options?.Timeout);

    /// <inheritdoc/>
    public Task SetInputFilesAsync(string selector, IEnumerable<FilePayload> files, PageSetInputFilesOptions options = default)
        => Shortcut(selector, options?.Strict).SetInputFilesCoreAsync("page.setInputFiles", InputFiles.FromPayloads(files), options?.Timeout);

    // ------------------------------------------------------------------ from the back end (dispatch task)

    /// <summary>A page this page opened was adopted: waiters first, then the Popup event.</summary>
    /// <param name="popup">The popup.</param>
    internal void OnPopup(PageImpl popup)
    {
        ContextImpl.Events.Record(EventKind.Lifecycle, "popup opened", popup.Label, Label);
        popupWaiters.Publish(popup);
        ContextImpl.BrowserImpl.Raise(() => Popup?.Invoke(this, popup), ContextImpl.Events);
    }

    /// <summary>A dialog of this page opened: every action in flight on the page notes it in its call log.</summary>
    /// <param name="dialog">The dialog.</param>
    internal void NoteDialogOpened(DialogImpl dialog)
    {
        lock (surroundingsGate)
        {
            openDialogs.Add(dialog);
        }
        ContextImpl.Events.Record(EventKind.Lifecycle, "dialog opened", dialog.Type + ": " + dialog.Message, Label);
        // The shared action path's watch: an action that opened a dialog (a click, a key, an evaluation) does not end
        // until the dialog is answered (on Firefox not even its input command answers), so its call log says why.
        foreach (var action in actionsInFlight.Keys)
        {
            action.Step("  a " + dialog.Type + " dialog opened (\"" + dialog.Message + "\"); the page waits until it is accepted or dismissed");
        }
    }

    /// <summary>Raises the page's Dialog event.</summary>
    /// <param name="dialog">The dialog.</param>
    internal void RaiseDialog(DialogImpl dialog)
    {
        EventHandler<IDialog> handlers;
        lock (surroundingsGate)
        {
            handlers = dialogHandlers;
        }
        handlers?.Invoke(this, dialog);
    }

    /// <summary>A dialog of this page closed: raises the page's DialogClosed event.</summary>
    /// <param name="dialog">The dialog.</param>
    internal void OnDialogClosed(DialogImpl dialog)
    {
        EventHandler<IDialog> handlers;
        lock (surroundingsGate)
        {
            openDialogs.Remove(dialog);
            handlers = dialogClosedHandlers;
        }
        ContextImpl.BrowserImpl.Raise(() => handlers?.Invoke(this, dialog), ContextImpl.Events);
    }

    /// <summary>The browser closed the page's dialogs by itself.</summary>
    internal void OnDialogsClosedByBrowser()
    {
        DialogImpl[] open;
        lock (surroundingsGate)
        {
            open = openDialogs.ToArray();
        }
        foreach (var dialog in open)
        {
            dialog.MarkClosed();
        }
    }

    /// <summary>A file input of this page opened its chooser.</summary>
    /// <param name="chooser">The back end's chooser.</param>
    internal void OnFileChooserOpened(BackendFileChooser chooser)
    {
        EventHandler<IFileChooser> handlers;
        lock (surroundingsGate)
        {
            handlers = fileChooserHandlers;
        }
        if (handlers == null && fileChooserWaiters.Count == 0)
        {
            return;
        }
        var fileChooser = new FileChooserImpl(this, chooser);
        ContextImpl.Events.Record(EventKind.Lifecycle, "file chooser opened", chooser.IsMultiple ? "multiple" : "single", Label);
        fileChooserWaiters.Publish(fileChooser);
        ContextImpl.BrowserImpl.Raise(() => handlers?.Invoke(this, fileChooser), ContextImpl.Events);
    }

    /// <summary>A download of this page started: waiters first, then the page's and the context's Download events.</summary>
    /// <param name="download">The download.</param>
    internal void OnDownload(DownloadImpl download)
    {
        ContextImpl.Events.Record(EventKind.Lifecycle, "download started", download.Url, Label);
        downloadWaiters.Publish(download);
        ContextImpl.BrowserImpl.Raise(() => Download?.Invoke(this, download), ContextImpl.Events);
        ContextImpl.RaiseDownload(download);
    }

    /// <summary>Ends every waiter of the page (it closed).</summary>
    private void FailSurroundingsWaiters()
    {
        var error = Closed.Error(CloseReason());
        popupWaiters.FailAll(error);
        downloadWaiters.FailAll(error);
        fileChooserWaiters.FailAll(error);
    }

    /// <summary>Registers an action in flight, for the dialog watch; dispose the result when it ends.</summary>
    /// <param name="action">The action.</param>
    /// <returns>The registration.</returns>
    private IDisposable TrackAction(ActionScope action)
    {
        actionsInFlight.TryAdd(action, 0);
        return new ActionRegistration(actionsInFlight, action);
    }

    private string WaiterClosedReason() => IsClosed ? CloseReason() ?? Closed.Message : null;

    private Task CurrentInterception()
    {
        lock (surroundingsGate)
        {
            return interception;
        }
    }

    private void UpdateFileChooserInterception()
    {
        lock (surroundingsGate)
        {
            bool wanted = fileChooserHandlers != null || fileChooserWaiters.Count > 0;
            if (wanted == fileChoosersIntercepted || IsClosed)
            {
                return;
            }
            fileChoosersIntercepted = wanted;
            // Sent at once (protocol commands of one page are handled in order), so a click after this call finds the
            // chooser intercepted.
            var previous = interception;
            interception = SetInterceptionAsync(previous, wanted);
        }
    }

    private async Task SetInterceptionAsync(Task previous, bool wanted)
    {
        try
        {
            await previous.ConfigureAwait(false);
            await Backend.SetFileChooserInterceptedAsync(BackendPage, wanted, CancellationToken.None).ConfigureAwait(false);
        }
        catch (PlayTestException) when (IsClosed)
        {
            // The page went away.
        }
    }

    private Task<T> WaitAsync<T>(EventWaiters<T> waiters, string name, Func<T, bool> predicate, float? timeout) where T : class
    {
        ThrowIfClosed();
        ContextImpl.Events.Record(EventKind.Lifecycle, name, null, Label);
        return waiters.WaitAsync(predicate, Timeouts.ActionTimeout(timeout), WaiterClosedReason);
    }

    private Task<T> RunAndWaitAsync<T>(EventWaiters<T> waiters, string name, Func<Task> action, Func<T, bool> predicate, float? timeout) where T : class
    {
        ArgumentNullException.ThrowIfNull(action);
        ThrowIfClosed();
        var waiting = waiters.WaitAsync(predicate, Timeouts.ActionTimeout(timeout), WaiterClosedReason);
        return FinishRunAndWaitAsync(waiting, action, name);
    }

    private async Task<T> FinishRunAndWaitAsync<T>(Task<T> waiting, Func<Task> action, string name) where T : class
    {
        ContextImpl.Events.Record(EventKind.Lifecycle, name, null, Label);
        try
        {
            await action().ConfigureAwait(false);
        }
        catch
        {
            // The action's failure is the one to report; the waiter ends by itself.
            _ = waiting.ContinueWith(t => _ = t.Exception, CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);
            throw;
        }
        return await waiting.ConfigureAwait(false);
    }

    private sealed class ActionRegistration : IDisposable
    {
        private readonly ConcurrentDictionary<ActionScope, byte> registry;
        private readonly ActionScope action;

        public ActionRegistration(ConcurrentDictionary<ActionScope, byte> registry, ActionScope action)
        {
            this.registry = registry;
            this.action = action;
        }

        public void Dispose() => registry.TryRemove(action, out _);
    }
}
