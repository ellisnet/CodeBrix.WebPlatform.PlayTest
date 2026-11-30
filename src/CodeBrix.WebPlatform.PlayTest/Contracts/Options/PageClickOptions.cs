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
// written.

using System;
using System.Collections.Generic;

namespace CodeBrix.WebPlatform.PlayTest; //was previously: Microsoft.Playwright;

/// <summary>
/// The optional settings for <see cref="IPage.ClickAsync"/>. Every setting is optional: one left unset keeps its default.
/// </summary>
public class PageClickOptions
{
    /// <summary>Creates a set of options with every option unset, so each keeps its default.</summary>
    public PageClickOptions() { }

    /// <summary>Creates a copy of another set of options.</summary>
    /// <param name="clone">The options to copy. When it is null, every option is left unset.</param>
    public PageClickOptions(PageClickOptions clone)
    {
        if (clone == null)
        {
            return;
        }

        Button = clone.Button;
        ClickCount = clone.ClickCount;
        Delay = clone.Delay;
        Force = clone.Force;
        Modifiers = clone.Modifiers;
        Position = clone.Position;
        Scroll = clone.Scroll;
        Strict = clone.Strict;
        Timeout = clone.Timeout;
        Trial = clone.Trial;
    }

    /// <summary>The mouse button to use. Defaults to <see cref="MouseButton.Left"/>.</summary>
    public MouseButton? Button { get; set; }

    /// <summary>How many times to click in a row, for example 2 or 3. Defaults to 1.</summary>
    public int? ClickCount { get; set; }

    /// <summary>Time to hold the button down between the mouse-down and mouse-up events, in milliseconds. Defaults to 0.</summary>
    public float? Delay { get; set; }

    /// <summary>
    /// When true, the actionability checks (visible, stable, enabled, receives the pointer) are skipped and
    /// the action is performed straight away. Defaults to false.
    /// </summary>
    public bool? Force { get; set; }

    /// <summary>
    /// The modifier keys held during the action. Exactly these are pressed for the action and the previous
    /// modifier state is restored afterwards. When unset, whatever modifiers are currently held are used.
    /// <see cref="KeyboardModifier.ControlOrMeta"/> means Control on Windows and Linux and Meta (Command) on
    /// macOS.
    /// </summary>
    public IEnumerable<KeyboardModifier> Modifiers { get; set; }

    /// <summary>
    /// The point to act on, in CSS pixels from the top-left corner of the element's padding box. When
    /// unset, a visible point of the element is used (normally the centre of its visible part).
    /// </summary>
    public Position Position { get; set; }

    /// <summary>
    /// Whether the element is scrolled into view before the action. <see cref="ScrollMode.Auto"/> (the
    /// default) scrolls it into view when needed, including inside nested scrollable areas.
    /// <see cref="ScrollMode.None"/> never scrolls, and the action fails if the element is not already in
    /// the viewport; use it to check that a user can reach the element without scrolling.
    /// </summary>
    public ScrollMode? Scroll { get; set; }

    /// <summary>
    /// When true, the call fails with a <see cref="PlayTestException"/> if the selector matches more than one
    /// element. When unset, the context's <c>StrictSelectors</c> setting decides; with that off too (the
    /// default), the call uses the first matching element. Locators are always strict, whatever this says.
    /// </summary>
    public bool? Strict { get; set; }

    /// <summary>
    /// Maximum time, in milliseconds, to wait for the element to be found and, for an action, to be ready
    /// and for the action to finish. Defaults to 30000 (30 seconds), or to the value set with
    /// <see cref="IPage.SetDefaultTimeout"/> or <see cref="IBrowserContext.SetDefaultTimeout"/>. 0 means no
    /// limit. When the time runs out, the call throws <see cref="System.TimeoutException"/>.
    /// </summary>
    public float? Timeout { get; set; }

    /// <summary>
    /// When true, only the actionability checks run and the action itself is skipped. Use it to wait until
    /// an element is ready for an action without performing it. Defaults to false.
    /// </summary>
    public bool? Trial { get; set; }
}
