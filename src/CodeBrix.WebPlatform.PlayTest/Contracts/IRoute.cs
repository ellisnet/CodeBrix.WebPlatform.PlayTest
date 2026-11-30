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

using System.Threading.Tasks;

namespace CodeBrix.WebPlatform.PlayTest; //was previously: Microsoft.Playwright;

/// <summary>
/// <para>
/// A request held by a route handler (see <c>IPage.RouteAsync</c> and <c>IBrowserContext.RouteAsync</c>).
/// </para>
/// <para>
/// The handler must end it in exactly one way: <see cref="IRoute.FulfillAsync"/> answers with a made-up
/// response, <see cref="IRoute.AbortAsync"/> fails it, <see cref="IRoute.ContinueAsync"/> sends it on to the
/// network, and <see cref="IRoute.FallbackAsync"/> passes it to the next matching handler. To delay a
/// response, wait in the handler before continuing.
/// </para>
/// </summary>
public partial interface IRoute
{
    /// <summary>
    /// Fails the request, as if the network had failed. The page sees a network error.
    /// </summary>
    /// <param name="errorCode">The kind of failure, one of the <see cref="RequestAbortErrorCode"/> values. The default is <see cref="RequestAbortErrorCode.Failed"/>.</param>
    Task AbortAsync(string errorCode = default);

    /// <summary>
    /// Sends the request on to the network, with any changes given in the options, without asking other
    /// handlers.
    /// </summary>
    /// <param name="options">Changes to the request, such as extra headers or another URL.</param>
    Task ContinueAsync(RouteContinueOptions options = default);

    /// <summary>
    /// Passes the request to the next handler whose pattern matches it (handlers added earlier, then the
    /// context's handlers), with any changes given in the options. When no other handler matches, the request
    /// goes on to the network.
    /// </summary>
    /// <param name="options">Changes to the request, which later handlers see.</param>
    Task FallbackAsync(RouteFallbackOptions options = default);

    /// <summary>
    /// Answers the request with a response made by the test; the request never reaches the network.
    /// </summary>
    /// <param name="options">The response to give: status, headers, and a body as text, bytes, JSON or a file.</param>
    Task FulfillAsync(RouteFulfillOptions options = default);

    /// <summary>
    /// The request being handled.
    /// </summary>
    IRequest Request { get; }
}
