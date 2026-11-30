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
/// One tab of a browser context. A test opens pages with <see cref="IBrowserContext.NewPageAsync"/>
/// or <see cref="IBrowser.NewPageAsync"/>, navigates them, finds elements with locators
/// (<see cref="IPage.Locator"/> and the <c>GetBy...</c> methods) and acts on them.
/// </para>
/// <para>
/// Locators and the page-level selector methods search the page's main frame only; elements inside
/// iframes are not found in this version. The page also raises events for what happens in it
/// (console messages, dialogs, downloads, network traffic) and offers matching <c>WaitFor...</c> and
/// <c>RunAndWaitFor...</c> methods.
/// </para>
/// </summary>
public partial interface IPage
{
    /// <summary>Raised once when the page has closed, whether by <see cref="IPage.CloseAsync"/>, by the page itself, or because its context or browser closed.</summary>
    event EventHandler<IPage> Close;

    /// <summary>Raised for each message the page's script writes to the console (<c>console.log</c>, <c>console.error</c> and the rest).</summary>
    event EventHandler<IConsoleMessage> Console;

    /// <summary>
    /// Raised when the page opens a JavaScript dialog (alert, confirm, prompt or beforeunload). The handler
    /// must call <see cref="IDialog.AcceptAsync"/> or <see cref="IDialog.DismissAsync"/>, or the page stays
    /// blocked. When neither the page nor its context has a Dialog handler, the dialog is dismissed automatically.
    /// </summary>
    event EventHandler<IDialog> Dialog;

    /// <summary>Raised when a dialog the page opened has closed, after it was accepted or dismissed.</summary>
    event EventHandler<IDialog> DialogClosed;

    /// <summary>Raised when the page's document has been parsed (the browser's <c>DOMContentLoaded</c> event), before images and other resources may have finished loading.</summary>
    event EventHandler<IPage> DOMContentLoaded;

    /// <summary>Raised when a download starts in the page. The <see cref="IDownload"/> gives the file once it has finished.</summary>
    event EventHandler<IDownload> Download;

    /// <summary>Raised when the page would open a file chooser, for example after a click on a file input. Choose the files with <c>IFileChooser.SetFilesAsync</c>; no dialog is shown.</summary>
    event EventHandler<IFileChooser> FileChooser;

    /// <summary>Raised when the page has fully loaded (the browser's <c>load</c> event), including images and other resources.</summary>
    event EventHandler<IPage> Load;

    /// <summary>Raised when an exception in the page's script is not caught. The argument is the error message, with its stack trace where the browser reports one.</summary>
    event EventHandler<string> PageError;

    /// <summary>Raised when this page opens a new tab or window. The new page is also reported by the context's <see cref="IBrowserContext.Page"/> event.</summary>
    event EventHandler<IPage> Popup;

    /// <summary>Raised when the page starts a network request. The request is for observing only; use <c>IPage.RouteAsync</c> to change or block requests.</summary>
    event EventHandler<IRequest> Request;

    /// <summary>Raised when a request gets no HTTP response, for example because of a network error or an abort. A response with an error status such as 404 or 500 is not a failure: it ends with <see cref="IPage.RequestFinished"/>.</summary>
    event EventHandler<IRequest> RequestFailed;

    /// <summary>Raised when a request has completed and its response body has been received.</summary>
    event EventHandler<IRequest> RequestFinished;

    /// <summary>Raised when the status and headers of a response to one of the page's requests have arrived.</summary>
    event EventHandler<IResponse> Response;

    /// <summary>Raised when the page opens a WebSocket connection.</summary>
    event EventHandler<IWebSocket> WebSocket;

    /// <summary>Makes this page the active tab of its browser window.</summary>
    Task BringToFrontAsync();

    /// <summary>
    /// Finds the element matching the CSS selector and checks it, like <see cref="ILocator.CheckAsync"/>.
    /// It uses the first matching element, unless the Strict option or the context's StrictSelectors setting is on, in which case more than one match fails.
    /// </summary>
    /// <param name="selector">A CSS selector for the checkbox or radio button.</param>
    /// <param name="options">Optional settings for the action.</param>
    Task CheckAsync(string selector, PageCheckOptions options = default);

    /// <summary>
    /// Finds the element matching the CSS selector and clicks it, like <see cref="ILocator.ClickAsync"/>.
    /// It uses the first matching element, unless the Strict option or the context's StrictSelectors setting is on, in which case more than one match fails.
    /// </summary>
    /// <param name="selector">A CSS selector for the element to click.</param>
    /// <param name="options">Optional settings for the click, such as the button, modifier keys and position.</param>
    Task ClickAsync(string selector, PageClickOptions options = default);

    /// <summary>
    /// Closes the page. By default the page's beforeunload handlers do not run; set
    /// <see cref="PageCloseOptions.RunBeforeUnload"/> to run them, in which case the page may stay open
    /// if it shows a beforeunload dialog that is dismissed.
    /// </summary>
    /// <param name="options">Optional settings for closing.</param>
    Task CloseAsync(PageCloseOptions options = default);

    /// <summary>Reads the current HTML markup of the page's main frame, including the doctype.</summary>
    /// <param name="options">Optional settings for reading the content.</param>
    /// <returns>The page's markup as it is now, after any changes the page's script has made.</returns>
    Task<string> ContentAsync(PageContentOptions options = default);

    /// <summary>The browser context this page belongs to.</summary>
    IBrowserContext Context { get; }

    /// <summary>
    /// Finds the element matching the CSS selector and double-clicks it, like <see cref="ILocator.DblClickAsync"/>.
    /// It uses the first matching element, unless the Strict option or the context's StrictSelectors setting is on, in which case more than one match fails.
    /// </summary>
    /// <param name="selector">A CSS selector for the element to double-click.</param>
    /// <param name="options">Optional settings for the double click.</param>
    Task DblClickAsync(string selector, PageDblClickOptions options = default);

    /// <summary>
    /// Drags the element matching <paramref name="source"/> and drops it on the element matching
    /// <paramref name="target"/>, like <see cref="ILocator.DragToAsync"/>. Each selector uses its first matching element, unless the Strict option or the context's StrictSelectors setting is on.
    /// Not supported on Firefox for HTML5 drag-and-drop (draggable elements and drop zones): the call fails
    /// with a message saying the test cannot pass on Firefox. Drags built on pointer events work there.
    /// </summary>
    /// <param name="source">A CSS selector for the element to drag.</param>
    /// <param name="target">A CSS selector for the element to drop onto.</param>
    /// <param name="options">Optional settings for the drag, such as the start and end points.</param>
    Task DragAndDropAsync(string source, string target, PageDragAndDropOptions options = default);

