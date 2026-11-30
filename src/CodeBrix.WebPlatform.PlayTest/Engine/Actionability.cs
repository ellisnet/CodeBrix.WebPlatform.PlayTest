using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Protocols;
using CodeBrix.WebPlatform.PlayTest.Selectors;

namespace CodeBrix.WebPlatform.PlayTest.Engine;

/// <summary>What one attempt of an action came to: done, or the reason to try again.</summary>
internal readonly struct AttemptResult
{
    private AttemptResult(bool done, string retryReason)
    {
        Done = done;
        RetryReason = retryReason;
    }

    /// <summary>The action finished.</summary>
    public static AttemptResult Finished => new AttemptResult(true, null);

    /// <summary>True when the action finished.</summary>
    public bool Done { get; }

    /// <summary>Why the attempt must be repeated (for the call log).</summary>
    public string RetryReason { get; }

    /// <summary>The attempt must be repeated.</summary>
    /// <param name="reason">Why.</param>
    /// <returns>The result.</returns>
    public static AttemptResult Retry(string reason) => new AttemptResult(false, reason);
}

/// <summary>Everything one attempt has: the resolution, the element, its node, the attempt number, the cancellation.</summary>
internal sealed class Attempt
{
    /// <summary>The resolution.</summary>
    public LocatorImpl.Resolution Resolution { get; init; }

    /// <summary>The element.</summary>
    public BackendElement Element { get; init; }

    /// <summary>The attempt number (0 for the first).</summary>
    public int Number { get; init; }

    /// <summary>Cancelled at the deadline.</summary>
    public CancellationToken Token { get; init; }

    /// <summary>The action's record.</summary>
    public ActionScope Action { get; init; }
}

/// <summary>How a pointer action targets its element.</summary>
internal sealed class PointerOptions
{
    /// <summary>Skip the actionability checks (visible, enabled, stable, receives events).</summary>
    public bool Force { get; init; }

    /// <summary>Check everything but do not act.</summary>
    public bool Trial { get; init; }

    /// <summary>A point relative to the element's padding box, or null for the centre of its first visible box.</summary>
    public Position Position { get; init; }

    /// <summary>Do not scroll (the element must already be in view).</summary>
    public bool NoScroll { get; init; }

    /// <summary>Wait for the element to be enabled as well.</summary>
    public bool WaitForEnabled { get; init; } = true;
}

// The rules follow packages/playwright-core/src/server/dom.ts of microsoft/playwright at v1.65.1 (_retryAction,
// _retryPointerAction, _performPointerAction).
/// <summary>
/// The actionability and auto-waiting rules of the familiar library: an action resolves
/// its locator (strictly) and checks its element - attached, visible, enabled (when the action needs it), stable
/// (the same box in two reads one frame apart) and receiving events at the action point - scrolls it into view,
/// and only then acts with real input; any check that fails is retried after 0, 20, 100, 100, then 500 ms until the
/// time limit, and the call log says why.
/// </summary>
internal static class Actionability
{
    /// <summary>How long the stability check waits between its two box reads (about one frame).</summary>
    public static readonly TimeSpan FrameInterval = TimeSpan.FromMilliseconds(16);

    /// <summary>Runs an action on the locator's one element, attempt after attempt.</summary>
    /// <param name="locator">The locator.</param>
    /// <param name="action">The action's record.</param>
    /// <param name="actionName">The action in words ("click").</param>
    /// <param name="timeout">The call's Timeout option, or null.</param>
    /// <param name="trial">True for a trial run (for the call log).</param>
    /// <param name="attempt">One attempt.</param>
    /// <returns>The work.</returns>
    public static async Task RunAsync(LocatorImpl locator, ActionScope action, string actionName, float? timeout, bool trial, Func<Attempt, Task<AttemptResult>> attempt)
    {
        var page = locator.PageImpl;
        var deadline = new Deadline(page.Timeouts.ActionTimeout(timeout));
        using var cancel = new CancellationTokenSource();
        if (deadline.Remaining != System.Threading.Timeout.InfiniteTimeSpan)
        {
            cancel.CancelAfter(deadline.Remaining);
        }
        string suffix = trial ? " (trial run)" : "";
        bool waitingLogged = false;
        string lastResolved = null;
        int actionAttempt = 0;
        for (int round = 0; ; round++)
        {
            page.ThrowIfClosed();
            try
            {
                var resolution = await locator.ResolveAsync(cancel.Token).ConfigureAwait(false);
                var node = locator.Single(resolution);
                if (node == null)
                {
                    if (!waitingLogged)
                    {
                        action.Step("waiting for " + locator.Display);
                        waitingLogged = true;
                    }
                }
                else
                {
                    var described = node.Describe();
                    if (described != lastResolved)
                    {
                        action.Step("  locator resolved to " + described);
                        lastResolved = described;
                    }
                    action.Step(actionAttempt == 0 ? "attempting " + actionName + " action" + suffix : "retrying " + actionName + " action" + suffix + ", attempt #" + (actionAttempt + 1).ToString(CultureInfo.InvariantCulture));
                    var result = await attempt(new Attempt
                    {
                        Resolution = resolution,
                        Element = locator.Element(node),
                        Number = actionAttempt,
                        Token = cancel.Token,
                        Action = action,
                    }).ConfigureAwait(false);
                    actionAttempt++;
                    if (result.Done)
                    {
                        return;
                    }
                    action.Step("  " + result.RetryReason);
                }
            }
            catch (OperationCanceledException) when (cancel.IsCancellationRequested)
            {
                throw deadline.Expired(locator.Display, action.CallLog());
            }
            catch (StaleElementException)
            {
                action.Step("  element was detached from the DOM, retrying");
            }
            if (deadline.IsExpired)
            {
                throw deadline.Expired(locator.Display, action.CallLog());
            }
            if (actionAttempt > 0)
            {
                await Backoff.WaitAsync(Backoff.ActionWaits, actionAttempt - 1, deadline).ConfigureAwait(false);
            }
            else
            {
                await Backoff.WaitAsync(Backoff.ElementWaits, round, deadline).ConfigureAwait(false);
            }
        }
    }

