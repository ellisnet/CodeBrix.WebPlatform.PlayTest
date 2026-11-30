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
/// The optional settings for <see cref="IPage.GotoAsync"/>. Every setting is optional: one left unset keeps its default.
/// </summary>
public class PageGotoOptions
{
    /// <summary>Creates a set of options with every option unset, so each keeps its default.</summary>
    public PageGotoOptions() { }

    /// <summary>Creates a copy of another set of options.</summary>
    /// <param name="clone">The options to copy. When it is null, every option is left unset.</param>
    public PageGotoOptions(PageGotoOptions clone)
    {
        if (clone == null)
        {
            return;
        }

        Referer = clone.Referer;
        Timeout = clone.Timeout;
        WaitUntil = clone.WaitUntil;
    }

    /// <summary>
    /// The <c>Referer</c> header to send with the navigation request, exactly as given. When the extra HTTP headers of the
    /// page or its context already hold a different <c>Referer</c>, the navigation fails.
    /// </summary>
    public string Referer { get; set; }

    /// <summary>
    /// Maximum time for the navigation, in milliseconds. Defaults to 30000 (30 seconds), or to the
    /// navigation timeout set with <see cref="IPage.SetDefaultNavigationTimeout"/> or
    /// <see cref="IBrowserContext.SetDefaultNavigationTimeout"/>. 0 means no limit. When the time runs out,
    /// the call throws <see cref="System.TimeoutException"/>.
    /// </summary>
    public float? Timeout { get; set; }

    /// <summary>
    /// When the navigation counts as finished. <see cref="WaitUntilState.Load"/> (the default) waits for the
    /// page's <c>load</c> event; <see cref="WaitUntilState.DOMContentLoaded"/> for the
    /// <c>DOMContentLoaded</c> event; <see cref="WaitUntilState.Commit"/> only until the response has
    /// arrived and the new document has started loading; <see cref="WaitUntilState.NetworkIdle"/> until no
    /// network request has been active for 500 ms (avoid it in tests: use the retrying assertions instead).
    /// </summary>
    public WaitUntilState? WaitUntil { get; set; }
}
