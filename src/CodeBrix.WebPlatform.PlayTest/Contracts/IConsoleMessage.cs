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
// members outside the supported scope removed, documentation rewritten.

namespace CodeBrix.WebPlatform.PlayTest; //was previously: Microsoft.Playwright;

/// <summary>
/// A message written to the browser console by script in a page (<c>console.log</c>, <c>console.error</c>
/// and the rest), as reported by the <c>Console</c> event of a page or context.
/// </summary>
public partial interface IConsoleMessage
{
    /// <summary>
    /// Where the message was written from: the script URL followed by the line and column numbers (counted from
    /// 0), as <c>url:line:column</c>.
    /// </summary>
    string Location { get; }

    /// <summary>
    /// The page that wrote the message.
    /// </summary>
    IPage Page { get; }

    /// <summary>
    /// The text of the message, with its arguments formatted as the browser console shows them.
    /// </summary>
    string Text { get; }

    /// <summary>
    /// When the message was written, in milliseconds since the Unix epoch.
    /// </summary>
    float Timestamp { get; }

    /// <summary>
    /// The console method used: for example <c>"log"</c>, <c>"debug"</c>, <c>"info"</c>, <c>"error"</c>,
    /// <c>"warning"</c>, <c>"dir"</c>, <c>"table"</c>, <c>"trace"</c>, <c>"assert"</c> or <c>"count"</c>.
    /// </summary>
    string Type { get; }
}
