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

using System.Collections.Generic;

namespace CodeBrix.WebPlatform.PlayTest; //was previously: Microsoft.Playwright;

/// <summary>
/// The optional settings for <see cref="IRoute.FulfillAsync"/>. Every setting is optional: one left unset keeps its default.
/// </summary>
public class RouteFulfillOptions
{
    /// <summary>Creates a set of options with every option unset, so each keeps its default.</summary>
    public RouteFulfillOptions() { }

    /// <summary>Creates a copy of another set of options.</summary>
    /// <param name="clone">The options to copy. When it is null, every option is left unset.</param>
    public RouteFulfillOptions(RouteFulfillOptions clone)
    {
        if (clone == null)
        {
            return;
        }

        Body = clone.Body;
        BodyBytes = clone.BodyBytes;
        ContentType = clone.ContentType;
        Headers = clone.Headers;
        Json = clone.Json;
        Path = clone.Path;
        Status = clone.Status;
    }

    /// <summary>
    /// The response body, as text. Set only one of <c>Body</c>, <c>BodyBytes</c>, <c>Json</c> and
    /// <c>Path</c>.
    /// </summary>
    public string Body { get; set; }

    /// <summary>
    /// The response body, as raw bytes. Set only one of <c>Body</c>, <c>BodyBytes</c>, <c>Json</c> and
    /// <c>Path</c>.
    /// </summary>
    public byte[] BodyBytes { get; set; }

    /// <summary>
    /// The response's <c>Content-Type</c> header. Setting it is the same as adding that header to
    /// <c>Headers</c>.
    /// </summary>
    public string ContentType { get; set; }

    /// <summary>The response headers. Each value is sent as text.</summary>
    public IEnumerable<KeyValuePair<string, string>> Headers { get; set; }

    /// <summary>
    /// A value to send as the JSON response body. It is serialised to JSON, and the content type is set to
    /// <c>application/json</c> unless <c>ContentType</c> or a header says otherwise. Set only one of
    /// <c>Body</c>, <c>BodyBytes</c>, <c>Json</c> and <c>Path</c>.
    /// </summary>
    public object Json { get; set; }

    /// <summary>
    /// A file whose contents become the response body; the content type follows the file extension unless
    /// <c>ContentType</c> is set. A relative path is resolved against the current working directory. Set
    /// only one of <c>Body</c>, <c>BodyBytes</c>, <c>Json</c> and <c>Path</c>.
    /// </summary>
    public string Path { get; set; }

    /// <summary>The response's HTTP status code. Defaults to 200.</summary>
    public int? Status { get; set; }
}