    /// <summary>
    /// Changes the media features the page sees, for example switching between the light and dark colour
    /// scheme during a test. A setting left unset keeps its current value.
    /// </summary>
    /// <param name="options">The media features to emulate.</param>
    Task EmulateMediaAsync(PageEmulateMediaOptions options = default);

    /// <summary>
    /// Runs the test author's own JavaScript in the page and returns its result converted to
    /// <typeparamref name="T"/>. The expression may be a plain expression, or the text of a function, which is
    /// called with <paramref name="arg"/>; when it returns a promise, the call waits for it. It runs in the
    /// main frame and works under the page's Content-Security-Policy.
    /// </summary>
    /// <typeparam name="T">The type the JSON result is deserialised into.</typeparam>
    /// <param name="expression">A JavaScript expression, or the text of a function to call.</param>
    /// <param name="arg">An optional value passed to the function, serialised as JSON.</param>
    /// <returns>The result of the script, deserialised to <typeparamref name="T"/>.</returns>
    Task<T> EvaluateAsync<T>(string expression, object arg = default);

    /// <summary>
    /// Finds the input, text area or editable element matching the CSS selector and replaces its content with
    /// <paramref name="value"/>, like <see cref="ILocator.FillAsync"/>. It uses the first matching element, unless the Strict option or the context's StrictSelectors setting is on, in which case more than one match fails.
    /// </summary>
    /// <param name="selector">A CSS selector for the element to fill.</param>
    /// <param name="value">The text to put in the element; an empty string clears it.</param>
    /// <param name="options">Optional settings for the action.</param>
    Task FillAsync(string selector, string value, PageFillOptions options = default);

    /// <summary>
    /// Finds the element matching the CSS selector and gives it the keyboard focus, like
    /// <see cref="ILocator.FocusAsync"/>. It uses the first matching element, unless the Strict option or the context's StrictSelectors setting is on, in which case more than one match fails.
    /// </summary>
    /// <param name="selector">A CSS selector for the element to focus.</param>
    /// <param name="options">Optional settings for the action.</param>
    Task FocusAsync(string selector, PageFocusOptions options = default);

    /// <summary>
    /// Finds the element matching the CSS selector and reads one of its attributes, like
    /// <see cref="ILocator.GetAttributeAsync"/>. It uses the first matching element, unless the Strict option or the context's StrictSelectors setting is on, in which case more than one match fails.
    /// </summary>
    /// <param name="selector">A CSS selector for the element.</param>
    /// <param name="name">The name of the attribute to read.</param>
    /// <param name="options">Optional settings for the call.</param>
    /// <returns>The attribute's value, or null when the element does not have the attribute.</returns>
    Task<string> GetAttributeAsync(string selector, string name, PageGetAttributeOptions options = default);

    /// <summary>Creates a locator for elements, usually images, whose <c>alt</c> attribute matches <paramref name="text"/>.</summary>
    /// <param name="text">The alternative text to match: a string (case-insensitive substring unless Exact is set) or a regular expression.</param>
    /// <param name="options">Optional settings, such as exact matching.</param>
    /// <returns>A lazy locator; nothing is searched until it is used.</returns>
    ILocator GetByAltText(string text, PageGetByAltTextOptions options = default);

    /// <summary>Creates a locator for elements, usually images, whose <c>alt</c> attribute matches <paramref name="text"/>.</summary>
    /// <param name="text">The alternative text to match: a string (case-insensitive substring unless Exact is set) or a regular expression.</param>
    /// <param name="options">Optional settings, such as exact matching.</param>
    /// <returns>A lazy locator; nothing is searched until it is used.</returns>
    ILocator GetByAltText(Regex text, PageGetByAltTextOptions options = default);

    /// <summary>
    /// Creates a locator for form controls whose label matches <paramref name="text"/>: the text of an
    /// associated <c>label</c> element, or the control's <c>aria-labelledby</c> or <c>aria-label</c>.
    /// </summary>
    /// <param name="text">The label text to match: a string (case-insensitive substring unless Exact is set) or a regular expression.</param>
    /// <param name="options">Optional settings, such as exact matching.</param>
    /// <returns>A lazy locator; nothing is searched until it is used.</returns>
    ILocator GetByLabel(string text, PageGetByLabelOptions options = default);

    /// <summary>
    /// Creates a locator for form controls whose label matches <paramref name="text"/>: the text of an
    /// associated <c>label</c> element, or the control's <c>aria-labelledby</c> or <c>aria-label</c>.
    /// </summary>
    /// <param name="text">The label text to match: a string (case-insensitive substring unless Exact is set) or a regular expression.</param>
    /// <param name="options">Optional settings, such as exact matching.</param>
    /// <returns>A lazy locator; nothing is searched until it is used.</returns>
    ILocator GetByLabel(Regex text, PageGetByLabelOptions options = default);

    /// <summary>Creates a locator for inputs and text areas whose <c>placeholder</c> attribute matches <paramref name="text"/>.</summary>
    /// <param name="text">The placeholder text to match: a string (case-insensitive substring unless Exact is set) or a regular expression.</param>
    /// <param name="options">Optional settings, such as exact matching.</param>
    /// <returns>A lazy locator; nothing is searched until it is used.</returns>
    ILocator GetByPlaceholder(string text, PageGetByPlaceholderOptions options = default);

    /// <summary>Creates a locator for inputs and text areas whose <c>placeholder</c> attribute matches <paramref name="text"/>.</summary>
    /// <param name="text">The placeholder text to match: a string (case-insensitive substring unless Exact is set) or a regular expression.</param>
    /// <param name="options">Optional settings, such as exact matching.</param>
    /// <returns>A lazy locator; nothing is searched until it is used.</returns>
    ILocator GetByPlaceholder(Regex text, PageGetByPlaceholderOptions options = default);

    /// <summary>
    /// Creates a locator for elements by their accessibility role, as the browser computes it, optionally
    /// narrowed by accessible name and states such as checked, expanded or disabled. This is the recommended
    /// way to find controls, because it matches what a user of assistive technology perceives.
    /// </summary>
    /// <param name="role">The role to match.</param>
    /// <param name="options">Optional settings, such as the accessible name and the states to require.</param>
    /// <returns>A lazy locator; nothing is searched until it is used.</returns>
    ILocator GetByRole(AriaRole role, PageGetByRoleOptions options = default);

    /// <summary>
    /// Creates a locator for elements whose test id attribute matches <paramref name="testId"/>. The attribute is
    /// <c>data-testid</c> unless it was changed with <see cref="ISelectors.SetTestIdAttribute"/>.
    /// </summary>
    /// <param name="testId">The test id to match: a string (matched exactly) or a regular expression.</param>
    /// <returns>A lazy locator; nothing is searched until it is used.</returns>
    ILocator GetByTestId(string testId);