    /// <summary>
    /// One attempt of a pointer action: the checks, scrolling into view, the action point, the hit test, then
    /// <paramref name="perform"/> at the point (unless a trial).
    /// </summary>
    public static async Task<AttemptResult> PointerAsync(IBrowserBackend backend, PageImpl page, Attempt attempt, PointerOptions options, Func<double, double, Task> perform)
    {
        var element = attempt.Element;
        var token = attempt.Token;
        var snapshot = attempt.Resolution.Snapshot;
        if (!options.Force)
        {
            attempt.Action.Step(options.WaitForEnabled ? "  waiting for element to be visible, enabled and stable" : "  waiting for element to be visible and stable");
            var check = await CheckStatesAsync(backend, attempt, visible: true, enabled: options.WaitForEnabled, stable: true, editable: false).ConfigureAwait(false);
            if (!check.Done)
            {
                return check;
            }
            attempt.Action.Step(options.WaitForEnabled ? "  element is visible, enabled and stable" : "  element is visible and stable");
        }
        if (!options.NoScroll)
        {
            attempt.Action.Step("  scrolling into view if needed");
            await ScrollIntoViewAsync(backend, page, element, attempt.Number, token).ConfigureAwait(false);
            attempt.Action.Step("  done scrolling");
        }
        var box = await backend.GetBoxAsync(element, token).ConfigureAwait(false);
        if (box == null || !box.HasArea)
        {
            return AttemptResult.Retry("element is not visible");
        }
        var viewport = page.Settings;
        double x, y;
        if (options.Position != null)
        {
            var (left, top) = await backend.GetBorderAsync(element, token).ConfigureAwait(false);
            x = box.X + left + options.Position.X;
            y = box.Y + top + options.Position.Y;
        }
        else
        {
            var point = ClickablePoint(box, viewport.ViewportWidth, viewport.ViewportHeight);
            if (point == null)
            {
                return AttemptResult.Retry("element is outside of the viewport");
            }
            (x, y) = point.Value;
        }
        x = Math.Round(x, 2);
        y = Math.Round(y, 2);
        if (x < 0 || y < 0 || x >= viewport.ViewportWidth || y >= viewport.ViewportHeight)
        {
            return AttemptResult.Retry("element is outside of the viewport");
        }
        if (options.Force)
        {
            attempt.Action.Step("  forcing action");
        }
        else
        {
            var intercepted = await backend.HitTestAsync(element, snapshot, x, y, token).ConfigureAwait(false);
            if (intercepted != null)
            {
                return AttemptResult.Retry(intercepted + " intercepts pointer events");
            }
        }
        if (options.Trial)
        {
            attempt.Action.Step("  trial run: the action is not performed");
            return AttemptResult.Finished;
        }
        attempt.Action.Step("  performing the action at " + x.ToString("0.##", CultureInfo.InvariantCulture) + "," + y.ToString("0.##", CultureInfo.InvariantCulture));
        await perform(x, y).ConfigureAwait(false);
        attempt.Action.Step("  action done");
        return AttemptResult.Finished;
    }

