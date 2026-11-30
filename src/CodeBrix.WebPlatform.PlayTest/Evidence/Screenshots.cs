using System;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Engine;
using CodeBrix.WebPlatform.PlayTest.Protocols;

namespace CodeBrix.WebPlatform.PlayTest.Evidence;

// The screenshot option rules (the format from the type or the path, the quality range and defaults, the clip checks and
// trimming, the element capture's enclosing whole pixels and fit check) follow
// packages/playwright-core/src/server/screenshotter.ts and chromium/crPage.ts (takeScreenshot), and the path rule
// playwright-dotnet's ElementHandle.DetermineScreenshotType, at v1.65.1, written in C# (THIRD-PARTY-NOTICES.txt,
// entries 1 and 2). The caret, background and animation handling and Stable are the library's own (protocol only).

/// <summary>The checked settings of one screenshot call (page or element).</summary>
internal sealed class ScreenshotPlan
{
    /// <summary>"png", "jpeg" or "webp".</summary>
    public string Format { get; init; }

    /// <summary>The quality for jpeg and webp (80 and 100 by default), null for png.</summary>
    public int? Quality { get; init; }

    /// <summary>Leave out the default background (never for jpeg, which has no transparency).</summary>
    public bool OmitBackground { get; init; }

    /// <summary>Hide the text caret (the default).</summary>
    public bool HideCaret { get; init; }

    /// <summary>Stop animations for the capture.</summary>
    public bool StopAnimations { get; init; }

    /// <summary>Repeat until two consecutive captures are identical.</summary>
    public bool Stable { get; init; }

    /// <summary>The file to write the image to as well, or null.</summary>
    public string Path { get; init; }

    /// <summary>A request for the back end with these settings.</summary>
    /// <param name="area">What the capture covers.</param>
    /// <param name="clip">The clip or element box (see <see cref="ScreenshotRequest.Clip"/>).</param>
    /// <param name="element">The element of an element capture, or null.</param>
    /// <returns>The request.</returns>
    public ScreenshotRequest Request(ScreenshotArea area, ScreenshotRect clip, BackendElement element) => new ScreenshotRequest
    {
        Format = Format,
        Quality = Quality,
        Area = area,
        Clip = clip,
        Element = element,
        OmitBackground = OmitBackground,
        HideCaret = HideCaret,
        StopAnimations = StopAnimations,
    };
}

/// <summary>
/// The screenshot rules shared by <see cref="IPage.ScreenshotAsync"/> and <see cref="ILocator.ScreenshotAsync"/>: the
/// familiar option checks (written from the upstream screenshot rules: the format from the type or the path's
/// extension, the quality range, the clip), the capabilities a browser needs for an option, the library's own
/// <c>Stable</c> repetition, writing <c>Path</c>, and the frame-capture hook (plan 5.7) a later recorder can subscribe
/// to.
/// </summary>
internal static class Screenshots
{
    /// <summary>
    /// Raised after every capture a test asked for, with the page and the image (groundwork, plan 5.7: a video or
    /// trace recorder subscribes here). Handlers must be quick and must not throw.
    /// </summary>
    internal static event Action<PageImpl, byte[]> FrameCaptured;

    /// <summary>The pause between two captures of a <c>Stable</c> screenshot (several frames).</summary>
    public static readonly TimeSpan StableInterval = TimeSpan.FromMilliseconds(100);

    /// <summary>Checks the options of a capture and works out its settings.</summary>
    /// <param name="browser">The browser the capture runs in (for the capability checks).</param>
    /// <param name="type">The Type option.</param>
    /// <param name="path">The Path option.</param>
    /// <param name="quality">The Quality option.</param>
    /// <param name="omitBackground">The OmitBackground option.</param>
    /// <param name="caret">The Caret option.</param>
    /// <param name="animations">The Animations option.</param>
    /// <param name="stable">The Stable option.</param>
    /// <returns>The settings.</returns>
    /// <exception cref="ArgumentException">The path's extension names no image type the library writes.</exception>
    /// <exception cref="PlayTestException">An option value is out of range.</exception>
    /// <exception cref="PlayTestNotSupportedException">The browser cannot do what an option asks.</exception>
    public static ScreenshotPlan Plan(Browser browser, ScreenshotType? type, string path, int? quality, bool? omitBackground,
                                      ScreenshotCaret? caret, ScreenshotAnimations? animations, bool? stable)
    {
        // The type option wins over the path's extension (a file made beforehand may have none).
        var resolved = type ?? (string.IsNullOrEmpty(path) ? ScreenshotType.Png : TypeOfPath(path));
        string format = resolved switch
        {
            ScreenshotType.Jpeg => "jpeg",
            ScreenshotType.Webp => "webp",
            _ => "png",
        };
        if (quality != null)
        {
            if (format == "png")
            {
                throw new PlayTestException("options.quality is unsupported for the png screenshots");
            }
            if (quality < 0 || quality > 100)
            {
                throw new PlayTestException("Expected options.quality to be between 0 and 100 (inclusive), got " + quality.Value.ToString(CultureInfo.InvariantCulture));
            }
        }
        bool omit = omitBackground == true && format != "jpeg";
        if (omit)
        {
            CapabilityTable.Require(Capability.ScreenshotWithoutBackground, browser);
        }
        bool stop = animations == ScreenshotAnimations.Disabled;
        if (stop)
        {
            CapabilityTable.Require(Capability.ScreenshotAnimationsStopped, browser);
        }
        return new ScreenshotPlan
        {
            Format = format,
            Quality = format == "jpeg" ? quality ?? 80 : format == "webp" ? quality ?? 100 : null,
            OmitBackground = omit,
            HideCaret = caret != ScreenshotCaret.Initial,
            StopAnimations = stop,
            Stable = stable == true,
            Path = string.IsNullOrEmpty(path) ? null : path,
        };
    }

