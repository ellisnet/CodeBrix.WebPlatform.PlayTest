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

using System;

namespace CodeBrix.WebPlatform.PlayTest; //was previously: Microsoft.Playwright;

/// <summary>
/// The optional settings for <see cref="ILocator.WaitForAsync"/>. Every setting is optional: one left unset keeps its default.
/// </summary>
public class LocatorWaitForOptions
{
    /// <summary>Creates a set of options with every option unset, so each keeps its default.</summary>
    public LocatorWaitForOptions() { }

    /// <summary>Creates a copy of another set of options.</summary>
    /// <param name="clone">The options to copy. When it is null, every option is left unset.</param>
    public LocatorWaitForOptions(LocatorWaitForOptions clone)
    {
        if (clone == null)
        {
            return;
        }

        State = clone.State;
        Timeout = clone.Timeout;
    }

    /// <summary>
    /// The state to wait for. <see cref="WaitForSelectorState.Visible"/> (the default) waits for the element
    /// to have a non-empty box and no <c>visibility: hidden</c>; <see cref="WaitForSelectorState.Hidden"/>
    /// waits for it to be detached, empty or hidden; <see cref="WaitForSelectorState.Attached"/> waits for it
    /// to be in the page; <see cref="WaitForSelectorState.Detached"/> waits for it to leave the page. An
    /// element with no content or with <c>display: none</c> has an empty box, so it is not visible.
    /// </summary>
    public WaitForSelectorState? State { get; set; }

    /// <summary>
    /// Maximum time to wait for the element to reach the requested state, in milliseconds. Defaults to
    /// 30000 (30 seconds), or to the value set with <see cref="IPage.SetDefaultTimeout"/> or
    /// <see cref="IBrowserContext.SetDefaultTimeout"/>. 0 means no limit. When the time runs out, the call
    /// throws <see cref="System.TimeoutException"/>.
    /// </summary>
    public float? Timeout { get; set; }
}
