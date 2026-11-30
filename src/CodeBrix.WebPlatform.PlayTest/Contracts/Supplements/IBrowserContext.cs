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
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace CodeBrix.WebPlatform.PlayTest; //was previously: Microsoft.Playwright;

public partial interface IBrowserContext : IAsyncDisposable
{
    /// <summary>
    /// <para>
    /// Intercepts the requests of every page of this context whose URL matches <paramref name="url"/>, and hands
    /// each one to <paramref name="handler"/>. The handler must fulfil, abort, continue or fall back the
    /// <see cref="IRoute"/>; it can wait before continuing to simulate a slow response.
    /// </para>
    /// <para>
    /// When several routes match, the one added last runs first. Routes added on a page run before the
    /// context's routes.
    /// </para>
    /// </summary>
    /// <param name="url">The URLs to intercept: a glob string (<c>*</c> matches any characters except <c>/</c>, <c>**</c> matches any characters), a regular expression, or a predicate on the URL. A relative pattern is resolved against the context's base URL.</param>
    /// <param name="handler">Called with each intercepted request.</param>
    /// <param name="options">Settings such as how many times the route applies.</param>
    /// <returns>An object whose disposal removes the route again.</returns>
    Task<IAsyncDisposable> RouteAsync(string url, Func<IRoute, Task> handler, BrowserContextRouteOptions options = default);

    /// <summary>
    /// <para>
    /// Intercepts the requests of every page of this context whose URL matches <paramref name="url"/>, and hands
    /// each one to <paramref name="handler"/>. The handler must fulfil, abort, continue or fall back the
    /// <see cref="IRoute"/>; it can wait before continuing to simulate a slow response.
    /// </para>
    /// <para>
    /// When several routes match, the one added last runs first. Routes added on a page run before the
    /// context's routes.
    /// </para>
    /// </summary>
    /// <param name="url">The URLs to intercept: a glob string (<c>*</c> matches any characters except <c>/</c>, <c>**</c> matches any characters), a regular expression, or a predicate on the URL. A relative pattern is resolved against the context's base URL.</param>
    /// <param name="handler">Called with each intercepted request.</param>
    /// <param name="options">Settings such as how many times the route applies.</param>
    /// <returns>An object whose disposal removes the route again.</returns>
    Task<IAsyncDisposable> RouteAsync(Regex url, Func<IRoute, Task> handler, BrowserContextRouteOptions options = default);

    /// <summary>
    /// <para>
    /// Intercepts the requests of every page of this context whose URL matches <paramref name="url"/>, and hands
    /// each one to <paramref name="handler"/>. The handler must fulfil, abort, continue or fall back the
    /// <see cref="IRoute"/>; it can wait before continuing to simulate a slow response.
    /// </para>
    /// <para>
    /// When several routes match, the one added last runs first. Routes added on a page run before the
    /// context's routes.
    /// </para>
    /// </summary>
    /// <param name="url">The URLs to intercept: a glob string (<c>*</c> matches any characters except <c>/</c>, <c>**</c> matches any characters), a regular expression, or a predicate on the URL. A relative pattern is resolved against the context's base URL.</param>
    /// <param name="handler">Called with each intercepted request.</param>
    /// <param name="options">Settings such as how many times the route applies.</param>
    /// <returns>An object whose disposal removes the route again.</returns>
    Task<IAsyncDisposable> RouteAsync(Func<string, bool> url, Func<IRoute, Task> handler, BrowserContextRouteOptions options = default);

    /// <summary>
    /// Removes a route added to this context with <c>IBrowserContext.RouteAsync</c>. With no handler, every
    /// route for the pattern is removed.
    /// </summary>
    /// <param name="url">The same pattern that was passed when the route was added.</param>
    /// <param name="handler">The handler to remove; when null, every handler for the pattern is removed.</param>
    Task UnrouteAsync(string url, Func<IRoute, Task> handler);

    /// <summary>
    /// Removes a route added to this context with <c>IBrowserContext.RouteAsync</c>. With no handler, every
    /// route for the pattern is removed.
    /// </summary>
    /// <param name="url">The same pattern that was passed when the route was added.</param>
    /// <param name="handler">The handler to remove; when null, every handler for the pattern is removed.</param>
    Task UnrouteAsync(Regex url, Func<IRoute, Task> handler);

    /// <summary>
    /// Removes a route added to this context with <c>IBrowserContext.RouteAsync</c>. With no handler, every
    /// route for the pattern is removed.
    /// </summary>
    /// <param name="url">The same pattern that was passed when the route was added.</param>
    /// <param name="handler">The handler to remove; when null, every handler for the pattern is removed.</param>
    Task UnrouteAsync(Func<string, bool> url, Func<IRoute, Task> handler);
}
