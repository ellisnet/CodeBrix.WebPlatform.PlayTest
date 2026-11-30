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

using System;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace CodeBrix.WebPlatform.PlayTest; //was previously: Microsoft.Playwright;

public partial interface IPage : IAsyncDisposable
{
    /// <summary>
    /// Runs the test author's own JavaScript in the page and returns its result as JSON. The expression may be a
    /// plain expression, or the text of a function, which is called with <paramref name="arg"/>; when it returns
    /// a promise, the call waits for it. It runs in the main frame and works under the page's
    /// Content-Security-Policy.
    /// </summary>
    /// <param name="expression">A JavaScript expression, or the text of a function to call.</param>
    /// <param name="arg">An optional value passed to the function, serialised as JSON.</param>
    /// <returns>The result as a <see cref="System.Text.Json.JsonElement"/>, or null when the script returned nothing.</returns>
    Task<JsonElement?> EvaluateAsync(string expression, object arg = default);

    /// <summary>
    /// Intercepts the page's requests whose URL matches <paramref name="url"/> and passes each one to
    /// <paramref name="handler"/>, which must fulfil, abort, continue or fall back the request. Page routes run
    /// before the context's routes, and a route added later runs before earlier ones.
    /// </summary>
    /// <param name="url">The URLs to intercept: a glob pattern (* matches any characters except '/', ** matches any characters), a regular expression, or a predicate. A relative pattern is resolved against the context's BaseURL.</param>
    /// <param name="handler">Called for each matching request with the <see cref="IRoute"/> to settle it.</param>
    /// <param name="options">Optional settings, such as how many times the route applies.</param>
    /// <returns>An object that removes the route when disposed.</returns>
    Task<IAsyncDisposable> RouteAsync(string url, Func<IRoute, Task> handler, PageRouteOptions options = default);

    /// <summary>
    /// Intercepts the page's requests whose URL matches <paramref name="url"/> and passes each one to
    /// <paramref name="handler"/>, which must fulfil, abort, continue or fall back the request. Page routes run
    /// before the context's routes, and a route added later runs before earlier ones.
    /// </summary>
    /// <param name="url">The URLs to intercept: a glob pattern (* matches any characters except '/', ** matches any characters), a regular expression, or a predicate. A relative pattern is resolved against the context's BaseURL.</param>
    /// <param name="handler">Called for each matching request with the <see cref="IRoute"/> to settle it.</param>
    /// <param name="options">Optional settings, such as how many times the route applies.</param>
    /// <returns>An object that removes the route when disposed.</returns>
    Task<IAsyncDisposable> RouteAsync(Regex url, Func<IRoute, Task> handler, PageRouteOptions options = default);

    /// <summary>
    /// Intercepts the page's requests whose URL matches <paramref name="url"/> and passes each one to
    /// <paramref name="handler"/>, which must fulfil, abort, continue or fall back the request. Page routes run
    /// before the context's routes, and a route added later runs before earlier ones.
    /// </summary>
    /// <param name="url">The URLs to intercept: a glob pattern (* matches any characters except '/', ** matches any characters), a regular expression, or a predicate. A relative pattern is resolved against the context's BaseURL.</param>
    /// <param name="handler">Called for each matching request with the <see cref="IRoute"/> to settle it.</param>
    /// <param name="options">Optional settings, such as how many times the route applies.</param>
    /// <returns>An object that removes the route when disposed.</returns>
    Task<IAsyncDisposable> RouteAsync(Func<string, bool> url, Func<IRoute, Task> handler, PageRouteOptions options = default);

    /// <summary>Removes a route added with <c>IPage.RouteAsync</c> for the same URL pattern.</summary>
    /// <param name="url">The URL pattern the route was added with.</param>
    /// <param name="handler">The handler to remove. When it is null, every handler for <paramref name="url"/> is removed.</param>
    Task UnrouteAsync(string url, Func<IRoute, Task> handler);

    /// <summary>Removes a route added with <c>IPage.RouteAsync</c> for the same URL pattern.</summary>
    /// <param name="url">The URL pattern the route was added with.</param>
    /// <param name="handler">The handler to remove. When it is null, every handler for <paramref name="url"/> is removed.</param>
    Task UnrouteAsync(Regex url, Func<IRoute, Task> handler);

    /// <summary>Removes a route added with <c>IPage.RouteAsync</c> for the same URL pattern.</summary>
    /// <param name="url">The URL pattern the route was added with.</param>
    /// <param name="handler">The handler to remove. When it is null, every handler for <paramref name="url"/> is removed.</param>
    Task UnrouteAsync(Func<string, bool> url, Func<IRoute, Task> handler);
}
