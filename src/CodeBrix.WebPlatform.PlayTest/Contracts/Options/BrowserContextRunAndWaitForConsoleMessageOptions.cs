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
/// The optional settings for <see cref="IBrowserContext.RunAndWaitForConsoleMessageAsync"/>. Every setting is optional: one left unset keeps its default.
/// </summary>
public class BrowserContextRunAndWaitForConsoleMessageOptions
{
    /// <summary>Creates a set of options with every option unset, so each keeps its default.</summary>
    public BrowserContextRunAndWaitForConsoleMessageOptions() { }

    /// <summary>Creates a copy of another set of options.</summary>
    /// <param name="clone">The options to copy. When it is null, every option is left unset.</param>
    public BrowserContextRunAndWaitForConsoleMessageOptions(BrowserContextRunAndWaitForConsoleMessageOptions clone)
    {
        if (clone == null)
        {
            return;
        }

        Predicate = clone.Predicate;
        Timeout = clone.Timeout;
    }

    /// <summary>
    /// A condition the awaited item must meet: <see cref="IBrowserContext.RunAndWaitForConsoleMessageAsync"/> ignores items for which this function returns false
    /// and keeps waiting for one for which it returns true. When unset, the first item ends the wait.
    /// </summary>
    public Func<IConsoleMessage, bool> Predicate { get; set; }

    /// <summary>
    /// Maximum time to wait, in milliseconds. Defaults to 30000 (30 seconds), or to the value set with
    /// <see cref="IBrowserContext.SetDefaultTimeout"/>. 0 means no limit. When the time runs out,
    /// <see cref="IBrowserContext.RunAndWaitForConsoleMessageAsync"/> throws <see cref="System.TimeoutException"/>.
    /// </summary>
    public float? Timeout { get; set; }
}