    /// <summary>The element states an action waits for; the first missing one is the retry reason.</summary>
    public static async Task<AttemptResult> CheckStatesAsync(IBrowserBackend backend, Attempt attempt, bool visible, bool enabled, bool stable, bool editable)
    {
        var element = attempt.Element;
        var token = attempt.Token;
        var snapshot = attempt.Resolution.Snapshot;
        ElementBox first = null;
        if (visible || stable)
        {
            first = await backend.GetBoxAsync(element, token).ConfigureAwait(false);
            if (!await ElementChecks.IsVisibleAsync(backend, element, token).ConfigureAwait(false))
            {
                return AttemptResult.Retry("element is not visible");
            }
        }
        var target = LocatorImpl.Retarget(snapshot, element.Node);
        if ((enabled || editable) && AriaRules.Disabled(snapshot, target))
        {
            return AttemptResult.Retry("element is not enabled");
        }
        if (editable && !LocatorImpl.IsEditable(snapshot, target))
        {
            return AttemptResult.Retry("element is not editable");
        }
        if (stable)
        {
            await Task.Delay(FrameInterval, token).ConfigureAwait(false);
            var second = await backend.GetBoxAsync(element, token).ConfigureAwait(false);
            if (first == null || !first.SameAs(second))
            {
                return AttemptResult.Retry("element is not stable");
            }
        }
        return AttemptResult.Finished;
    }

    /// <summary>Scrolls the element into view: the protocol's "if needed" scroll; Firefox only when the element is not fully in view (or on a retry).</summary>
    public static async Task ScrollIntoViewAsync(IBrowserBackend backend, PageImpl page, BackendElement element, int attemptNumber, CancellationToken token)
    {
        if (backend.Browser == Browser.Firefox && attemptNumber == 0)
        {
            var box = await backend.GetBoxAsync(element, token).ConfigureAwait(false);
            var settings = page.Settings;
            if (box != null && box.X >= 0 && box.Y >= 0 && box.X + box.Width <= settings.ViewportWidth && box.Y + box.Height <= settings.ViewportHeight
                && await ClippedRatioAsync(backend, page, element, box, token).ConfigureAwait(false) >= 0.999)
            {
                return;
            }
        }
        await backend.ScrollIntoViewAsync(element, token).ConfigureAwait(false);
    }

    /// <summary>
    /// The share of the element's box that is inside the viewport and inside every scrolling ancestor (overflow other
    /// than visible), from 0 to 1.
    /// </summary>
    public static async Task<double> ClippedRatioAsync(IBrowserBackend backend, PageImpl page, BackendElement element, ElementBox box, CancellationToken token)
    {
        if (box == null || !box.HasArea)
        {
            return 0;
        }
        double left = Math.Max(box.X, 0), top = Math.Max(box.Y, 0);
        double right = Math.Min(box.X + box.Width, page.Settings.ViewportWidth), bottom = Math.Min(box.Y + box.Height, page.Settings.ViewportHeight);
        for (var ancestor = element.Node.ParentElementOrHost; ancestor != null && right > left && bottom > top; ancestor = ancestor.ParentElementOrHost)
        {
            if (ancestor.TagName is "BODY" or "HTML")
            {
                break;
            }
            var ancestorElement = new BackendElement(element.Page, ancestor);
            var overflow = await backend.GetComputedStyleAsync(ancestorElement, new[] { "overflow-x", "overflow-y" }, token).ConfigureAwait(false);
            bool clipX = overflow[0] is not ("visible" or "");
            bool clipY = overflow[1] is not ("visible" or "");
            if (!clipX && !clipY)
            {
                continue;
            }
            var clip = await backend.GetBoxAsync(ancestorElement, token).ConfigureAwait(false);
            if (clip == null)
            {
                return 0;
            }
            if (clipX)
            {
                left = Math.Max(left, clip.X);
                right = Math.Min(right, clip.X + clip.Width);
            }
            if (clipY)
            {
                top = Math.Max(top, clip.Y);
                bottom = Math.Min(bottom, clip.Y + clip.Height);
            }
        }
        if (right <= left || bottom <= top)
        {
            return 0;
        }
        return (right - left) * (bottom - top) / (box.Width * box.Height);
    }

    private static (double X, double Y)? ClickablePoint(ElementBox box, int viewportWidth, int viewportHeight)
    {
        // The middle of the first box fragment that is (partly) inside the viewport.
        var rects = box.Rects.Count > 0 ? box.Rects : new List<double[]> { new[] { box.X, box.Y, box.Width, box.Height } };
        foreach (var rect in rects)
        {
            double left = Math.Max(rect[0], 0), top = Math.Max(rect[1], 0);
            double right = Math.Min(rect[0] + rect[2], viewportWidth), bottom = Math.Min(rect[1] + rect[3], viewportHeight);
            if (right - left > 0.99 && bottom - top > 0.99)
            {
                return ((left + right) / 2, (top + bottom) / 2);
            }
        }
        return null;
    }
}
