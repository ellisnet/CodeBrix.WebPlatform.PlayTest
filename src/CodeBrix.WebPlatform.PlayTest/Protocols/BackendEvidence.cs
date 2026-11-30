using System;

namespace CodeBrix.WebPlatform.PlayTest.Protocols;

/// <summary>What a screenshot covers (phase 7).</summary>
internal enum ScreenshotArea
{
    /// <summary>The viewport, or a clip inside it (viewport coordinates).</summary>
    Viewport,

    /// <summary>The whole scrollable page, or a clip of it (document coordinates).</summary>
    FullPage,

    /// <summary>One element (scrolled into view by the engine first).</summary>
    Element,
}

/// <summary>A rectangle in CSS pixels.</summary>
internal sealed class ScreenshotRect
{
    /// <summary>Creates the rectangle.</summary>
    /// <param name="x">The left edge.</param>
    /// <param name="y">The top edge.</param>
    /// <param name="width">The width.</param>
    /// <param name="height">The height.</param>
    public ScreenshotRect(double x, double y, double width, double height)
    {
        X = x;
        Y = y;
        Width = width;
        Height = height;
    }

    /// <summary>The left edge.</summary>
    public double X { get; }

    /// <summary>The top edge.</summary>
    public double Y { get; }

    /// <summary>The width.</summary>
    public double Width { get; }

    /// <summary>The height.</summary>
    public double Height { get; }

    /// <summary>
    /// The smallest whole-pixel rectangle that encloses this one (a thousandth of a pixel of tolerance, so a box that
    /// is whole up to rounding stays its size): the familiar rule for element captures.
    /// </summary>
    /// <returns>The enclosing rectangle.</returns>
    public ScreenshotRect EnclosingWholePixels()
    {
        double x = Math.Floor(X + 1e-3);
        double y = Math.Floor(Y + 1e-3);
        double right = Math.Ceiling(X + Width - 1e-3);
        double bottom = Math.Ceiling(Y + Height - 1e-3);
        return new ScreenshotRect(x, y, right - x, bottom - y);
    }

    /// <summary>
    /// This rectangle trimmed to an area of the given size whose top-left corner is the origin (the familiar
    /// trimClipToSize), or null when nothing is left.
    /// </summary>
    /// <param name="width">The area's width.</param>
    /// <param name="height">The area's height.</param>
    /// <returns>The trimmed rectangle, or null.</returns>
    public ScreenshotRect TrimTo(double width, double height)
    {
        double x1 = Math.Max(0, Math.Min(X, width));
        double y1 = Math.Max(0, Math.Min(Y, height));
        double x2 = Math.Max(0, Math.Min(X + Width, width));
        double y2 = Math.Max(0, Math.Min(Y + Height, height));
        return x2 - x1 > 0 && y2 - y1 > 0 ? new ScreenshotRect(x1, y1, x2 - x1, y2 - y1) : null;
    }
}

/// <summary>One capture the engine asks of a back end. The engine has checked the options and the capabilities.</summary>
internal sealed class ScreenshotRequest
{
    /// <summary>"png", "jpeg" or "webp".</summary>
    public string Format { get; init; } = "png";

    /// <summary>The quality, 0 to 100, for jpeg and webp; null for png.</summary>
    public int? Quality { get; init; }

    /// <summary>What the capture covers.</summary>
    public ScreenshotArea Area { get; init; }

    /// <summary>
    /// Viewport: the clip in viewport coordinates (already trimmed to the viewport), or null for the whole viewport.
    /// FullPage: the clip in document coordinates, or null for the whole page. Element: the element's box in viewport
    /// coordinates.
    /// </summary>
    public ScreenshotRect Clip { get; init; }

    /// <summary>The element of an <see cref="ScreenshotArea.Element"/> capture.</summary>
    public BackendElement Element { get; init; }

    /// <summary>Leave out the page's default white background (never asked for a jpeg).</summary>
    public bool OmitBackground { get; init; }

    /// <summary>Hide the text caret (the familiar default).</summary>
    public bool HideCaret { get; init; }

    /// <summary>Stop animations for the capture: finite ones to their end, infinite ones to their start.</summary>
    public bool StopAnimations { get; init; }
}

/// <summary>One Web Audio context of a page, as the browser reports it (phase 7, Chrome and Edge).</summary>
internal sealed class BackendAudioContext
{
    /// <summary>The browser's id of the context.</summary>
    public string Id { get; init; }

    /// <summary>"realtime" or "offline".</summary>
    public string Type { get; init; }

    /// <summary>"suspended", "running" or "closed".</summary>
    public string State { get; init; }

    /// <summary>The sample rate in hertz.</summary>
    public double SampleRate { get; init; }

    /// <summary>The render callback's buffer size in frames.</summary>
    public double CallbackBufferSize { get; init; }

    /// <summary>The most output channels the context's destination offers.</summary>
    public double MaxOutputChannelCount { get; init; }

    /// <summary>The context's clock in seconds at the read (realtime contexts), or null.</summary>
    public double? CurrentTime { get; init; }

    /// <summary>The share of the render time budget used (realtime contexts), or null.</summary>
    public double? RenderCapacity { get; init; }
}

/// <summary>What a browser says about WebGPU (phase 7), read once per launched browser.</summary>
internal sealed class BackendWebGpuStatus
{
    /// <summary>The browser's own WebGPU feature status (Chrome and Edge: "enabled", "unavailable_software", "disabled_off", ...), or null.</summary>
    public string FeatureStatus { get; init; }

    /// <summary>The GPU as the browser describes it (vendor, device and driver strings), or null.</summary>
    public string GpuDescription { get; init; }

    /// <summary>True when the page has the WebGPU interface at all (navigator.gpu).</summary>
    public bool ApiPresent { get; init; }

    /// <summary>True when the page was given an adapter.</summary>
    public bool AdapterFound { get; init; }

    /// <summary>The adapter's vendor, or null.</summary>
    public string Vendor { get; init; }

    /// <summary>The adapter's architecture, or null.</summary>
    public string Architecture { get; init; }

    /// <summary>The adapter's device, or null.</summary>
    public string Device { get; init; }

    /// <summary>The adapter's description, or null.</summary>
    public string Description { get; init; }

    /// <summary>Why the probe could not tell, or null.</summary>
    public string ProbeError { get; init; }
}