    /// <summary>
    /// Creates a locator for elements whose test id attribute matches <paramref name="testId"/>. The attribute is
    /// <c>data-testid</c> unless it was changed with <see cref="ISelectors.SetTestIdAttribute"/>.
    /// </summary>
    /// <param name="testId">The test id to match: a string (matched exactly) or a regular expression.</param>
    /// <returns>A lazy locator; nothing is searched until it is used.</returns>
    ILocator GetByTestId(Regex testId);

    /// <summary>
    /// Creates a locator for elements that contain the given text. Whitespace is collapsed before matching, and
    /// the deepest element holding the text is matched.
    /// </summary>
    /// <param name="text">The text to match: a string (case-insensitive substring unless Exact is set) or a regular expression.</param>
    /// <param name="options">Optional settings, such as exact matching.</param>
    /// <returns>A lazy locator; nothing is searched until it is used.</returns>
    ILocator GetByText(string text, PageGetByTextOptions options = default);

    /// <summary>
    /// Creates a locator for elements that contain the given text. Whitespace is collapsed before matching, and
    /// the deepest element holding the text is matched.
    /// </summary>
    /// <param name="text">The text to match: a string (case-insensitive substring unless Exact is set) or a regular expression.</param>
    /// <param name="options">Optional settings, such as exact matching.</param>
    /// <returns>A lazy locator; nothing is searched until it is used.</returns>
    ILocator GetByText(Regex text, PageGetByTextOptions options = default);

    /// <summary>Creates a locator for elements whose <c>title</c> attribute matches <paramref name="text"/>.</summary>
    /// <param name="text">The title to match: a string (case-insensitive substring unless Exact is set) or a regular expression.</param>
    /// <param name="options">Optional settings, such as exact matching.</param>
    /// <returns>A lazy locator; nothing is searched until it is used.</returns>
    ILocator GetByTitle(string text, PageGetByTitleOptions options = default);

    /// <summary>Creates a locator for elements whose <c>title</c> attribute matches <paramref name="text"/>.</summary>
    /// <param name="text">The title to match: a string (case-insensitive substring unless Exact is set) or a regular expression.</param>
    /// <param name="options">Optional settings, such as exact matching.</param>
    /// <returns>A lazy locator; nothing is searched until it is used.</returns>
    ILocator GetByTitle(Regex text, PageGetByTitleOptions options = default);

    /// <summary>Navigates to the previous entry in the page's history and waits for it to load.</summary>
    /// <param name="options">Optional settings, such as the timeout and the load state to wait for.</param>
    /// <returns>The response of the main resource, or null when there is no previous entry or the navigation stayed within the same document.</returns>
    Task<IResponse> GoBackAsync(PageGoBackOptions options = default);

    /// <summary>Navigates to the next entry in the page's history and waits for it to load.</summary>
    /// <param name="options">Optional settings, such as the timeout and the load state to wait for.</param>
    /// <returns>The response of the main resource, or null when there is no next entry or the navigation stayed within the same document.</returns>
    Task<IResponse> GoForwardAsync(PageGoForwardOptions options = default);

    /// <summary>
    /// Navigates the page to <paramref name="url"/> and waits until it reaches the chosen load state
    /// (the <c>load</c> event by default). The call fails when the address cannot be reached or the
    /// navigation times out; a response with an error status such as 404 is still a successful navigation.
    /// </summary>
    /// <param name="url">The address to open. A relative address is resolved against the context's BaseURL.</param>
    /// <param name="options">Optional settings, such as the timeout and the load state to wait for.</param>
    /// <returns>The response of the main resource, or null when the navigation stayed within the same document (for example a change of the URL fragment).</returns>
    Task<IResponse> GotoAsync(string url, PageGotoOptions options = default);

    /// <summary>
    /// Finds the element matching the CSS selector and moves the mouse over it, like
    /// <see cref="ILocator.HoverAsync"/>. It uses the first matching element, unless the Strict option or the context's StrictSelectors setting is on, in which case more than one match fails.
    /// </summary>
    /// <param name="selector">A CSS selector for the element to hover over.</param>
    /// <param name="options">Optional settings for the action.</param>
    Task HoverAsync(string selector, PageHoverOptions options = default);

    /// <summary>
    /// Finds the element matching the CSS selector and reads its inner HTML, like <see cref="ILocator.InnerHTMLAsync"/>.
    /// It uses the first matching element, unless the Strict option or the context's StrictSelectors setting is on, in which case more than one match fails.
    /// </summary>
    /// <param name="selector">A CSS selector for the element.</param>
    /// <param name="options">Optional settings for the call.</param>
    /// <returns>The element's inner HTML markup.</returns>
    Task<string> InnerHTMLAsync(string selector, PageInnerHTMLOptions options = default);

    /// <summary>
    /// Finds the element matching the CSS selector and reads its rendered text, like <see cref="ILocator.InnerTextAsync"/>.
    /// It uses the first matching element, unless the Strict option or the context's StrictSelectors setting is on, in which case more than one match fails.
    /// </summary>
    /// <param name="selector">A CSS selector for the element.</param>
    /// <param name="options">Optional settings for the call.</param>
    /// <returns>The text as the user sees it, without hidden parts.</returns>
    Task<string> InnerTextAsync(string selector, PageInnerTextOptions options = default);

    /// <summary>
    /// Finds the input, text area or select element matching the CSS selector and reads its current value,
    /// like <see cref="ILocator.InputValueAsync"/>. It uses the first matching element, unless the Strict option or the context's StrictSelectors setting is on, in which case more than one match fails.
    /// </summary>
    /// <param name="selector">A CSS selector for the element.</param>
    /// <param name="options">Optional settings for the call.</param>
    /// <returns>The element's current value.</returns>
    Task<string> InputValueAsync(string selector, PageInputValueOptions options = default);

    /// <summary>
    /// Finds the checkbox or radio button matching the CSS selector and reports whether it is checked, like
    /// <see cref="ILocator.IsCheckedAsync"/>. It uses the first matching element, unless the Strict option or the context's StrictSelectors setting is on, in which case more than one match fails.
    /// </summary>
    /// <param name="selector">A CSS selector for the element.</param>
    /// <param name="options">Optional settings for the call.</param>
    /// <returns>True when the element is checked.</returns>
    Task<bool> IsCheckedAsync(string selector, PageIsCheckedOptions options = default);

    /// <summary>True once the page has closed.</summary>
    bool IsClosed { get; }

