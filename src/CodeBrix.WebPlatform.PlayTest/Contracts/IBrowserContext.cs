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
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace CodeBrix.WebPlatform.PlayTest; //was previously: Microsoft.Playwright;

/// <summary>
/// <para>
/// An isolated browser session inside one browser: its own cookies, local storage, permissions,
/// routes and default timeouts, shared by every page (tab) it opens. Contexts never see each other's
/// state, so two contexts in one test act as two separate users.
/// </para>
/// <para>
/// A fresh context per test is the normal pattern. Close it (or dispose it) at the end of the test; any
/// keys still held down are released and its downloaded files are deleted.
/// </para>
/// </summary>
public partial interface IBrowserContext
{
    /// <summary>
    /// Raised when the context closes: through <see cref="IBrowserContext.CloseAsync"/>, because its browser
    /// closed, or because the browser process ended.
    /// </summary>
    event EventHandler<IBrowserContext> Close;

    /// <summary>
    /// Raised when script in any page of this context writes to the console, such as <c>console.log</c>.
    /// Use <see cref="IPage.Console"/> to listen to one page only.
    /// </summary>
    event EventHandler<IConsoleMessage> Console;

    /// <summary>
    /// <para>
    /// Raised when any page of this context opens a JavaScript dialog (<c>alert</c>, <c>confirm</c>,
    /// <c>prompt</c> or <c>beforeunload</c>).
    /// </para>
    /// <para>
    /// The handler must call <see cref="IDialog.AcceptAsync"/> or <see cref="IDialog.DismissAsync"/>, or the
    /// page stays blocked and actions on it never finish. With no Dialog handler on the page or the context,
    /// the dialog is dismissed automatically.
    /// </para>
    /// </summary>
    event EventHandler<IDialog> Dialog;

    /// <summary>
    /// Raised when a dialog opened by a page of this context has closed, whether it was accepted, dismissed
    /// or closed by hand in a headed browser.
    /// </summary>
    event EventHandler<IDialog> DialogClosed;

    /// <summary>
    /// Raised when a page of this context starts a download. The <see cref="IDownload"/> gives the file once it
    /// has finished.
    /// </summary>
    event EventHandler<IDownload> Download;

    /// <summary>
    /// Raised when a new page opens in this context, whether from <see cref="IBrowserContext.NewPageAsync"/> or
    /// from the application (a link with <c>target="_blank"</c>, <c>window.open</c>). To wait for one during an
    /// action, use <see cref="IBrowserContext.RunAndWaitForPageAsync"/>.
    /// </summary>
    event EventHandler<IPage> Page;

    /// <summary>
    /// Raised when any page of this context closes. Use <see cref="IPage.Close"/> to listen to one page only.
    /// </summary>
    event EventHandler<IPage> PageClose;

    /// <summary>
    /// Raised when the page <c>load</c> event fires in any page of this context. Use <see cref="IPage.Load"/> to
    /// listen to one page only.
    /// </summary>
    event EventHandler<IPage> PageLoad;

    /// <summary>
    /// Raised when any page of this context sends a network request. The request is read-only here; to change or
    /// stop requests, add a route with <c>IBrowserContext.RouteAsync</c>.
    /// </summary>
    event EventHandler<IRequest> Request;

    /// <summary>
    /// Raised when a request from any page of this context fails without a response, for example because of a
    /// network error or because a route aborted it. An HTTP error status such as 404 is not a failure: those
    /// requests finish normally.
    /// </summary>
    event EventHandler<IRequest> RequestFailed;

    /// <summary>
    /// Raised when a request from any page of this context has completed, with its response body fully
    /// received.
    /// </summary>
    event EventHandler<IRequest> RequestFinished;

    /// <summary>
    /// Raised when the status and headers of a response arrive for a request from any page of this context.
    /// The body may still be arriving.
    /// </summary>
    event EventHandler<IResponse> Response;

    /// <summary>
    /// Adds cookies to this context; every page of the context sees them. Each cookie needs either a
    /// <c>Url</c>, or both a <c>Domain</c> and a <c>Path</c>.
    /// </summary>
    /// <param name="cookies">The cookies to add.</param>
    Task AddCookiesAsync(IEnumerable<Cookie> cookies);

    /// <summary>
    /// The browser that owns this context.
    /// </summary>
    IBrowser Browser { get; }

