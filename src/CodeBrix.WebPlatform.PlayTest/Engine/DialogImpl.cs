using System;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Protocols;

namespace CodeBrix.WebPlatform.PlayTest.Engine;

/// <summary>
/// <see cref="IDialog"/>: one JavaScript dialog of a page (alert, confirm, prompt, beforeunload). It is answered once,
/// by a handler of the Dialog event or, when no handler is attached, at once by the engine: dismissed, except
/// beforeunload, which is accepted so the page can go (the familiar default).
/// </summary>
internal sealed class DialogImpl : IDialog
{
    private readonly BackendDialog dialog;
    private int handled;
    private int closed;

    /// <summary>Wraps a dialog the back end reported.</summary>
    /// <param name="page">The page.</param>
    /// <param name="dialog">The back end's dialog.</param>
    public DialogImpl(PageImpl page, BackendDialog dialog)
    {
        PageImpl = page;
        this.dialog = dialog;
    }

    /// <inheritdoc/>
    public string Type => dialog.Type;

    /// <inheritdoc/>
    public string Message => dialog.Message;

    /// <inheritdoc/>
    public string DefaultValue => dialog.DefaultValue;

    /// <inheritdoc/>
    public IPage Page => PageImpl;

    /// <summary>The page.</summary>
    internal PageImpl PageImpl { get; }

    /// <summary>True once answered (by PlayTest or a handler).</summary>
    internal bool IsHandled => Volatile.Read(ref handled) != 0;

    /// <inheritdoc/>
    public Task AcceptAsync(string promptText = default) => AnswerAsync(true, Type == "prompt" ? promptText : null, "accept");

    /// <inheritdoc/>
    public Task DismissAsync() => AnswerAsync(false, null, "dismiss");

    /// <summary>The engine's own answer when nobody listens: beforeunload accepted, every other dialog dismissed.</summary>
    /// <returns>The work.</returns>
    internal Task AnswerByDefaultAsync() => Type == "beforeunload" ? AcceptAsync() : DismissAsync();

    /// <summary>Marks the dialog closed (answered, or closed by the browser) and raises DialogClosed once.</summary>
    internal void MarkClosed()
    {
        if (Interlocked.Exchange(ref closed, 1) == 0)
        {
            PageImpl.ContextImpl.OnDialogClosed(this);
        }
    }

    private async Task AnswerAsync(bool accept, string promptText, string verb)
    {
        if (Interlocked.Exchange(ref handled, 1) != 0)
        {
            throw new PlayTestException("Cannot " + verb + " dialog which is already handled!");
        }
        PageImpl.ContextImpl.Events.Record(EventKind.Lifecycle, "dialog " + (accept ? "accepted" : "dismissed"), Type + ": " + Message, PageImpl.Label);
        try
        {
            if (!PageImpl.IsClosed)
            {
                await PageImpl.Backend.HandleDialogAsync(dialog, accept, promptText, CancellationToken.None).ConfigureAwait(false);
            }
        }
        catch (PlayTestException) when (PageImpl.IsClosed || (accept && Type == "beforeunload"))
        {
            // The page went away with its dialog (an accepted beforeunload closes or leaves the page, and the answer
            // can come after the page's session ended).
        }
        finally
        {
            MarkClosed();
        }
    }
}