    /// <summary>
    /// Finds the element matching the CSS selector and reports whether it is disabled, like
    /// <see cref="ILocator.IsDisabledAsync"/>. It uses the first matching element, unless the Strict option or the context's StrictSelectors setting is on, in which case more than one match fails.
    /// </summary>
    /// <param name="selector">A CSS selector for the element.</param>
    /// <param name="options">Optional settings for the call.</param>
    /// <returns>True when the element is disabled.</returns>
    Task<bool> IsDisabledAsync(string selector, PageIsDisabledOptions options = default);

    /// <summary>
    /// Finds the element matching the CSS selector and reports whether a user could type into it, like
    /// <see cref="ILocator.IsEditableAsync"/>. It uses the first matching element, unless the Strict option or the context's StrictSelectors setting is on, in which case more than one match fails.
    /// </summary>
    /// <param name="selector">A CSS selector for the element.</param>
    /// <param name="options">Optional settings for the call.</param>
    /// <returns>True when the element is enabled and not read-only.</returns>
    Task<bool> IsEditableAsync(string selector, PageIsEditableOptions options = default);

    /// <summary>
    /// Finds the element matching the CSS selector and reports whether it is enabled, like
    /// <see cref="ILocator.IsEnabledAsync"/>. It uses the first matching element, unless the Strict option or the context's StrictSelectors setting is on, in which case more than one match fails.
    /// </summary>
    /// <param name="selector">A CSS selector for the element.</param>
    /// <param name="options">Optional settings for the call.</param>
    /// <returns>True when the element is enabled.</returns>
    Task<bool> IsEnabledAsync(string selector, PageIsEnabledOptions options = default);

    /// <summary>
    /// Reports, without waiting, whether the element matching the CSS selector is hidden, like
    /// <see cref="ILocator.IsHiddenAsync"/>. No matching element counts as hidden. It uses the first matching element, unless the Strict option or the context's StrictSelectors setting is on, in which case more than one match fails.
    /// </summary>
    /// <param name="selector">A CSS selector for the element.</param>
    /// <param name="options">Optional settings for the call.</param>
    /// <returns>True when no element matches or the element is not visible.</returns>
    Task<bool> IsHiddenAsync(string selector, PageIsHiddenOptions options = default);

    /// <summary>
    /// Reports, without waiting, whether the element matching the CSS selector is visible, like
    /// <see cref="ILocator.IsVisibleAsync"/>. No matching element counts as not visible. It uses the first matching element, unless the Strict option or the context's StrictSelectors setting is on, in which case more than one match fails.
    /// </summary>
    /// <param name="selector">A CSS selector for the element.</param>
    /// <param name="options">Optional settings for the call.</param>
    /// <returns>True when the element exists and is visible.</returns>
    Task<bool> IsVisibleAsync(string selector, PageIsVisibleOptions options = default);

    /// <summary>The page's keyboard, for pressing keys and typing text wherever the focus is.</summary>
    public IKeyboard Keyboard { get; }

    /// <summary>Reads the console messages the page has recorded since it last navigated to a new document (at most the latest 200), oldest first.</summary>
    /// <param name="options">Optional settings for the call.</param>
    /// <returns>The recorded console messages.</returns>
    Task<IReadOnlyList<IConsoleMessage>> ConsoleMessagesAsync(PageConsoleMessagesOptions options = default);

    /// <summary>Reads the uncaught script errors the page has recorded since it last navigated to a new document (at most the latest 200), oldest first.</summary>
    /// <returns>The error messages, the same text <see cref="IPage.PageError"/> reports.</returns>
    Task<IReadOnlyList<string>> PageErrorsAsync();

    /// <summary>
    /// Creates a locator for elements matching a CSS selector in the page's main frame. The locator is lazy:
    /// the selector is resolved each time the locator is used.
    /// </summary>
    /// <param name="selector">A CSS selector.</param>
    /// <param name="options">Optional filters, such as text the element must or must not contain.</param>
    /// <returns>A lazy locator; nothing is searched until it is used.</returns>
    ILocator Locator(string selector, PageLocatorOptions options = default);

    /// <summary>The page's mouse, for moving, pressing and scrolling at viewport coordinates.</summary>
    public IMouse Mouse { get; }

    /// <summary>Finds the page that opened this one, when this page is a popup.</summary>
    /// <returns>The opening page, or null when this page was not opened by another page or the opener has closed.</returns>
    Task<IPage> OpenerAsync();

    /// <summary>
    /// Finds the element matching the CSS selector, focuses it and presses a key or key combination on it, like
    /// <see cref="ILocator.PressAsync"/>. It uses the first matching element, unless the Strict option or the context's StrictSelectors setting is on, in which case more than one match fails.
    /// </summary>
    /// <param name="selector">A CSS selector for the element.</param>
    /// <param name="key">The key to press, such as <c>Enter</c>, <c>ArrowDown</c> or <c>a</c>, or a combination joined with <c>+</c>, such as <c>Control+A</c>.</param>
    /// <param name="options">Optional settings, such as the delay between key down and key up.</param>
    Task PressAsync(string selector, string key, PagePressOptions options = default);

    /// <summary>Reads the network requests the page has recorded so far (at most the latest 100), oldest first.</summary>
    /// <returns>The recorded requests.</returns>
    Task<IReadOnlyList<IRequest>> RequestsAsync();

    /// <summary>Reloads the page and waits until it reaches the chosen load state.</summary>
    /// <param name="options">Optional settings, such as the timeout and the load state to wait for.</param>
    /// <returns>The response of the main resource, or null when there was none.</returns>
    Task<IResponse> ReloadAsync(PageReloadOptions options = default);

    /// <summary>
    /// Intercepts the page's requests whose URL matches <paramref name="url"/> and passes each one to
    /// <paramref name="handler"/>, which must fulfil, abort, continue or fall back the request. Page routes run
    /// before the context's routes, and a route added later runs before earlier ones.
    /// </summary>
    /// <param name="url">The URLs to intercept: a glob pattern (* matches any characters except '/', ** matches any characters), a regular expression, or a predicate. A relative pattern is resolved against the context's BaseURL.</param>
    /// <param name="handler">Called for each matching request with the <see cref="IRoute"/> to settle it.</param>
    /// <param name="options">Optional settings, such as how many times the route applies.</param>
    /// <returns>An object that removes the route when disposed.</returns>
    Task<IAsyncDisposable> RouteAsync(string url, Action<IRoute> handler, PageRouteOptions options = default);

