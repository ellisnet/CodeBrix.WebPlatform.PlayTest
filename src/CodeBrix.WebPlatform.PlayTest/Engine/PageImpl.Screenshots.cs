using System.Threading;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Evidence;
using CodeBrix.WebPlatform.PlayTest.Protocols;

namespace CodeBrix.WebPlatform.PlayTest.Engine;

/// <summary>
/// Page screenshots (phase 7): the viewport, a clip of it, or the whole page, with the familiar options and the
/// library's <c>Stable</c> option. The rules shared with element captures are in Evidence/Screenshots.cs.
/// </summary>
internal sealed partial class PageImpl
{
    /// <inheritdoc/>
    public Task<byte[]> ScreenshotAsync(PageScreenshotOptions options = default)
        => RunAsync("page.screenshot", null, async action =>
        {
            var plan = Screenshots.Plan(ContextImpl.BrowserImpl.Kind, options?.Type, options?.Path, options?.Quality, options?.OmitBackground,
                options?.Caret, options?.Animations, options?.Stable);
            bool fullPage = options?.FullPage == true;
            ScreenshotRect clip = null;
            if (options?.Clip != null)
            {
                clip = Screenshots.CheckClip(options.Clip);
                if (!fullPage)
                {
                    // A viewport capture's clip is trimmed to the viewport (the familiar trimClipToSize).
                    var viewport = Settings;
                    clip = clip.TrimTo(viewport.ViewportWidth, viewport.ViewportHeight)
                           ?? throw new PlayTestException("Clipped area is either empty or outside the resulting image");
                }
            }
            action.Step(fullPage ? "taking full page screenshot" : "taking page screenshot");
            var request = plan.Request(fullPage ? ScreenshotArea.FullPage : ScreenshotArea.Viewport, clip, null);
            var deadline = new Deadline(Timeouts.ActionTimeout(options?.Timeout));
            return await Waiter.WithinAsync(
                token => Screenshots.CaptureAsync(this, plan, t => Backend.CaptureScreenshotAsync(BackendPage, request, t), action, token),
                deadline, plan.Stable ? "two consecutive identical screenshots" : "the screenshot", action.CallLog).ConfigureAwait(false);
        });

    /// <summary>
    /// A plain capture of the viewport for PlayTest's own evidence (failure artifacts, screenshot recording): PNG, the
    /// caret hidden, no call-log entry, no SlowMo, a limit of its own.
    /// </summary>
    /// <param name="cancellationToken">Cancels the capture.</param>
    /// <returns>The PNG.</returns>
    internal Task<byte[]> CaptureEvidenceAsync(CancellationToken cancellationToken)
    {
        ThrowIfClosed();
        return Backend.CaptureScreenshotAsync(BackendPage, new ScreenshotRequest { Format = "png", Area = ScreenshotArea.Viewport, HideCaret = true }, cancellationToken);
    }
}
