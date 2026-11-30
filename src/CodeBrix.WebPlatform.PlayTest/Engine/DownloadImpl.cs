using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Protocols;

namespace CodeBrix.WebPlatform.PlayTest.Engine;

/// <summary>
/// <see cref="IDownload"/>: one download of a page. The browser writes the file into the context's downloads folder
/// (removed when the context closes); every member that needs the file waits until the download has ended.
/// </summary>
internal sealed class DownloadImpl : IDownload
{
    /// <summary>The failure of every download of a context made with AcceptDownloads = false.</summary>
    public const string NotAcceptedMessage = "Pass { acceptDownloads: true } when you are creating your browser context.";

    private readonly BackendDownload download;
    private readonly bool accepted;
    private readonly TaskCompletionSource<string> finished = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
    private string path;
    private string failure;
    private int deleted;

    /// <summary>Wraps a download the back end reported.</summary>
    /// <param name="page">The page it started from.</param>
    /// <param name="download">The back end's download.</param>
    /// <param name="accepted">False when the context refuses downloads (AcceptDownloads = false).</param>
    public DownloadImpl(PageImpl page, BackendDownload download, bool accepted)
    {
        PageImpl = page;
        this.download = download;
        this.accepted = accepted;
        path = download.ExpectedPath;
    }

    /// <inheritdoc/>
    public IPage Page => PageImpl;

    /// <summary>The page.</summary>
    internal PageImpl PageImpl { get; }

    /// <summary>The protocol's id.</summary>
    internal string Id => download.Id;

    /// <inheritdoc/>
    public string SuggestedFilename => download.SuggestedFilename;

    /// <inheritdoc/>
    public string Url => download.Url;

    /// <summary>True once the download ended.</summary>
    internal bool IsFinished => finished.Task.IsCompleted;

    /// <inheritdoc/>
    public async Task<string> FailureAsync()
    {
        await finished.Task.ConfigureAwait(false);
        return failure;
    }

    /// <inheritdoc/>
    public async Task<string> PathAsync()
    {
        var file = await FileAsync().ConfigureAwait(false);
        return file;
    }

    /// <inheritdoc/>
    public async Task SaveAsAsync(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        var file = await FileAsync().ConfigureAwait(false);
        var target = Path.GetFullPath(path);
        var folder = Path.GetDirectoryName(target);
        if (!string.IsNullOrEmpty(folder))
        {
            Directory.CreateDirectory(folder);
        }
        File.Copy(file, target, overwrite: true);
    }

    /// <inheritdoc/>
    public async Task<Stream> CreateReadStreamAsync()
    {
        var file = await FileAsync().ConfigureAwait(false);
        return new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 4096, useAsync: true);
    }

    /// <inheritdoc/>
    public async Task DeleteAsync()
    {
        await finished.Task.ConfigureAwait(false);
        Interlocked.Exchange(ref deleted, 1);
        var file = Volatile.Read(ref path);
        if (failure == null && file != null && File.Exists(file))
        {
            File.Delete(file);
        }
    }

    /// <inheritdoc/>
    public async Task CancelAsync()
    {
        if (IsFinished)
        {
            // Cancelling a download that has ended does nothing.
            return;
        }
        await PageImpl.Backend.CancelDownloadAsync(PageImpl.ContextImpl.BackendContext, download.Id, CancellationToken.None).ConfigureAwait(false);
    }

    /// <summary>The back end reported the end of the download.</summary>
    /// <param name="completed">True when the file is complete.</param>
    /// <param name="filePath">Where the browser saved it, when it says.</param>
    internal void Finish(bool completed, string filePath)
    {
        if (finished.Task.IsCompleted)
        {
            // Already ended (abandoned when its context closed): the first outcome stands.
            return;
        }
        if (!string.IsNullOrEmpty(filePath))
        {
            Volatile.Write(ref path, filePath);
        }
        failure = !accepted ? NotAcceptedMessage : completed ? null : "canceled";
        finished.TrySetResult(failure);
    }

    /// <summary>
    /// The context is closing while the download runs: it ends as abandoned (the closed-context failure, as before), and
    /// the browser is told to stop writing it.
    /// </summary>
    /// <returns>The cancellation.</returns>
    internal async Task CancelForCloseAsync()
    {
        if (IsFinished)
        {
            return;
        }
        Abandon();
        await PageImpl.Backend.CancelDownloadAsync(PageImpl.ContextImpl.BackendContext, download.Id, CancellationToken.None).ConfigureAwait(false);
    }

    /// <summary>The context closed before the download ended.</summary>
    internal void Abandon()
    {
        if (!finished.Task.IsCompleted)
        {
            failure = Closed.Message;
            finished.TrySetResult(failure);
        }
    }

    private async Task<string> FileAsync()
    {
        await finished.Task.ConfigureAwait(false);
        if (failure != null)
        {
            throw new PlayTestException(failure);
        }
        if (Volatile.Read(ref deleted) != 0)
        {
            throw new PlayTestException("File already deleted. Save before deleting.");
        }
        var file = Volatile.Read(ref path);
        if (file == null || !File.Exists(file))
        {
            throw new PlayTestException("The downloaded file is gone (" + (file ?? "no path") + "); its context may have been closed.");
        }
        return file;
    }
}