    /// <summary>
    /// Intercepts the page's requests whose URL matches <paramref name="url"/> and passes each one to
    /// <paramref name="handler"/>, which must fulfil, abort, continue or fall back the request. Page routes run
    /// before the context's routes, and a route added later runs before earlier ones.
    /// </summary>
    /// <param name="url">The URLs to intercept: a glob pattern (* matches any characters except '/', ** matches any characters), a regular expression, or a predicate. A relative pattern is resolved against the context's BaseURL.</param>
    /// <param name="handler">Called for each matching request with the <see cref="IRoute"/> to settle it.</param>
    /// <param name="options">Optional settings, such as how many times the route applies.</param>
    /// <returns>An object that removes the route when disposed.</returns>
    Task<IAsyncDisposable> RouteAsync(Regex url, Action<IRoute> handler, PageRouteOptions options = default);

    /// <summary>
    /// Intercepts the page's requests whose URL matches <paramref name="url"/> and passes each one to
    /// <paramref name="handler"/>, which must fulfil, abort, continue or fall back the request. Page routes run
    /// before the context's routes, and a route added later runs before earlier ones.
    /// </summary>
    /// <param name="url">The URLs to intercept: a glob pattern (* matches any characters except '/', ** matches any characters), a regular expression, or a predicate. A relative pattern is resolved against the context's BaseURL.</param>
    /// <param name="handler">Called for each matching request with the <see cref="IRoute"/> to settle it.</param>
    /// <param name="options">Optional settings, such as how many times the route applies.</param>
    /// <returns>An object that removes the route when disposed.</returns>
    Task<IAsyncDisposable> RouteAsync(Func<string, bool> url, Action<IRoute> handler, PageRouteOptions options = default);

    /// <summary>
    /// Captures the page's viewport, or the whole scrollable page with <see cref="PageScreenshotOptions.FullPage"/>,
    /// as an image. Captures use fixed settings (scale 1), so repeated captures of an unchanged page match.
    /// </summary>
    /// <param name="options">Optional settings, such as the image type, a clip region and a file to save to.</param>
    /// <returns>The image bytes (PNG unless another type is chosen).</returns>
    Task<byte[]> ScreenshotAsync(PageScreenshotOptions options = default);

    /// <summary>
    /// Finds the select element matching the CSS selector and selects the given options, like
    /// <c>ILocator.SelectOptionAsync</c>. It uses the first matching element, unless the Strict option or the context's StrictSelectors setting is on, in which case more than one match fails.
    /// </summary>
    /// <param name="selector">A CSS selector for the select element.</param>
    /// <param name="values">The options to select. A string matches an option's value or its label; a <see cref="SelectOptionValue"/> can match by value, label or index. An empty list clears the selection.</param>
    /// <param name="options">Optional settings for the action.</param>
    /// <returns>The values of the options that are selected afterwards.</returns>
    Task<IReadOnlyList<string>> SelectOptionAsync(string selector, string values, PageSelectOptionOptions options = default);

    /// <summary>
    /// Finds the select element matching the CSS selector and selects the given options, like
    /// <c>ILocator.SelectOptionAsync</c>. It uses the first matching element, unless the Strict option or the context's StrictSelectors setting is on, in which case more than one match fails.
    /// </summary>
    /// <param name="selector">A CSS selector for the select element.</param>
    /// <param name="values">The options to select. A string matches an option's value or its label; a <see cref="SelectOptionValue"/> can match by value, label or index. An empty list clears the selection.</param>
    /// <param name="options">Optional settings for the action.</param>
    /// <returns>The values of the options that are selected afterwards.</returns>
    Task<IReadOnlyList<string>> SelectOptionAsync(string selector, IEnumerable<string> values, PageSelectOptionOptions options = default);

    /// <summary>
    /// Finds the select element matching the CSS selector and selects the given options, like
    /// <c>ILocator.SelectOptionAsync</c>. It uses the first matching element, unless the Strict option or the context's StrictSelectors setting is on, in which case more than one match fails.
    /// </summary>
    /// <param name="selector">A CSS selector for the select element.</param>
    /// <param name="values">The options to select. A string matches an option's value or its label; a <see cref="SelectOptionValue"/> can match by value, label or index. An empty list clears the selection.</param>
    /// <param name="options">Optional settings for the action.</param>
    /// <returns>The values of the options that are selected afterwards.</returns>
    Task<IReadOnlyList<string>> SelectOptionAsync(string selector, SelectOptionValue values, PageSelectOptionOptions options = default);

    /// <summary>
    /// Finds the select element matching the CSS selector and selects the given options, like
    /// <c>ILocator.SelectOptionAsync</c>. It uses the first matching element, unless the Strict option or the context's StrictSelectors setting is on, in which case more than one match fails.
    /// </summary>
    /// <param name="selector">A CSS selector for the select element.</param>
    /// <param name="values">The options to select. A string matches an option's value or its label; a <see cref="SelectOptionValue"/> can match by value, label or index. An empty list clears the selection.</param>
    /// <param name="options">Optional settings for the action.</param>
    /// <returns>The values of the options that are selected afterwards.</returns>
    Task<IReadOnlyList<string>> SelectOptionAsync(string selector, IEnumerable<SelectOptionValue> values, PageSelectOptionOptions options = default);

    /// <summary>
    /// Finds the checkbox or radio button matching the CSS selector and checks or unchecks it, like
    /// <see cref="ILocator.SetCheckedAsync"/>. It uses the first matching element, unless the Strict option or the context's StrictSelectors setting is on, in which case more than one match fails.
    /// </summary>
    /// <param name="selector">A CSS selector for the element.</param>
    /// <param name="checkedState">True to check the element, false to uncheck it.</param>
    /// <param name="options">Optional settings for the action.</param>
    Task SetCheckedAsync(string selector, bool checkedState, PageSetCheckedOptions options = default);

    /// <summary>
    /// Sets the default maximum time, in milliseconds, for this page's navigations (<see cref="IPage.GotoAsync"/>,
    /// <see cref="IPage.ReloadAsync"/>, history moves and URL waits). It overrides the context's default and
    /// <see cref="IPage.SetDefaultTimeout"/>. The built-in default is 30000 ms; 0 means no limit.
    /// </summary>
    /// <param name="timeout">The maximum time in milliseconds.</param>
    void SetDefaultNavigationTimeout(float timeout);

    /// <summary>
    /// Sets the default maximum time, in milliseconds, for this page's actions and waits (and its navigations,
    /// unless <see cref="IPage.SetDefaultNavigationTimeout"/> is set). It overrides the context's default. The
    /// built-in default is 30000 ms; 0 means no limit.
    /// </summary>
    /// <param name="timeout">The maximum time in milliseconds.</param>
    void SetDefaultTimeout(float timeout);

    /// <summary>Adds HTTP headers to every request the page sends from now on, in addition to the context's extra headers.</summary>
    /// <param name="headers">The header names and values to send.</param>
    Task SetExtraHTTPHeadersAsync(IEnumerable<KeyValuePair<string, string>> headers);

