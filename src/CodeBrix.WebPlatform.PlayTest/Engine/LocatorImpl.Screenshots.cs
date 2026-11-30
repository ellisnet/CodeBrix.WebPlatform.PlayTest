using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Evidence;
using CodeBrix.WebPlatform.PlayTest.Protocols;

namespace CodeBrix.WebPlatform.PlayTest.Engine;

/// <summary>
/// Element screenshots (phase 7), as the familiar API takes them: the locator's one element, waited for until it is
/// visible, scrolled into view, then captured to its box (whole pixels that enclose it); the library's <c>Stable</c>
/// option repeats the capture, reading the box again each time, until two consecutive captures are identical.
/// </summary>
internal sealed partial class LocatorImpl
{
    /// <inheritdoc/>
    public Task<byte[]> ScreenshotAsync(LocatorScreenshotOptions options = default)
        => PageImpl.RunAsync("locator.screenshot", Display, async action =>
        {
            var plan = Screenshots.Plan(PageImpl.ContextImpl.BrowserImpl.Kind, options?.Type, options?.Path, options?.Quality, options?.OmitBackground,
                options?.Caret, options?.Animations, options?.Stable);
            byte[] image = null;
            await Actionability.RunAsync(this, action, "screenshot", options?.Timeout, false, async attempt =>
            {
                var check = await Actionability.CheckStatesAsync(Backend, attempt, visible: true, enabled: false, stable: false, editable: false).ConfigureAwait(false);
                if (!check.Done)
                {
                    return check;
                }
                await Actionability.ScrollIntoViewAsync(Backend, PageImpl, attempt.Element, attempt.Number, attempt.Token).ConfigureAwait(false);
                var box = await Backend.GetBoxAsync(attempt.Element, attempt.Token).ConfigureAwait(false);
                if (box == null)
                {
                    return AttemptResult.Retry("element is not visible");
                }
                if (box.Width == 0)
                {
                    throw new PlayTestException("Node has 0 width.");
                }
                if (box.Height == 0)
                {
                    throw new PlayTestException("Node has 0 height.");
                }
                action.Step("taking element screenshot");
                image = await Screenshots.CaptureAsync(PageImpl, plan, async token =>
                {
                    // The box is read again for every capture of a Stable screenshot: a moving element has not settled.
                    var current = await Backend.GetBoxAsync(attempt.Element, token).ConfigureAwait(false) ?? box;
                    var request = plan.Request(ScreenshotArea.Element, new ScreenshotRect(current.X, current.Y, current.Width, current.Height), attempt.Element);
                    return await Backend.CaptureScreenshotAsync(PageImpl.BackendPage, request, token).ConfigureAwait(false);
                }, action, attempt.Token).ConfigureAwait(false);
                return AttemptResult.Finished;
            }).ConfigureAwait(false);
            return image;
        });
}
