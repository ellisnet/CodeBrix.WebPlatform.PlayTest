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
// serialization attributes removed, documentation written.

namespace CodeBrix.WebPlatform.PlayTest; //was previously: Microsoft.Playwright;

/// <summary>
/// The optional settings for <see cref="IMouse.ClickAsync"/>. Every setting is optional: one left unset keeps its default.
/// </summary>
public class MouseClickOptions
{
    /// <summary>Creates a set of options with every option unset, so each keeps its default.</summary>
    public MouseClickOptions() { }

    /// <summary>Creates a copy of another set of options.</summary>
    /// <param name="clone">The options to copy. When it is null, every option is left unset.</param>
    public MouseClickOptions(MouseClickOptions clone)
    {
        if (clone == null)
        {
            return;
        }

        Button = clone.Button;
        ClickCount = clone.ClickCount;
        Delay = clone.Delay;
    }

    /// <summary>The mouse button to use. Defaults to <see cref="MouseButton.Left"/>.</summary>
    public MouseButton? Button { get; set; }

    /// <summary>How many times to click in a row, for example 2 or 3. Defaults to 1.</summary>
    public int? ClickCount { get; set; }

    /// <summary>Time to hold the button down between the mouse-down and mouse-up events, in milliseconds. Defaults to 0.</summary>
    public float? Delay { get; set; }
}
