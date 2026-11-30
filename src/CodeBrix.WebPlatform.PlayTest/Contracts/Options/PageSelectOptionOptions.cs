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

namespace CodeBrix.WebPlatform.PlayTest; //was previously: Microsoft.Playwright;

/// <summary>
/// The optional settings for <see cref="IPage.SelectOptionAsync(string, string, PageSelectOptionOptions)"/> and its overloads. Every setting is optional: one left unset keeps its default.
/// </summary>
public class PageSelectOptionOptions
{
    /// <summary>Creates a set of options with every option unset, so each keeps its default.</summary>
    public PageSelectOptionOptions() { }

    /// <summary>Creates a copy of another set of options.</summary>
    /// <param name="clone">The options to copy. When it is null, every option is left unset.</param>
    public PageSelectOptionOptions(PageSelectOptionOptions clone)
    {
        if (clone == null)
        {
            return;
        }

        Force = clone.Force;
        Strict = clone.Strict;
        Timeout = clone.Timeout;
    }

    /// <summary>
    /// When true, the actionability checks (visible, stable, enabled, receives the pointer) are skipped and
    /// the action is performed straight away. Defaults to false.
    /// </summary>
    public bool? Force { get; set; }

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
}