    /// <summary>
    /// Finds the file input matching the CSS selector and sets the files it holds, like
    /// <c>ILocator.SetInputFilesAsync</c>. It uses the first matching element, unless the Strict option or the context's StrictSelectors setting is on, in which case more than one match fails.
    /// </summary>
    /// <param name="selector">A CSS selector for the file input.</param>
    /// <param name="files">The files: paths on disk (relative paths are resolved against the current directory) or in-memory <see cref="FilePayload"/> values. An empty list clears the input.</param>
    /// <param name="options">Optional settings for the action.</param>
    Task SetInputFilesAsync(string selector, string files, PageSetInputFilesOptions options = default);

    /// <summary>
    /// Finds the file input matching the CSS selector and sets the files it holds, like
    /// <c>ILocator.SetInputFilesAsync</c>. It uses the first matching element, unless the Strict option or the context's StrictSelectors setting is on, in which case more than one match fails.
    /// </summary>
    /// <param name="selector">A CSS selector for the file input.</param>
    /// <param name="files">The files: paths on disk (relative paths are resolved against the current directory) or in-memory <see cref="FilePayload"/> values. An empty list clears the input.</param>
    /// <param name="options">Optional settings for the action.</param>
    Task SetInputFilesAsync(string selector, IEnumerable<string> files, PageSetInputFilesOptions options = default);

    /// <summary>
    /// Finds the file input matching the CSS selector and sets the files it holds, like
    /// <c>ILocator.SetInputFilesAsync</c>. It uses the first matching element, unless the Strict option or the context's StrictSelectors setting is on, in which case more than one match fails.
    /// </summary>
    /// <param name="selector">A CSS selector for the file input.</param>
    /// <param name="files">The files: paths on disk (relative paths are resolved against the current directory) or in-memory <see cref="FilePayload"/> values. An empty list clears the input.</param>
    /// <param name="options">Optional settings for the action.</param>
    Task SetInputFilesAsync(string selector, FilePayload files, PageSetInputFilesOptions options = default);

    /// <summary>
    /// Finds the file input matching the CSS selector and sets the files it holds, like
    /// <c>ILocator.SetInputFilesAsync</c>. It uses the first matching element, unless the Strict option or the context's StrictSelectors setting is on, in which case more than one match fails.
    /// </summary>
    /// <param name="selector">A CSS selector for the file input.</param>
    /// <param name="files">The files: paths on disk (relative paths are resolved against the current directory) or in-memory <see cref="FilePayload"/> values. An empty list clears the input.</param>
    /// <param name="options">Optional settings for the action.</param>
    Task SetInputFilesAsync(string selector, IEnumerable<FilePayload> files, PageSetInputFilesOptions options = default);

    /// <summary>
    /// Changes the size of the page's viewport, for example to switch between landscape and portrait during a
    /// test. Set the size before navigating when the page lays itself out only once.
    /// </summary>
    /// <param name="width">The new width in CSS pixels.</param>
    /// <param name="height">The new height in CSS pixels.</param>
    Task SetViewportSizeAsync(int width, int height);

    /// <summary>
    /// Finds the element matching the CSS selector and taps it with a touch, like <see cref="ILocator.TapAsync"/>.
    /// It uses the first matching element, unless the Strict option or the context's StrictSelectors setting is on, in which case more than one match fails.
    /// </summary>
    /// <param name="selector">A CSS selector for the element to tap.</param>
    /// <param name="options">Optional settings for the action.</param>
    Task TapAsync(string selector, PageTapOptions options = default);

    /// <summary>
    /// Finds the element matching the CSS selector and reads its text content, like
    /// <see cref="ILocator.TextContentAsync"/>. It uses the first matching element, unless the Strict option or the context's StrictSelectors setting is on, in which case more than one match fails.
    /// </summary>
    /// <param name="selector">A CSS selector for the element.</param>
    /// <param name="options">Optional settings for the call.</param>
    /// <returns>The element's text content, hidden parts included, or null when it has none.</returns>
    Task<string> TextContentAsync(string selector, PageTextContentOptions options = default);

    /// <summary>Reads the title of the page's document.</summary>
    /// <returns>The document title.</returns>
    Task<string> TitleAsync();

    /// <summary>The page's touchscreen, for tapping at viewport coordinates.</summary>
    public ITouchscreen Touchscreen { get; }

    /// <summary>
    /// Finds the checkbox matching the CSS selector and unchecks it, like <see cref="ILocator.UncheckAsync"/>.
    /// It uses the first matching element, unless the Strict option or the context's StrictSelectors setting is on, in which case more than one match fails.
    /// </summary>
    /// <param name="selector">A CSS selector for the checkbox.</param>
    /// <param name="options">Optional settings for the action.</param>
    Task UncheckAsync(string selector, PageUncheckOptions options = default);

    /// <summary>Removes every route added with <c>IPage.RouteAsync</c>.</summary>
    /// <param name="options">Optional settings, such as whether to wait for handlers that are still running.</param>
    Task UnrouteAllAsync(PageUnrouteAllOptions options = default);

    /// <summary>Removes a route added with <c>IPage.RouteAsync</c> for the same URL pattern.</summary>
    /// <param name="url">The URL pattern the route was added with.</param>
    /// <param name="handler">The handler to remove. When it is null, every handler for <paramref name="url"/> is removed.</param>
    Task UnrouteAsync(string url, Action<IRoute> handler = default);

    /// <summary>Removes a route added with <c>IPage.RouteAsync</c> for the same URL pattern.</summary>
    /// <param name="url">The URL pattern the route was added with.</param>
    /// <param name="handler">The handler to remove. When it is null, every handler for <paramref name="url"/> is removed.</param>
    Task UnrouteAsync(Regex url, Action<IRoute> handler = default);

    /// <summary>Removes a route added with <c>IPage.RouteAsync</c> for the same URL pattern.</summary>
    /// <param name="url">The URL pattern the route was added with.</param>
    /// <param name="handler">The handler to remove. When it is null, every handler for <paramref name="url"/> is removed.</param>
    Task UnrouteAsync(Func<string, bool> url, Action<IRoute> handler = default);

    /// <summary>The current URL of the page's main frame.</summary>
    string Url { get; }

    /// <summary>The current size of the page's viewport in CSS pixels.</summary>
    PageViewportSizeResult ViewportSize { get; }

    /// <summary>Waits for the next console message from the page. Prefer <see cref="IPage.RunAndWaitForConsoleMessageAsync"/> when an action causes the message, so it cannot be missed.</summary>
    /// <param name="options">Optional settings, such as a predicate the message must meet and the timeout.</param>
    /// <returns>The console message.</returns>
    Task<IConsoleMessage> WaitForConsoleMessageAsync(PageWaitForConsoleMessageOptions options = default);

