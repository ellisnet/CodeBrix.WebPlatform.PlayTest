using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Engine;
using CodeBrix.WebPlatform.PlayTest.Network;
using CodeBrix.WebPlatform.PlayTest.Protocols;

namespace CodeBrix.WebPlatform.PlayTest.Prerendering;

/// <summary>
/// The check of ONE page, in a tab of its own. Three things are read, all with what the library has for them and with no
/// script: the document AS THE SERVER SENT IT (the navigation response's body: an application can be attached before
/// anybody could look at the page, so the page itself cannot tell whether it ever carried the mark), the page's console,
/// and the page's elements.
/// </summary>
internal sealed class PrerenderedPageCheck
{
    private static readonly int[] Waits = { 0, 20, 50, 100, 100, 250 };

    private readonly PageImpl page;
    private readonly string address;
    private readonly string url;
    private readonly Deadline deadline;

    // Messages are kept from the event as well: the page itself keeps only its latest ones, and an application may write many.
    private readonly ConcurrentQueue<IConsoleMessage> signals = new ConcurrentQueue<IConsoleMessage>();

    private PrerenderedPageCheck(PageImpl page, string address, string url, Deadline deadline)
    {
        this.page = page;
        this.address = address;
        this.url = url;
        this.deadline = deadline;
    }

    /// <summary>
    /// Opens the address in a new page of the context and finds its outcome; the page is closed again. Whatever goes wrong
    /// with this one page is its outcome, so that the other pages keep theirs.
    /// </summary>
    /// <param name="context">The context.</param>
    /// <param name="address">The address, as the caller gave it.</param>
    /// <param name="url">The whole URL.</param>
    /// <param name="timeout">The page's time limit in milliseconds; 0 means none.</param>
    /// <returns>The result.</returns>
    /// <exception cref="PlayTestException">The browser or the context went away, so nothing can be said about any page.</exception>
    /// <exception cref="OperationCanceledException">The work was cancelled.</exception>
    public static async Task<PrerenderedPageResult> RunAsync(IBrowserContext context, string address, string url, float timeout)
    {
        try
        {
            return await OpenPageAsync(context, address, url, timeout).ConfigureAwait(false);
        }
        catch (TargetClosedException ex) when (!context.IsClosed)
        {
            return new PrerenderedPageResult(address, PrerenderOutcome.CouldNotBeOpened, "the page was closed while it was checked (" + FirstLine(ex.Message) + ")");
        }
        catch (Exception ex) when (!context.IsClosed && ex is not OperationCanceledException && ex is not ConnectionClosedException)
        {
            return new PrerenderedPageResult(address, PrerenderOutcome.CouldNotBeOpened, "the check of the page failed: " + FirstLine(ex.Message));
        }
    }

    private static async Task<PrerenderedPageResult> OpenPageAsync(IBrowserContext context, string address, string url, float timeout)
    {
        var page = (PageImpl)await context.NewPageAsync().ConfigureAwait(false);
        try
        {
            var check = new PrerenderedPageCheck(page, address, url, new Deadline(timeout));
            page.Console += check.OnConsole;
            return await page.RunAsync("prerenderCheck", url, _ => check.OpenAndWatchAsync()).ConfigureAwait(false);
        }
        finally
        {
            if (!context.IsClosed)
            {
                await page.CloseAsync().ConfigureAwait(false);
            }
        }
    }

    private async Task<PrerenderedPageResult> OpenAndWatchAsync()
    {
        string document;
        try
        {
            var response = await page.GotoAsync(url, new PageGotoOptions { WaitUntil = WaitUntilState.Commit, Timeout = deadline.Milliseconds }).ConfigureAwait(false);
            var problem = ProblemOf(response);
            if (problem != null)
            {
                return Result(PrerenderOutcome.CouldNotBeOpened, problem);
            }
            document = await response.TextAsync().WaitAsync(deadline.Remaining).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            return Result(PrerenderOutcome.CouldNotBeOpened, "the server did not send the page within " + Limit());
        }
        catch (PlayTestException ex) when (ex is not TargetClosedException && !page.IsClosed)
        {
            return Result(PrerenderOutcome.CouldNotBeOpened, FirstLine(ex.Message));
        }
        if (!AttachSignals.IsMarked(document))
        {
            return Result(PrerenderOutcome.NotPrerendered, "the document the server sent has no element with the attribute " + AttachSignals.Mark);
        }
        try
        {
            return await WatchAsync().ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is TimeoutException || ex is OperationCanceledException)
        {
            return await LateAsync().ConfigureAwait(false);
        }
        catch (PlayTestException ex) when (ex is not TargetClosedException && !page.IsClosed)
        {
            return Result(PrerenderOutcome.CouldNotBeOpened, "the page could not be read any more: " + FirstLine(ex.Message));
        }
    }

    /// <summary>Why the response is not a page the server prerendered under this address, or null.</summary>
    private static string ProblemOf(IResponse response)
    {
        if (response == null)
        {
            return "the browser reported no response";
        }
        if (response.Request?.RedirectedFrom != null)
        {
            return "the server redirected it to " + response.Url;
        }
        // 304: the browser has the page already and the server confirmed it. Firefox reports that status, Chrome and Edge 200.
        return response.Status is 200 or 304 ? null : "the server answered " + StatusOf(response);
    }