    /// <summary>
    /// Removes cookies from this context: all of them when no options are given, otherwise only those that match
    /// every filter given (name, domain, path).
    /// </summary>
    /// <param name="options">Filters that choose which cookies to remove.</param>
    Task ClearCookiesAsync(BrowserContextClearCookiesOptions options = default);

    /// <summary>
    /// Takes back every permission granted to this context with <see cref="IBrowserContext.GrantPermissionsAsync"/>.
    /// </summary>
    Task ClearPermissionsAsync();

    /// <summary>
    /// Closes the context and every page in it, releases held keys and deletes its downloaded files. Calling it
    /// on a context that is already closed does nothing.
    /// </summary>
    /// <param name="options">Settings for closing, such as the reason reported to operations that are interrupted.</param>
    Task CloseAsync(BrowserContextCloseOptions options = default);

    /// <summary>
    /// Reads the cookies of this context that would be sent to the given URL or URLs.
    /// </summary>
    /// <param name="urls">The URL, or URLs, whose cookies are wanted.</param>
    /// <returns>The matching cookies, with their full details.</returns>
    Task<IReadOnlyList<BrowserContextCookiesResult>> CookiesAsync(string urls);

    /// <summary>
    /// Reads the cookies of this context that would be sent to the given URL or URLs.
    /// </summary>
    /// <param name="urls">The URL, or URLs, whose cookies are wanted.</param>
    /// <returns>The matching cookies, with their full details.</returns>
    Task<IReadOnlyList<BrowserContextCookiesResult>> CookiesAsync(IEnumerable<string> urls);

    /// <summary>
    /// Reads every cookie of this context.
    /// </summary>
    /// <returns>The cookies, with their full details.</returns>
    Task<IReadOnlyList<BrowserContextCookiesResult>> CookiesAsync();

    /// <summary>
    /// Grants browser permissions (such as <c>"notifications"</c>, <c>"camera"</c> or <c>"microphone"</c>) to
    /// pages of this context, so the permission prompt never appears.
    /// </summary>
    /// <param name="permissions">The permission names to grant.</param>
    /// <param name="options">Settings such as the one origin the grant is limited to.</param>
    Task GrantPermissionsAsync(IEnumerable<string> permissions, BrowserContextGrantPermissionsOptions options = default);

    /// <summary>
    /// True once the context has closed.
    /// </summary>
    bool IsClosed { get; }

    /// <summary>
    /// Opens a new page (tab) in this context.
    /// </summary>
    /// <returns>The new page, at <c>about:blank</c>.</returns>
    Task<IPage> NewPageAsync();

    /// <summary>
    /// The pages of this context that are open now, including pages the application opened itself.
    /// </summary>
    IReadOnlyList<IPage> Pages { get; }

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
    Task<IAsyncDisposable> RouteAsync(string url, Action<IRoute> handler, BrowserContextRouteOptions options = default);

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
    Task<IAsyncDisposable> RouteAsync(Regex url, Action<IRoute> handler, BrowserContextRouteOptions options = default);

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
    Task<IAsyncDisposable> RouteAsync(Func<string, bool> url, Action<IRoute> handler, BrowserContextRouteOptions options = default);

    /// <summary>
    /// Sets the default time limit for navigation in every page of this context: going to a URL, reloading,
    /// going back or forward, and waiting for a URL or load state. A page's own setting takes precedence.
    /// </summary>
    /// <param name="timeout">The limit in milliseconds; 0 means no limit. The starting value is 30000.</param>
    void SetDefaultNavigationTimeout(float timeout);

    /// <summary>
    /// Sets the default time limit for actions and waits in every page of this context. It also applies to
    /// navigation unless <see cref="IBrowserContext.SetDefaultNavigationTimeout"/> is set. A page's own setting
    /// takes precedence.
    /// </summary>
    /// <param name="timeout">The limit in milliseconds; 0 means no limit. The starting value is 30000.</param>
    void SetDefaultTimeout(float timeout);

    /// <summary>
    /// Adds HTTP headers to every request sent by pages of this context. A page's own extra headers are
    /// combined with these, the page's value winning where both set the same header.
    /// </summary>
    /// <param name="headers">The header names and values to add.</param>
    Task SetExtraHTTPHeadersAsync(IEnumerable<KeyValuePair<string, string>> headers);

