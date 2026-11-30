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
/// <para>
/// A network request sent by a page, as reported to the <c>Request</c>, <c>Response</c>,
/// <c>RequestFinished</c> and <c>RequestFailed</c> events of a page or context and returned by the request
/// waits.
/// </para>
/// <para>
/// A request that is redirected becomes a new request for the new URL; the two are linked through
/// <see cref="IRequest.RedirectedTo"/> and <see cref="IRequest.RedirectedFrom"/>.
/// </para>
/// </summary>
public partial interface IRequest
{
    /// <summary>
    /// Reads every header of the request as the browser finally sent it, including headers the browser adds
    /// itself, such as cookies.
    /// </summary>
    /// <returns>The headers, names in lower case. Values of a header that appears more than once are joined.</returns>
    Task<Dictionary<string, string>> AllHeadersAsync();

    /// <summary>
    /// Why the request failed, such as a network error text; null when it has not failed.
    /// </summary>
    string Failure { get; }

    /// <summary>
    /// The request headers known when the request started, names in lower case. It may lack headers the browser
    /// adds later, such as cookies; <see cref="IRequest.AllHeadersAsync"/> has the full set.
    /// </summary>
    Dictionary<string, string> Headers { get; }

    /// <summary>
    /// Reads every header of the request as a list of name and value pairs, keeping the original name case and
    /// repeated headers as separate entries.
    /// </summary>
    /// <returns>The headers in the order the browser reports them.</returns>
    Task<IReadOnlyList<Header>> HeadersArrayAsync();

    /// <summary>
    /// Reads one request header, ignoring the case of its name.
    /// </summary>
    /// <param name="name">The header name.</param>
    /// <returns>The value (repeated values joined), or null when the header is absent.</returns>
    Task<string> HeaderValueAsync(string name);

    /// <summary>
    /// True when the request loads the page document itself (a navigation), false for the resources and data
    /// calls the page makes.
    /// </summary>
    bool IsNavigationRequest { get; }

    /// <summary>
    /// The HTTP method, such as <c>"GET"</c> or <c>"POST"</c>.
    /// </summary>
    string Method { get; }

    /// <summary>
    /// The request body as text, or null when the request has none.
    /// </summary>
    string PostData { get; }

    /// <summary>
    /// The request body as raw bytes, or null when the request has none.
    /// </summary>
    byte[] PostDataBuffer { get; }

    /// <summary>
    /// Parses the request body as JSON. A form-encoded body is returned as an object of its fields.
    /// </summary>
    /// <returns>The parsed body, or null when the request has none.</returns>
    JsonElement? PostDataJSON();

    /// <summary>
    /// The request that the server redirected to this one, or null when this request was not the result of a
    /// redirect.
    /// </summary>
    IRequest RedirectedFrom { get; }

    /// <summary>
    /// The new request the server redirected this one to, or null when it was not redirected.
    /// </summary>
    IRequest RedirectedTo { get; }

    /// <summary>
    /// What the request is for, as the browser classifies it: for example <c>"document"</c>,
    /// <c>"stylesheet"</c>, <c>"image"</c>, <c>"font"</c>, <c>"script"</c>, <c>"fetch"</c>, <c>"xhr"</c>,
    /// <c>"websocket"</c> or <c>"other"</c>.
    /// </summary>
    string ResourceType { get; }

    /// <summary>
    /// Waits for the response to this request to arrive.
    /// </summary>
    /// <returns>The response, or null when the request failed without one.</returns>
    Task<IResponse> ResponseAsync();

    /// <summary>
    /// The response to this request if it has already arrived, otherwise null. Unlike
    /// <see cref="IRequest.ResponseAsync"/> it never waits.
    /// </summary>
    IResponse ExistingResponse { get; }

    /// <summary>
    /// The URL of the request.
    /// </summary>
    string Url { get; }
}