    /// <summary>Runs <paramref name="action"/> and waits for a console message from the page that appears while or after it runs.</summary>
    /// <param name="action">The test code that causes the message.</param>
    /// <param name="options">Optional settings, such as a predicate the message must meet and the timeout.</param>
    /// <returns>The console message.</returns>
    Task<IConsoleMessage> RunAndWaitForConsoleMessageAsync(Func<Task> action, PageRunAndWaitForConsoleMessageOptions options = default);

    /// <summary>Waits for the next download to start in the page. Prefer <see cref="IPage.RunAndWaitForDownloadAsync"/> when an action starts it.</summary>
    /// <param name="options">Optional settings, such as a predicate the download must meet and the timeout.</param>
    /// <returns>The download.</returns>
    Task<IDownload> WaitForDownloadAsync(PageWaitForDownloadOptions options = default);

    /// <summary>Runs <paramref name="action"/> and waits for a download it starts in the page.</summary>
    /// <param name="action">The test code that starts the download, for example a click on a link.</param>
    /// <param name="options">Optional settings, such as a predicate the download must meet and the timeout.</param>
    /// <returns>The download.</returns>
    Task<IDownload> RunAndWaitForDownloadAsync(Func<Task> action, PageRunAndWaitForDownloadOptions options = default);

    /// <summary>Waits for the page to request a file chooser. Prefer <see cref="IPage.RunAndWaitForFileChooserAsync"/> when an action opens it.</summary>
    /// <param name="options">Optional settings, such as a predicate the chooser must meet and the timeout.</param>
    /// <returns>The file chooser, through which the files are set.</returns>
    Task<IFileChooser> WaitForFileChooserAsync(PageWaitForFileChooserOptions options = default);

    /// <summary>Runs <paramref name="action"/> and waits for the file chooser it opens.</summary>
    /// <param name="action">The test code that opens the chooser, for example a click on a file input.</param>
    /// <param name="options">Optional settings, such as a predicate the chooser must meet and the timeout.</param>
    /// <returns>The file chooser, through which the files are set.</returns>
    Task<IFileChooser> RunAndWaitForFileChooserAsync(Func<Task> action, PageRunAndWaitForFileChooserOptions options = default);

    /// <summary>
    /// Waits until the page has reached the given load state. It returns at once when the state was already
    /// reached. Actions wait for their elements on their own, so this is seldom needed.
    /// </summary>
    /// <param name="state">The state to wait for; <see cref="LoadState.Load"/> when not given.</param>
    /// <param name="options">Optional settings, such as the timeout.</param>
    Task WaitForLoadStateAsync(LoadState? state = default, PageWaitForLoadStateOptions options = default);

    /// <summary>Waits for this page to open a popup. Prefer <see cref="IPage.RunAndWaitForPopupAsync"/> when an action opens it.</summary>
    /// <param name="options">Optional settings, such as a predicate the popup must meet and the timeout.</param>
    /// <returns>The new page.</returns>
    Task<IPage> WaitForPopupAsync(PageWaitForPopupOptions options = default);

    /// <summary>Runs <paramref name="action"/> and waits for the popup it opens from this page.</summary>
    /// <param name="action">The test code that opens the popup.</param>
    /// <param name="options">Optional settings, such as a predicate the popup must meet and the timeout.</param>
    /// <returns>The new page.</returns>
    Task<IPage> RunAndWaitForPopupAsync(Func<Task> action, PageRunAndWaitForPopupOptions options = default);

    /// <summary>Waits for the page to send a request that matches. Prefer <c>IPage.RunAndWaitForRequestAsync</c> when an action sends it.</summary>
    /// <param name="urlOrPredicate">The request to wait for: a glob pattern or regular expression for its URL, or a predicate on the request.</param>
    /// <param name="options">Optional settings, such as the timeout.</param>
    /// <returns>The matching request.</returns>
    Task<IRequest> WaitForRequestAsync(string urlOrPredicate, PageWaitForRequestOptions options = default);

    /// <summary>Waits for the page to send a request that matches. Prefer <c>IPage.RunAndWaitForRequestAsync</c> when an action sends it.</summary>
    /// <param name="urlOrPredicate">The request to wait for: a glob pattern or regular expression for its URL, or a predicate on the request.</param>
    /// <param name="options">Optional settings, such as the timeout.</param>
    /// <returns>The matching request.</returns>
    Task<IRequest> WaitForRequestAsync(Regex urlOrPredicate, PageWaitForRequestOptions options = default);

    /// <summary>Waits for the page to send a request that matches. Prefer <c>IPage.RunAndWaitForRequestAsync</c> when an action sends it.</summary>
    /// <param name="urlOrPredicate">The request to wait for: a glob pattern or regular expression for its URL, or a predicate on the request.</param>
    /// <param name="options">Optional settings, such as the timeout.</param>
    /// <returns>The matching request.</returns>
    Task<IRequest> WaitForRequestAsync(Func<IRequest, bool> urlOrPredicate, PageWaitForRequestOptions options = default);

    /// <summary>Runs <paramref name="action"/> and waits for a matching request the page sends while or after it runs.</summary>
    /// <param name="action">The test code that causes the request.</param>
    /// <param name="urlOrPredicate">The request to wait for: a glob pattern or regular expression for its URL, or a predicate on the request.</param>
    /// <param name="options">Optional settings, such as the timeout.</param>
    /// <returns>The matching request.</returns>
    Task<IRequest> RunAndWaitForRequestAsync(Func<Task> action, string urlOrPredicate, PageRunAndWaitForRequestOptions options = default);

    /// <summary>Runs <paramref name="action"/> and waits for a matching request the page sends while or after it runs.</summary>
    /// <param name="action">The test code that causes the request.</param>
    /// <param name="urlOrPredicate">The request to wait for: a glob pattern or regular expression for its URL, or a predicate on the request.</param>
    /// <param name="options">Optional settings, such as the timeout.</param>
    /// <returns>The matching request.</returns>
    Task<IRequest> RunAndWaitForRequestAsync(Func<Task> action, Regex urlOrPredicate, PageRunAndWaitForRequestOptions options = default);

    /// <summary>Runs <paramref name="action"/> and waits for a matching request the page sends while or after it runs.</summary>
    /// <param name="action">The test code that causes the request.</param>
    /// <param name="urlOrPredicate">The request to wait for: a glob pattern or regular expression for its URL, or a predicate on the request.</param>
    /// <param name="options">Optional settings, such as the timeout.</param>
    /// <returns>The matching request.</returns>
    Task<IRequest> RunAndWaitForRequestAsync(Func<Task> action, Func<IRequest, bool> urlOrPredicate, PageRunAndWaitForRequestOptions options = default);

