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
/// The optional settings for <see cref="IPage.CloseAsync"/>. Every setting is optional: one left unset keeps its default.
/// </summary>
public class PageCloseOptions
{
    /// <summary>Creates a set of options with every option unset, so each keeps its default.</summary>
    public PageCloseOptions() { }

    /// <summary>Creates a copy of another set of options.</summary>
    /// <param name="clone">The options to copy. When it is null, every option is left unset.</param>
    public PageCloseOptions(PageCloseOptions clone)
    {
        if (clone == null)
        {
            return;
        }

        Reason = clone.Reason;
        RunBeforeUnload = clone.RunBeforeUnload;
    }

    /// <summary>
    /// A reason to include in the error reported by any operation the close interrupts, so a failure
    /// explains why it happened.
    /// </summary>
    public string Reason { get; set; }

    /// <summary>
    /// When true, the page's <c>beforeunload</c> handlers run, and a leave-page dialog they raise is reported
    /// through the <see cref="IPage.Dialog"/> event; the close then waits for it to be handled. Defaults to
    /// false, which closes the page without running them.
    /// </summary>
    public bool? RunBeforeUnload { get; set; }
}
