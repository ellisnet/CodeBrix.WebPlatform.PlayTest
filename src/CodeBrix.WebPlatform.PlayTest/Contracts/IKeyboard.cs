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

// Adapted for CodeBrix.WebPlatform.PlayTest: namespace changed, nullable annotations removed,
// documentation rewritten.

using System.Threading.Tasks;

namespace CodeBrix.WebPlatform.PlayTest; //was previously: Microsoft.Playwright;

/// <summary>
/// <para>
/// Sends real keyboard input to the page, through the browser's own input pipeline, to whatever element has
/// focus. Most tests type through a locator (<c>FillAsync</c>, <c>PressAsync</c>); this object is for raw
/// key sequences, chords and held keys.
/// </para>
/// <para>
/// Key names are the familiar ones: <c>"Enter"</c>, <c>"Tab"</c>, <c>"Escape"</c>, <c>"ArrowLeft"</c>,
/// <c>"F1"</c>, <c>"a"</c>, and modifiers <c>"Shift"</c>, <c>"Control"</c>, <c>"Alt"</c>, <c>"Meta"</c> and
/// <c>"ControlOrMeta"</c> (Control on Windows and Linux, Meta on macOS). Keys held down are released when the
/// context closes, so none leak into the next test.
/// </para>
/// </summary>
public partial interface IKeyboard
{
    /// <summary>
    /// Presses a key and keeps it held until <see cref="IKeyboard.UpAsync"/> is called, as a game or a held
    /// modifier needs. A held modifier (such as <c>"Shift"</c>) applies to later key presses and clicks.
    /// </summary>
    /// <param name="key">The key name, such as <c>"Shift"</c> or <c>"ArrowUp"</c>, or a single character.</param>
    Task DownAsync(string key);

    /// <summary>
    /// Inserts text into the focused element as if pasted, without any key down or key up events.
    /// </summary>
    /// <param name="text">The text to insert.</param>
    Task InsertTextAsync(string text);

    /// <summary>
    /// Presses and releases a key, or a chord such as <c>"Control+A"</c> or <c>"Shift+ArrowLeft"</c>: the keys
    /// before the last are held while the last is pressed, then all are released in reverse order.
    /// </summary>
    /// <param name="key">The key name or chord.</param>
    /// <param name="options">Settings such as the time the key stays down.</param>
    Task PressAsync(string key, KeyboardPressOptions options = default);

    /// <summary>
    /// Types text one character at a time, with a key down, key press and key up for each character, as a user
    /// typing would. To set a field's value in one step use a locator's <c>FillAsync</c>.
    /// </summary>
    /// <param name="text">The text to type.</param>
    /// <param name="options">Settings such as the delay between characters.</param>
    Task TypeAsync(string text, KeyboardTypeOptions options = default);

    /// <summary>
    /// Releases a key held with <see cref="IKeyboard.DownAsync"/>.
    /// </summary>
    /// <param name="key">The key name, as passed to <see cref="IKeyboard.DownAsync"/>.</param>
    Task UpAsync(string key);
}
