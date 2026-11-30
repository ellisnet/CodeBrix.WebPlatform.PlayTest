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
/// Sends real mouse input to the page at viewport coordinates, in CSS pixels from the top-left corner of the
/// viewport. Most tests click through a locator, which finds the point and checks the element first; this
/// object is for raw pointer work such as continuous movement or a drag along a path.
/// </summary>
public partial interface IMouse
{
    /// <summary>
    /// Moves the mouse to a point, then presses and releases the button there.
    /// </summary>
    /// <param name="x">The horizontal position in the viewport, in CSS pixels.</param>
    /// <param name="y">The vertical position in the viewport, in CSS pixels.</param>
    /// <param name="options">Settings such as the button, click count and delay.</param>
    Task ClickAsync(float x, float y, MouseClickOptions options = default);

    /// <summary>
    /// Moves the mouse to a point and double-clicks there: two clicks, followed by a <c>dblclick</c> event.
    /// </summary>
    /// <param name="x">The horizontal position in the viewport, in CSS pixels.</param>
    /// <param name="y">The vertical position in the viewport, in CSS pixels.</param>
    /// <param name="options">Settings such as the button and the delay.</param>
    Task DblClickAsync(float x, float y, MouseDblClickOptions options = default);

    /// <summary>
    /// Presses a mouse button at the current mouse position and keeps it held until
    /// <see cref="IMouse.UpAsync"/>.
    /// </summary>
    /// <param name="options">Settings such as the button.</param>
    Task DownAsync(MouseDownOptions options = default);

    /// <summary>
    /// Moves the mouse to a point. With <c>Steps</c> greater than 1, the move is sent as that many evenly spaced
    /// intermediate moves, which drag-and-drop code and games often need.
    /// </summary>
    /// <param name="x">The horizontal position in the viewport, in CSS pixels.</param>
    /// <param name="y">The vertical position in the viewport, in CSS pixels.</param>
    /// <param name="options">Settings such as the number of steps.</param>
    Task MoveAsync(float x, float y, MouseMoveOptions options = default);

    /// <summary>
    /// Releases a mouse button held with <see cref="IMouse.DownAsync"/>.
    /// </summary>
    /// <param name="options">Settings such as the button.</param>
    Task UpAsync(MouseUpOptions options = default);

    /// <summary>
    /// Turns the mouse wheel at the current mouse position, scrolling whatever is under the pointer. The call
    /// does not wait for the page to finish scrolling.
    /// </summary>
    /// <param name="deltaX">The horizontal scroll amount, in pixels.</param>
    /// <param name="deltaY">The vertical scroll amount, in pixels.</param>
    Task WheelAsync(float deltaX, float deltaY);
}