    /// <summary>Waits for one of the page's requests to finish. Prefer <see cref="IPage.RunAndWaitForRequestFinishedAsync"/> when an action sends it.</summary>
    /// <param name="options">Optional settings, such as a predicate the request must meet and the timeout.</param>
    /// <returns>The finished request.</returns>
    Task<IRequest> WaitForRequestFinishedAsync(PageWaitForRequestFinishedOptions options = default);

    /// <summary>Runs <paramref name="action"/> and waits for one of the page's requests to finish while or after it runs.</summary>
    /// <param name="action">The test code that causes the request.</param>
    /// <param name="options">Optional settings, such as a predicate the request must meet and the timeout.</param>
    /// <returns>The finished request.</returns>
    Task<IRequest> RunAndWaitForRequestFinishedAsync(Func<Task> action, PageRunAndWaitForRequestFinishedOptions options = default);

    /// <summary>Waits for the page to receive a response that matches. Prefer <c>IPage.RunAndWaitForResponseAsync</c> when an action causes it.</summary>
    /// <param name="urlOrPredicate">The response to wait for: a glob pattern or regular expression for its URL, or a predicate on the response.</param>
    /// <param name="options">Optional settings, such as the timeout.</param>
    /// <returns>The matching response.</returns>
    Task<IResponse> WaitForResponseAsync(string urlOrPredicate, PageWaitForResponseOptions options = default);

    /// <summary>Waits for the page to receive a response that matches. Prefer <c>IPage.RunAndWaitForResponseAsync</c> when an action causes it.</summary>
    /// <param name="urlOrPredicate">The response to wait for: a glob pattern or regular expression for its URL, or a predicate on the response.</param>
    /// <param name="options">Optional settings, such as the timeout.</param>
    /// <returns>The matching response.</returns>
    Task<IResponse> WaitForResponseAsync(Regex urlOrPredicate, PageWaitForResponseOptions options = default);

    /// <summary>Waits for the page to receive a response that matches. Prefer <c>IPage.RunAndWaitForResponseAsync</c> when an action causes it.</summary>
    /// <param name="urlOrPredicate">The response to wait for: a glob pattern or regular expression for its URL, or a predicate on the response.</param>
    /// <param name="options">Optional settings, such as the timeout.</param>
    /// <returns>The matching response.</returns>
    Task<IResponse> WaitForResponseAsync(Func<IResponse, bool> urlOrPredicate, PageWaitForResponseOptions options = default);

    /// <summary>Runs <paramref name="action"/> and waits for a matching response the page receives while or after it runs.</summary>
    /// <param name="action">The test code that causes the request.</param>
    /// <param name="urlOrPredicate">The response to wait for: a glob pattern or regular expression for its URL, or a predicate on the response.</param>
    /// <param name="options">Optional settings, such as the timeout.</param>
    /// <returns>The matching response.</returns>
    Task<IResponse> RunAndWaitForResponseAsync(Func<Task> action, string urlOrPredicate, PageRunAndWaitForResponseOptions options = default);

    /// <summary>Runs <paramref name="action"/> and waits for a matching response the page receives while or after it runs.</summary>
    /// <param name="action">The test code that causes the request.</param>
    /// <param name="urlOrPredicate">The response to wait for: a glob pattern or regular expression for its URL, or a predicate on the response.</param>
    /// <param name="options">Optional settings, such as the timeout.</param>
    /// <returns>The matching response.</returns>
    Task<IResponse> RunAndWaitForResponseAsync(Func<Task> action, Regex urlOrPredicate, PageRunAndWaitForResponseOptions options = default);

    /// <summary>Runs <paramref name="action"/> and waits for a matching response the page receives while or after it runs.</summary>
    /// <param name="action">The test code that causes the request.</param>
    /// <param name="urlOrPredicate">The response to wait for: a glob pattern or regular expression for its URL, or a predicate on the response.</param>
    /// <param name="options">Optional settings, such as the timeout.</param>
    /// <returns>The matching response.</returns>
    Task<IResponse> RunAndWaitForResponseAsync(Func<Task> action, Func<IResponse, bool> urlOrPredicate, PageRunAndWaitForResponseOptions options = default);

    /// <summary>
    /// Waits for a fixed time. Tests should rarely need this, because actions and retrying assertions already
    /// wait for the page; a fixed wait makes a test slow and still unreliable.
    /// </summary>
    /// <param name="timeout">The time to wait, in milliseconds.</param>
    Task WaitForTimeoutAsync(float timeout);

    /// <summary>Waits until the page's main frame has navigated to a matching URL, then until the chosen load state is reached. It returns at once when the URL already matches.</summary>
    /// <param name="url">The URL to wait for: a glob pattern, a regular expression, or a predicate on the URL.</param>
    /// <param name="options">Optional settings, such as the timeout and the load state to wait for.</param>
    Task WaitForURLAsync(string url, PageWaitForURLOptions options = default);

    /// <summary>Waits until the page's main frame has navigated to a matching URL, then until the chosen load state is reached. It returns at once when the URL already matches.</summary>
    /// <param name="url">The URL to wait for: a glob pattern, a regular expression, or a predicate on the URL.</param>
    /// <param name="options">Optional settings, such as the timeout and the load state to wait for.</param>
    Task WaitForURLAsync(Regex url, PageWaitForURLOptions options = default);

    /// <summary>Waits until the page's main frame has navigated to a matching URL, then until the chosen load state is reached. It returns at once when the URL already matches.</summary>
    /// <param name="url">The URL to wait for: a glob pattern, a regular expression, or a predicate on the URL.</param>
    /// <param name="options">Optional settings, such as the timeout and the load state to wait for.</param>
    Task WaitForURLAsync(Func<string, bool> url, PageWaitForURLOptions options = default);

    /// <summary>Waits for the page to open a WebSocket. Prefer <see cref="IPage.RunAndWaitForWebSocketAsync"/> when an action opens it.</summary>
    /// <param name="options">Optional settings, such as a predicate the WebSocket must meet and the timeout.</param>
    /// <returns>The WebSocket.</returns>
    Task<IWebSocket> WaitForWebSocketAsync(PageWaitForWebSocketOptions options = default);

    /// <summary>Runs <paramref name="action"/> and waits for a WebSocket the page opens while or after it runs.</summary>
    /// <param name="action">The test code that opens the WebSocket.</param>
    /// <param name="options">Optional settings, such as a predicate the WebSocket must meet and the timeout.</param>
    /// <returns>The WebSocket.</returns>
    Task<IWebSocket> RunAndWaitForWebSocketAsync(Func<Task> action, PageRunAndWaitForWebSocketOptions options = default);
}