    private async Task<PrerenderedPageResult> WatchAsync()
    {
        // Until the whole document is parsed, an element that is not there yet would look like one whose mark is gone.
        await page.WaitForLoadStateAsync(LoadState.DOMContentLoaded, new PageWaitForLoadStateOptions { Timeout = deadline.Milliseconds == 0 ? 0 : Math.Max(1, (float)deadline.Remaining.TotalMilliseconds) }).ConfigureAwait(false);
        using var cancel = new CancellationTokenSource();
        if (deadline.Remaining != Timeout.InfiniteTimeSpan)
        {
            cancel.CancelAfter(deadline.Remaining);
        }
        bool gone = false;
        for (int attempt = 0; ; attempt++)
        {
            bool marked = await HasMarkAsync(cancel.Token).ConfigureAwait(false);
            var messages = await ConsoleAsync(cancel.Token).ConfigureAwait(false);
            if (Find(messages, "error", AttachSignals.StoppedPrefix) is { } stopped)
            {
                return Result(PrerenderOutcome.Stopped, stopped.Text.Trim());
            }
            if (!marked)
            {
                if (Find(messages, "warning", AttachSignals.DrawnAfreshPrefix) is { } redrawn)
                {
                    return Result(PrerenderOutcome.DrawnAfresh, ReasonIn(redrawn, AttachSignals.DrawnAfreshPrefix));
                }
                if (gone)
                {
                    return Result(PrerenderOutcome.Attached, null);
                }
                // The warning is written before the mark goes, but the two reach us on different ways through the browser:
                // "attached" is said only when a second look, a whole round trip later, finds no warning either.
                gone = true;
                continue;
            }
            gone = false;
            if (deadline.IsExpired)
            {
                return await LateAsync().ConfigureAwait(false);
            }
            await Backoff.WaitAsync(Waits, attempt, deadline).ConfigureAwait(false);
        }
    }

    private async Task<bool> HasMarkAsync(CancellationToken cancellationToken)
    {
        var snapshot = await page.Backend.GetDomSnapshotAsync(page.BackendPage, cancellationToken).ConfigureAwait(false);
        return snapshot.Document.DescendantElements().Any(e => e.HasAttribute(AttachSignals.Mark));
    }

    /// <summary>The page's console so far: what it keeps, and what the event brought.</summary>
    private async Task<IReadOnlyList<IConsoleMessage>> ConsoleAsync(CancellationToken cancellationToken)
    {
        await page.Backend.FlushEventsAsync(cancellationToken).ConfigureAwait(false);
        return signals.Concat(await page.ConsoleMessagesAsync().ConfigureAwait(false)).ToArray();
    }

    private void OnConsole(object sender, IConsoleMessage message)
    {
        if (message.Type is "warning" or "error")
        {
            signals.Enqueue(message);
        }
    }

    private static IConsoleMessage Find(IEnumerable<IConsoleMessage> messages, string type, string prefix)
        => messages.FirstOrDefault(m => m.Type == type && m.Text.TrimStart().StartsWith(prefix, StringComparison.Ordinal));

    /// <summary>What a console message of the application says after its fixed beginning.</summary>
    private static string ReasonIn(IConsoleMessage message, string prefix) => message.Text.Trim().Substring(prefix.Length).Trim();

    /// <summary>
    /// The time limit passed and the mark is still there. The reason is the application's own when its console has it, with
    /// whatever else the browser reported that may explain it: the application cannot tell a piece of its code that is lost
    /// from one that is slow, but the browser knows the file that did not arrive.
    /// </summary>
    private async Task<PrerenderedPageResult> LateAsync()
    {
        var messages = signals.Concat(await page.ConsoleMessagesAsync().ConfigureAwait(false)).ToArray();
        var reason = Find(messages, "warning", AttachSignals.StillWaitingPrefix) is { } waiting
            ? ReasonIn(waiting, AttachSignals.StillWaitingPrefix)
            : "the page was still waiting for its application after " + Limit();
        var seen = "";
        var errors = await page.PageErrorsAsync().ConfigureAwait(false);
        if (errors.Count > 0)
        {
            seen += "; the page reported the error: " + FirstLine(errors[0]);
        }
        if (messages.FirstOrDefault(m => m.Type == "error") is { } written)
        {
            seen += "; its console has the error: " + FirstLine(written.Text);
        }
        var requests = await page.RequestsAsync().ConfigureAwait(false);
        if (requests.OfType<RequestImpl>().FirstOrDefault(IsMissing) is { } missing)
        {
            seen += "; it did not get " + missing.Url + " (" + (missing.Failure ?? StatusOf(missing.ExistingResponse)) + ")";
        }
        return Result(PrerenderOutcome.NotAttachedInTime, seen.Length == 0 ? reason : reason.TrimEnd('.') + seen);
    }

    // A browser asks for /favicon.ico by itself, so a site without one is no clue.
    private static bool IsMissing(RequestImpl request)
        => (request.Failure != null || request.ExistingResponse?.Status >= 400) && !request.Url.EndsWith("/favicon.ico", StringComparison.Ordinal);

    private PrerenderedPageResult Result(PrerenderOutcome outcome, string reason) => new PrerenderedPageResult(address, outcome, reason);

    private string Limit() => deadline.Milliseconds.ToString("0.##", CultureInfo.InvariantCulture) + " ms";

    private static string StatusOf(IResponse response)
        => response.Status.ToString(CultureInfo.InvariantCulture) + (string.IsNullOrEmpty(response.StatusText) ? "" : " " + response.StatusText);

    private static string FirstLine(string text) => (text ?? "").Split('\n', 2)[0].Trim();
}