    /// <summary>
    /// Takes every page of this context offline, or back online. While offline, requests fail as if there were no
    /// network.
    /// </summary>
    /// <param name="offline">True to go offline, false to go back online.</param>
    Task SetOfflineAsync(bool offline);

    /// <summary>
    /// Captures this context's saved sign-in state: its cookies and the localStorage of each origin, as JSON. A
    /// later context can start from it, so a test does not have to sign in again.
    /// </summary>
    /// <param name="options">Settings such as a file path to write the state to.</param>
    /// <returns>The state as a JSON string.</returns>
    Task<string> StorageStateAsync(BrowserContextStorageStateOptions options = default);

    /// <summary>
    /// Replaces this context's cookies and localStorage with a saved sign-in state written earlier by
    /// <see cref="IBrowserContext.StorageStateAsync"/>.
    /// </summary>
    /// <param name="storageStatePath">The path of the JSON file that holds the saved state.</param>
    Task SetStorageStateAsync(string storageStatePath);

    /// <summary>
    /// Removes every route added to this context with <c>IBrowserContext.RouteAsync</c>.
    /// </summary>
    /// <param name="options">Settings that say whether to wait for handlers that are still running.</param>
    Task UnrouteAllAsync(BrowserContextUnrouteAllOptions options = default);

    /// <summary>
    /// Removes a route added to this context with <c>IBrowserContext.RouteAsync</c>. With no handler, every
    /// route for the pattern is removed.
    /// </summary>
    /// <param name="url">The same pattern that was passed when the route was added.</param>
    /// <param name="handler">The handler to remove; when null, every handler for the pattern is removed.</param>
    Task UnrouteAsync(string url, Action<IRoute> handler = default);

    /// <summary>
    /// Removes a route added to this context with <c>IBrowserContext.RouteAsync</c>. With no handler, every
    /// route for the pattern is removed.
    /// </summary>
    /// <param name="url">The same pattern that was passed when the route was added.</param>
    /// <param name="handler">The handler to remove; when null, every handler for the pattern is removed.</param>
    Task UnrouteAsync(Regex url, Action<IRoute> handler = default);

    /// <summary>
    /// Removes a route added to this context with <c>IBrowserContext.RouteAsync</c>. With no handler, every
    /// route for the pattern is removed.
    /// </summary>
    /// <param name="url">The same pattern that was passed when the route was added.</param>
    /// <param name="handler">The handler to remove; when null, every handler for the pattern is removed.</param>
    Task UnrouteAsync(Func<string, bool> url, Action<IRoute> handler = default);

    /// <summary>
    /// Waits until a page of this context writes a console message (one that matches the predicate, when one is
    /// given).
    /// </summary>
    /// <param name="options">Settings such as a predicate and the time limit.</param>
    /// <returns>The console message.</returns>
    Task<IConsoleMessage> WaitForConsoleMessageAsync(BrowserContextWaitForConsoleMessageOptions options = default);

    /// <summary>
    /// Starts waiting for a console message from a page of this context, runs <paramref name="action"/>, and
    /// returns the first matching message written while or after it ran.
    /// </summary>
    /// <param name="action">The test code that causes the message, such as a click.</param>
    /// <param name="options">Settings such as a predicate and the time limit.</param>
    /// <returns>The console message.</returns>
    Task<IConsoleMessage> RunAndWaitForConsoleMessageAsync(Func<Task> action, BrowserContextRunAndWaitForConsoleMessageOptions options = default);

    /// <summary>
    /// Waits until a new page opens in this context (one that matches the predicate, when one is given).
    /// </summary>
    /// <param name="options">Settings such as a predicate and the time limit.</param>
    /// <returns>The new page.</returns>
    Task<IPage> WaitForPageAsync(BrowserContextWaitForPageOptions options = default);

    /// <summary>
    /// Starts waiting for a new page in this context, runs <paramref name="action"/>, and returns the first
    /// matching page that opened while or after it ran. Use it around the click that opens a new tab.
    /// </summary>
    /// <param name="action">The test code that opens the page, such as a click on a link.</param>
    /// <param name="options">Settings such as a predicate and the time limit.</param>
    /// <returns>The new page.</returns>
    Task<IPage> RunAndWaitForPageAsync(Func<Task> action, BrowserContextRunAndWaitForPageOptions options = default);
}