    /// <summary>The image type a file's extension names (the familiar rule: png or jpeg only).</summary>
    /// <param name="path">The file.</param>
    /// <returns>The type.</returns>
    /// <exception cref="ArgumentException">Another extension.</exception>
    public static ScreenshotType TypeOfPath(string path)
    {
        string extension = (System.IO.Path.GetExtension(path) ?? "").ToLowerInvariant();
        switch (extension)
        {
            case ".png":
                return ScreenshotType.Png;
            case ".jpg":
            case ".jpeg":
                return ScreenshotType.Jpeg;
        }
        string mime = extension switch
        {
            ".webp" => "image/webp",
            ".gif" => "image/gif",
            ".bmp" => "image/bmp",
            ".svg" => "image/svg+xml",
            ".tif" or ".tiff" => "image/tiff",
            ".txt" => "text/plain",
            ".pdf" => "application/pdf",
            _ => "application/octet-stream",
        };
        throw new ArgumentException("path: unsupported mime type \"" + mime + "\"");
    }

    /// <summary>Checks a clip option (the familiar messages).</summary>
    /// <param name="clip">The clip.</param>
    /// <returns>The clip as a rectangle.</returns>
    /// <exception cref="PlayTestException">A width or height that is not positive.</exception>
    public static ScreenshotRect CheckClip(Clip clip)
    {
        if (!(clip.Width > 0))
        {
            throw new PlayTestException("Expected options.clip.width to be greater than 0.");
        }
        if (!(clip.Height > 0))
        {
            throw new PlayTestException("Expected options.clip.height to be greater than 0.");
        }
        return new ScreenshotRect(clip.X, clip.Y, clip.Width, clip.Height);
    }

    /// <summary>
    /// Captures once, or (Stable) again and again until two consecutive captures are identical, then writes the file and
    /// raises the frame hook.
    /// </summary>
    /// <param name="page">The page.</param>
    /// <param name="plan">The settings.</param>
    /// <param name="capture">One capture.</param>
    /// <param name="action">The operation's record (the steps go into its call log).</param>
    /// <param name="token">Cancelled at the operation's deadline.</param>
    /// <returns>The image.</returns>
    public static async Task<byte[]> CaptureAsync(PageImpl page, ScreenshotPlan plan, Func<CancellationToken, Task<byte[]>> capture, ActionScope action, CancellationToken token)
    {
        byte[] image = await capture(token).ConfigureAwait(false);
        if (plan.Stable)
        {
            action.Step("waiting for two consecutive identical screenshots");
            int captures = 1;
            while (true)
            {
                await Task.Delay(StableInterval, token).ConfigureAwait(false);
                var next = await capture(token).ConfigureAwait(false);
                captures++;
                if (next.AsSpan().SequenceEqual(image))
                {
                    action.Step("  settled after " + captures.ToString(CultureInfo.InvariantCulture) + " captures");
                    image = next;
                    break;
                }
                image = next;
            }
        }
        if (plan.Path != null)
        {
            var full = System.IO.Path.GetFullPath(plan.Path);
            var folder = System.IO.Path.GetDirectoryName(full);
            if (!string.IsNullOrEmpty(folder))
            {
                Directory.CreateDirectory(folder);
            }
            await File.WriteAllBytesAsync(full, image, CancellationToken.None).ConfigureAwait(false);
        }
        try
        {
            FrameCaptured?.Invoke(page, image);
        }
        catch (Exception)
        {
            // A subscriber's failure never fails the test's capture.
        }
        return image;
    }
}
