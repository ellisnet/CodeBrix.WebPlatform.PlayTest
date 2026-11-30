/*
 * MIT License
 *
 * Copyright (c) Microsoft Corporation.
 *
 * Permission is hereby granted, free of charge, to any person obtaining a copy
 * of this software and associated documentation files (the "Software"), to deal
 * in the Software without restriction, including without limitation the rights
 * to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
 * copies of the Software, and to permit persons to whom the Software is
 * furnished to do so, subject to the following conditions:
 *
 * The above copyright notice and this permission notice shall be included in all
 * copies or substantial portions of the Software.
 *
 * THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
 * IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
 * FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
 * AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
 * LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
 * OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
 * SOFTWARE.
 */

// Adapted for CodeBrix.WebPlatform.PlayTest: namespace changed, nullable annotations and
// serialization attributes removed, options outside the supported scope removed, documentation
// written,
// PlayTest option added (Stable).

using System;

namespace CodeBrix.WebPlatform.PlayTest; //was previously: Microsoft.Playwright;

/// <summary>
/// The optional settings for <see cref="IPage.ScreenshotAsync"/>. Every setting is optional: one left unset keeps its default.
/// </summary>
public class PageScreenshotOptions
{
    /// <summary>Creates a set of options with every option unset, so each keeps its default.</summary>
    public PageScreenshotOptions() { }

    /// <summary>Creates a copy of another set of options.</summary>
    /// <param name="clone">The options to copy. When it is null, every option is left unset.</param>
    public PageScreenshotOptions(PageScreenshotOptions clone)
    {
        if (clone == null)
        {
            return;
        }

        Animations = clone.Animations;
        Caret = clone.Caret;
        Clip = clone.Clip;
        FullPage = clone.FullPage;
        OmitBackground = clone.OmitBackground;
        Path = clone.Path;
        Quality = clone.Quality;
        Scale = clone.Scale;
        Timeout = clone.Timeout;
        Type = clone.Type;
        Stable = clone.Stable;
    }

    /// <summary>
    /// How CSS animations, CSS transitions and Web Animations are treated during the capture.
    /// <see cref="ScreenshotAnimations.Disabled"/> stops them for the capture: finite animations are run to
    /// their end, infinite ones are held still at their start, and they run on afterwards (Chrome and Edge
    /// only: on Firefox it fails with <see cref="PlayTestNotSupportedException"/>). Defaults to
    /// <see cref="ScreenshotAnimations.Allow"/>, which leaves them alone.
    /// </summary>
    public ScreenshotAnimations? Animations { get; set; }

    /// <summary>
    /// Whether the text cursor is shown in the capture. <see cref="ScreenshotCaret.Hide"/> (the default)
    /// hides it, so captures of a focused input are repeatable; <see cref="ScreenshotCaret.Initial"/> leaves
    /// it as it is. Firefox's captures never show the text cursor.
    /// </summary>
    public ScreenshotCaret? Caret { get; set; }

    /// <summary>
    /// The area to capture, in CSS pixels: from the top-left corner of the viewport, or with <c>FullPage</c>
    /// from the top-left corner of the whole page. The area is trimmed to the viewport (or the page), and an
    /// area with nothing left fails. When unset, the capture covers the viewport, or the whole page with
    /// <c>FullPage</c>.
    /// </summary>
    public Clip Clip { get; set; }

    /// <summary>
    /// When true, captures the whole scrollable page instead of only the viewport. Defaults to false.
    /// </summary>
    public bool? FullPage { get; set; }

    /// <summary>
    /// When true, the page's default white background is left out, so the capture can have transparent
    /// areas (Chrome and Edge only: on Firefox it fails with <see cref="PlayTestNotSupportedException"/>).
    /// Has no effect on JPEG images. Defaults to false.
    /// </summary>
    public bool? OmitBackground { get; set; }

    /// <summary>
    /// When set, the image is also written to this file. A relative path is resolved against the current
    /// working directory. When <c>Type</c> is unset, the image format follows the file extension. The image
    /// bytes are returned either way.
    /// </summary>
    public string Path { get; set; }

    /// <summary>
    /// The image quality, from 0 to 100. Not used for PNG images. For JPEG the default is 80; for WebP the
    /// default of 100 gives a lossless image and lower values use lossy compression.
    /// </summary>
    public int? Quality { get; set; }

    /// <summary>
    /// The pixel scale of the capture: <see cref="ScreenshotScale.Css"/> gives one image pixel per CSS
    /// pixel, <see cref="ScreenshotScale.Device"/> (the default) one per device pixel. With the library's fixed
    /// device scale factor of 1 both give the same size.
    /// </summary>
    public ScreenshotScale? Scale { get; set; }

    /// <summary>
    /// Maximum time, in milliseconds, to wait for the element to be found and, for an action, to be ready
    /// and for the action to finish. Defaults to 30000 (30 seconds), or to the value set with
    /// <see cref="IPage.SetDefaultTimeout"/> or <see cref="IBrowserContext.SetDefaultTimeout"/>. 0 means no
    /// limit. When the time runs out, the call throws <see cref="System.TimeoutException"/>.
    /// </summary>
    public float? Timeout { get; set; }

    /// <summary>
    /// The image format: <see cref="ScreenshotType.Png"/> (the default), <see cref="ScreenshotType.Jpeg"/>
    /// or <see cref="ScreenshotType.Webp"/>. When unset and <c>Path</c> is set, the format follows the
    /// file extension.
    /// </summary>
    public ScreenshotType? Type { get; set; }

    /// <summary>
    /// A PlayTest addition: when true, the capture is repeated until two consecutive captures are identical,
    /// so transitions, animations, late images and fonts have settled; the last capture is returned. It fails
    /// with <see cref="System.TimeoutException"/> when the area has not settled within <c>Timeout</c>. An
    /// endless animation inside the captured area never settles: capture an area without it, or stop
    /// animations with <c>Animations</c>. Defaults to false (one capture).
    /// </summary>
    public bool? Stable { get; set; }
}
