using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace CodeBrix.WebPlatform.PlayTest.Engine;

/// <summary>
/// The page's stylesheets in flight, so that locators read a laid-out page. A CodeBrix.WebPlatform frontend (Rust,
/// WebAssembly) adds its stylesheet to the document as it first renders: for a moment the elements exist with the
/// browser's default layout, then the stylesheet arrives and moves them. A box read in that moment is a box the page
/// no longer has a few milliseconds later (a click there misses). Chromium usually withholds layout until such a
/// stylesheet has loaded (the first-paint wait of PageLifecycle covers that); Firefox lays the page out at once. So,
/// from the network events alone (no script), a locator waits while a stylesheet of the current document is loading
/// and for a short settling time after the last one arrived (the browser parses and applies it after the response).
/// </summary>
internal sealed partial class PageImpl
{
    /// <summary>How long after the last stylesheet response a locator still waits, for the browser to apply it.</summary>
    internal static readonly TimeSpan StylesheetSettleTime = TimeSpan.FromMilliseconds(100);

    /// <summary>The longest one locator call waits for stylesheets (a stylesheet that never ends does not block more).</summary>
    internal static readonly TimeSpan StylesheetWaitLimit = TimeSpan.FromSeconds(2);

    private readonly HashSet<string> stylesheetsLoading = new HashSet<string>(StringComparer.Ordinal);
    private DateTimeOffset stylesheetsSettleAt = DateTimeOffset.MinValue;
    private TaskCompletionSource<bool> stylesheetsChanged = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>True while a stylesheet of the current document is loading or was applied only just now.</summary>
    internal bool StylesheetsSettling
    {
        get
        {
            lock (networkGate)
            {
                return stylesheetsLoading.Count > 0 || DateTimeOffset.UtcNow < stylesheetsSettleAt;
            }
        }
    }

    /// <summary>
    /// Waits until no stylesheet of the current document is loading and the last one had its settling time. Returns at
    /// once in the usual case (nothing loading).
    /// </summary>
    /// <param name="limit">When the wait ends whatever is loading (<see cref="StylesheetWaitLimit"/> after the call began).</param>
    /// <param name="cancellationToken">Cancels the wait.</param>
    /// <returns>The wait.</returns>
    internal async Task WaitForStylesheetsAsync(DateTimeOffset limit, CancellationToken cancellationToken)
    {
        while (true)
        {
            Task change;
            TimeSpan wait;
            lock (networkGate)
            {
                var now = DateTimeOffset.UtcNow;
                if (now >= limit || (stylesheetsLoading.Count == 0 && now >= stylesheetsSettleAt))
                {
                    return;
                }
                change = stylesheetsChanged.Task;
                var until = stylesheetsLoading.Count > 0 ? limit : (stylesheetsSettleAt < limit ? stylesheetsSettleAt : limit);
                wait = until - now;
            }
            await Task.WhenAny(change, Task.Delay(wait, cancellationToken)).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
        }
    }

    /// <summary>A request started: a stylesheet is noted as loading.</summary>
    /// <param name="request">The request.</param>
    private void NoteStylesheetStarted(Network.RequestImpl request)
    {
        if (!string.Equals(request.ResourceType, "stylesheet", StringComparison.Ordinal))
        {
            return;
        }
        lock (networkGate)
        {
            stylesheetsLoading.Add(request.Data.Id);
        }
    }

    /// <summary>A request ended (finished or failed): a stylesheet starts its settling time.</summary>
    /// <param name="requestId">The request id.</param>
    private void NoteStylesheetEnded(string requestId)
    {
        TaskCompletionSource<bool> signal;
        lock (networkGate)
        {
            if (!stylesheetsLoading.Remove(requestId))
            {
                return;
            }
            stylesheetsSettleAt = DateTimeOffset.UtcNow + StylesheetSettleTime;
            signal = stylesheetsChanged;
            stylesheetsChanged = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        }
        signal.TrySetResult(true);
    }

    /// <summary>A new document: the old document's stylesheets are not waited for (their requests may never report an end).</summary>
    private void ResetStylesheets()
    {
        TaskCompletionSource<bool> signal;
        lock (networkGate)
        {
            stylesheetsLoading.Clear();
            stylesheetsSettleAt = DateTimeOffset.MinValue;
            signal = stylesheetsChanged;
            stylesheetsChanged = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        }
        signal.TrySetResult(true);
    }
}
