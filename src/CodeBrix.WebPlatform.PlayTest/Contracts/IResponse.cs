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

using System.Collections.Generic;
using System.Text.Json;
using System.Threading.Tasks;

namespace CodeBrix.WebPlatform.PlayTest; //was previously: Microsoft.Playwright;

/// <summary>
/// The response to a network request sent by a page: its status, headers and body. Navigation methods
/// return the response of the main document, and the response events and waits report every other one.
/// </summary>
public partial interface IResponse
{
    /// <summary>
    /// Reads every header of the response, including headers the browser receives but does not show to
    /// scripts, such as <c>Set-Cookie</c>.
    /// </summary>
    /// <returns>The headers, names in lower case. Values of a header that appears more than once are joined.</returns>
    Task<Dictionary<string, string>> AllHeadersAsync();

    /// <summary>
    /// Waits for the whole body and returns it as raw bytes. Not supported on Firefox for the error response of a
    /// navigation that Firefox does not display (for example a 404 answered with JSON): the call fails with a message
    /// saying the test cannot pass on Firefox.
    /// </summary>
    /// <returns>The response body.</returns>
    Task<byte[]> BodyAsync();

    /// <summary>
    /// Waits until the response body has been received in full.
    /// </summary>
    /// <returns>Null when the response finished, or the failure text when it did not.</returns>
    Task<string> FinishedAsync();

    /// <summary>
    /// The response headers, names in lower case. It may lack headers that scripts cannot see;
    /// <see cref="IResponse.AllHeadersAsync"/> has the full set.
    /// </summary>
    Dictionary<string, string> Headers { get; }

    /// <summary>
    /// Reads every header of the response as a list of name and value pairs, keeping the original name case and
    /// repeated headers, such as several <c>Set-Cookie</c> lines, as separate entries.
    /// </summary>
    /// <returns>The headers in the order the browser reports them.</returns>
    Task<IReadOnlyList<Header>> HeadersArrayAsync();

    /// <summary>
    /// Reads one response header, ignoring the case of its name.
    /// </summary>
    /// <param name="name">The header name.</param>
    /// <returns>The value (repeated values joined), or null when the header is absent.</returns>
    Task<string> HeaderValueAsync(string name);

    /// <summary>
    /// Reads every value of one response header, ignoring the case of its name.
    /// </summary>
    /// <param name="name">The header name.</param>
    /// <returns>The values in order; empty when the header is absent.</returns>
    Task<IReadOnlyList<string>> HeaderValuesAsync(string name);

    /// <summary>
    /// Waits for the whole body and parses it as JSON.
    /// </summary>
    /// <returns>The parsed body.</returns>
    Task<JsonElement?> JsonAsync();

    /// <summary>
    /// True when the status is a success: 200 to 299.
    /// </summary>
    bool Ok { get; }

    /// <summary>
    /// The request this response answers.
    /// </summary>
    IRequest Request { get; }

    /// <summary>
    /// The HTTP status code, such as 200 or 404.
    /// </summary>
    int Status { get; }

    /// <summary>
    /// The HTTP status text, such as <c>"OK"</c>. Empty when the server sent none (as HTTP/2 servers do).
    /// </summary>
    string StatusText { get; }

    /// <summary>
    /// Waits for the whole body and returns it as text.
    /// </summary>
    /// <returns>The response body decoded as text.</returns>
    Task<string> TextAsync();

    /// <summary>
    /// The URL of the response.
    /// </summary>
    string Url { get; }
}
