using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Browsers;
using CodeBrix.WebPlatform.PlayTest.Emulation;

namespace CodeBrix.WebPlatform.PlayTest.Protocols;

/// <summary>
/// What the engine programs against: capability-level operations on one launched browser, with one
/// implementation per protocol (<c>ChromiumBackend</c> for Chrome and Edge, <c>BiDiBackend</c> for
/// Firefox). Only the members built so far are here; the full shape the later phases fill in is
/// written down in the phase 2 design record (an unbuilt member is absent, never a stub).
/// Every call fails with a <see cref="PlayTestException"/> (a <see cref="PlayTestNotSupportedException"/>
/// for a capability the browser lacks); when the browser dies, every pending and later call fails
/// at once with a message that says so.
/// </summary>
internal interface IBrowserBackend : IAsyncDisposable
{
    /// <summary>The browser.</summary>
    Browser Browser { get; }

    /// <summary>The installation that was launched.</summary>
    BrowserInstallation Installation { get; }

    /// <summary>The browser's version as its protocol reports it (for example "158.0.8127.88", "161.0").</summary>
    string ProductVersion { get; }

    /// <summary>The browser's user agent.</summary>
    string UserAgent { get; }

    /// <summary>The capability column for this browser.</summary>
    BrowserCapabilities Capabilities { get; }

    /// <summary>The launched process (folders, recorded processes, teardown report).</summary>
    BrowserProcess Process { get; }

    /// <summary>True while the protocol connection is open.</summary>
    bool IsConnected { get; }

    /// <summary>Completes, with the reason, when the protocol connection ends (closed, dropped or the browser died).</summary>
    Task<string> ConnectionClosed { get; }

    /// <summary>Completes when every event received so far has been handed to its handlers (so lifecycle state is current).</summary>
    /// <param name="cancellationToken">Cancels the wait.</param>
    /// <returns>The wait.</returns>
    Task FlushEventsAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Sets a context's emulated environment: applied to every page created in the context from now on,
    /// BEFORE the page runs (Chromium: during the paused set-up of each page; BiDi: per user context).
    /// Call it before the context's first page.
    /// </summary>
    /// <param name="context">The context.</param>
    /// <param name="settings">The settings.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The work.</returns>
    Task ApplyContextEmulationAsync(BackendContext context, EmulationSettings settings, CancellationToken cancellationToken);

    /// <summary>Changes one page's emulated environment (viewport, orientation, colour scheme) at once.</summary>
    /// <param name="page">The page.</param>
    /// <param name="settings">The page's full effective settings.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The work.</returns>
    Task ApplyPageEmulationAsync(BackendPage page, EmulationSettings settings, CancellationToken cancellationToken);

    /// <summary>Creates an isolated context (own cookies and storage).</summary>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The context.</returns>
    Task<BackendContext> CreateContextAsync(CancellationToken cancellationToken);

    /// <summary>Closes a context and every page in it.</summary>
    /// <param name="context">The context.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The work.</returns>
    Task CloseContextAsync(BackendContext context, CancellationToken cancellationToken);

    /// <summary>Opens a page (about:blank) in a context, ready for events.</summary>
    /// <param name="context">The context.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The page.</returns>
    Task<BackendPage> CreatePageAsync(BackendContext context, CancellationToken cancellationToken);

    /// <summary>Closes a page.</summary>
    /// <param name="page">The page.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The work.</returns>
    Task ClosePageAsync(BackendPage page, CancellationToken cancellationToken);

    /// <summary>Navigates the page's main frame and waits for the load event.</summary>
    /// <param name="page">The page.</param>
    /// <param name="url">The address.</param>
    /// <param name="timeout">The limit for the whole navigation.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The navigation.</returns>
    Task<BackendNavigation> NavigateAsync(BackendPage page, string url, TimeSpan timeout, CancellationToken cancellationToken);

    /// <summary>
    /// Starts a navigation of the page's main frame and returns at once with what it started; the engine
    /// waits for the stage it needs through <see cref="BackendPage.Lifecycle"/>. An HTTP error status is a
    /// completed navigation, never a failure (the status is read from the network events).
    /// </summary>
    /// <param name="page">The page.</param>
    /// <param name="url">The absolute address.</param>
    /// <param name="referer">The Referer header to send with the navigation request, or null.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The start record.</returns>
    /// <exception cref="PlayTestException">The browser refused the navigation (for example a refused connection).</exception>
    Task<BackendNavigationStart> StartNavigationAsync(BackendPage page, string url, string referer, CancellationToken cancellationToken);

    /// <summary>Starts reloading the page.</summary>
    /// <param name="page">The page.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The start record.</returns>
    Task<BackendNavigationStart> StartReloadAsync(BackendPage page, CancellationToken cancellationToken);

    /// <summary>Starts a move through the page's session history.</summary>
    /// <param name="page">The page.</param>
    /// <param name="delta">-1 back, +1 forward.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The start record, or null when there is no such history entry.</returns>
    Task<BackendNavigationStart> StartHistoryNavigationAsync(BackendPage page, int delta, CancellationToken cancellationToken);

    /// <summary>Makes the page the active tab.</summary>
    /// <param name="page">The page.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The work.</returns>
    Task BringToFrontAsync(BackendPage page, CancellationToken cancellationToken);

    /// <summary>
    /// Runs the DEVELOPER's own script in the page's main frame, passed through unchanged (plan 5.4: never
    /// library script). Following the familiar rule, the expression is evaluated, and when its value is a
    /// function, that function is called with <paramref name="argument"/>; a promise is awaited either way.
    /// </summary>
    /// <param name="page">The page.</param>
    /// <param name="expression">The developer's expression or function text.</param>
    /// <param name="argument">The argument as JSON, or null to call the function with no argument.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The value, or the page's error text.</returns>
    Task<BackendEvaluation> EvaluateAsync(BackendPage page, string expression, JsonElement? argument, CancellationToken cancellationToken);

    /// <summary>The document title, with <c>document.title</c>'s whitespace rules, read through the protocol (no script).</summary>
    /// <param name="page">The page.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The title; empty when the document has none.</returns>
    Task<string> GetTitleAsync(BackendPage page, CancellationToken cancellationToken);

    /// <summary>Closes the browser (gracefully, then by force) and removes everything of the launch.</summary>
    /// <returns>The teardown report.</returns>
    Task<BrowserTeardownReport> CloseAsync();

    // ------------------------------------------------------------------ elements (phase 4)

    /// <summary>The page's DOM now, with open shadow roots (one protocol request; no script).</summary>
    /// <param name="page">The page.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The snapshot.</returns>
    Task<DomSnapshot> GetDomSnapshotAsync(BackendPage page, CancellationToken cancellationToken);

    /// <summary>
    /// Every element matching a CSS selector, in the document and in each open shadow root of the snapshot, as
    /// nodes of that snapshot (the browser's own selector engine; a selector's parts must lie in one tree).
    /// </summary>
    /// <param name="page">The page.</param>
    /// <param name="snapshot">The snapshot the nodes are taken from.</param>
    /// <param name="selector">The CSS selector.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The matches (each tree in tree order, trees in snapshot order).</returns>
    /// <exception cref="PlayTestException">The selector is not valid CSS.</exception>
    Task<IReadOnlyList<DomNode>> QuerySelectorAllAsync(BackendPage page, DomSnapshot snapshot, string selector, CancellationToken cancellationToken);

    /// <summary>
    /// The elements the browser's accessibility support gives a role, excluding hidden ones. Chromium answers from
    /// the accessibility tree with names, descriptions and states; BiDi answers from its accessibility locator with
    /// the role only (names, descriptions and properties null).
    /// </summary>
    /// <param name="page">The page.</param>
    /// <param name="snapshot">The snapshot the keys refer to.</param>
    /// <param name="role">The ARIA role name, such as "button".</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The candidates.</returns>
    Task<IReadOnlyList<AccessibleNode>> FindByRoleAsync(BackendPage page, DomSnapshot snapshot, string role, CancellationToken cancellationToken);

    /// <summary>The keys of the elements the browser itself matches by an EXACT accessible name (and role, when given).</summary>
    /// <param name="page">The page.</param>
    /// <param name="snapshot">The snapshot.</param>
    /// <param name="role">The role, or null for any.</param>
    /// <param name="name">The exact name.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The keys.</returns>
    Task<IReadOnlyCollection<string>> ConfirmAccessibleNameAsync(BackendPage page, DomSnapshot snapshot, string role, string name, CancellationToken cancellationToken);

    /// <summary>The element's accessible role, name and description as the browser computes them.</summary>
    /// <param name="element">The element.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The node (Role/Name/Description null when hidden from the accessibility tree).</returns>
    /// <exception cref="PlayTestNotSupportedException">The browser cannot report it (Firefox).</exception>
    Task<AccessibleNode> GetAccessibleNodeAsync(BackendElement element, CancellationToken cancellationToken);

    /// <summary>The element's box in viewport CSS pixels, or null when it is not rendered.</summary>
    /// <param name="element">The element.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The box, or null.</returns>
    Task<ElementBox> GetBoxAsync(BackendElement element, CancellationToken cancellationToken);

    /// <summary>The element's left and top border widths in CSS pixels (positions are relative to the padding box).</summary>
    /// <param name="element">The element.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The left and top border widths.</returns>
    Task<(double Left, double Top)> GetBorderAsync(BackendElement element, CancellationToken cancellationToken);

    /// <summary>The computed values of CSS properties.</summary>
    /// <param name="element">The element.</param>
    /// <param name="names">The property names.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <param name="pseudo">A pseudo-element ("::before", "::after"), or null for the element itself.</param>
    /// <returns>The values, in order ("" for an unknown property).</returns>
    Task<IReadOnlyList<string>> GetComputedStyleAsync(BackendElement element, IReadOnlyList<string> names, CancellationToken cancellationToken, string pseudo = null);

    /// <summary>The element's live form state (value, checked, indeterminate, chosen options).</summary>
    /// <param name="element">The element.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The state.</returns>
    Task<ElementLiveState> GetLiveStateAsync(BackendElement element, CancellationToken cancellationToken);

    /// <summary>True when the element has the focus.</summary>
    /// <param name="element">The element.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>True when focused.</returns>
    Task<bool> IsFocusedAsync(BackendElement element, CancellationToken cancellationToken);

    /// <summary>A JavaScript property of the element, as plain JSON; null when absent.</summary>
    /// <param name="element">The element.</param>
    /// <param name="name">The property name.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The value.</returns>
    /// <exception cref="PlayTestNotSupportedException">The browser cannot read that property.</exception>
    Task<JsonElement?> GetPropertyAsync(BackendElement element, string name, CancellationToken cancellationToken);

    /// <summary>
    /// Which node receives the pointer at a viewport point: null when it is the element or inside it, otherwise a
    /// description of the node that does.
    /// </summary>
    /// <param name="element">The element.</param>
    /// <param name="snapshot">A snapshot to decide containment with (the back end may take a fresher one).</param>
    /// <param name="x">The x coordinate.</param>
    /// <param name="y">The y coordinate.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>Null when the element receives the point, else the receiving node's description.</returns>
    Task<string> HitTestAsync(BackendElement element, DomSnapshot snapshot, double x, double y, CancellationToken cancellationToken);

    /// <summary>Scrolls the element into view (its scrolling ancestors and the page).</summary>
    /// <param name="element">The element.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The work.</returns>
    Task ScrollIntoViewAsync(BackendElement element, CancellationToken cancellationToken);

    /// <summary>Moves the focus to the element.</summary>
    /// <param name="element">The element.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The work.</returns>
    Task FocusAsync(BackendElement element, CancellationToken cancellationToken);

    /// <summary>The element's rendered text (innerText).</summary>
    /// <param name="element">The element.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The text.</returns>
    Task<string> GetInnerTextAsync(BackendElement element, CancellationToken cancellationToken);

    /// <summary>The element's markup (innerHTML) as the browser serialises it.</summary>
    /// <param name="element">The element.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The markup.</returns>
    Task<string> GetInnerHtmlAsync(BackendElement element, CancellationToken cancellationToken);

    /// <summary>The whole document's markup with its doctype (the live DOM).</summary>
    /// <param name="page">The page.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The markup.</returns>
    Task<string> GetContentAsync(BackendPage page, CancellationToken cancellationToken);

    /// <summary>Chooses the options of a select whose values are given (all others unchosen), firing input and change.</summary>
    /// <param name="element">The select.</param>
    /// <param name="values">The values.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The values chosen afterwards.</returns>
    Task<IReadOnlyList<string>> SelectOptionsAsync(BackendElement element, IReadOnlyList<string> values, CancellationToken cancellationToken);

    /// <summary>Sets the value of a date, time, colour or range input, firing input and change.</summary>
    /// <param name="element">The input.</param>
    /// <param name="value">The value.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The value the input holds afterwards.</returns>
    Task<string> SetInputValueAsync(BackendElement element, string value, CancellationToken cancellationToken);

    /// <summary>
    /// Runs the DEVELOPER's own script with the elements: when the expression is a function it is called with the
    /// element (or, with <paramref name="asArray"/>, one array of the elements) and the argument (plan 5.4: never
    /// library script).
    /// </summary>
    /// <param name="page">The page.</param>
    /// <param name="elements">The elements.</param>
    /// <param name="asArray">True to pass one array of all the elements; false to pass the first element.</param>
    /// <param name="expression">The developer's expression or function text.</param>
    /// <param name="argument">The argument as JSON, or null.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The value, or the page's error text.</returns>
    Task<BackendEvaluation> EvaluateOnElementsAsync(BackendPage page, IReadOnlyList<BackendElement> elements, bool asArray, string expression, JsonElement? argument, CancellationToken cancellationToken);

    // ------------------------------------------------------------------ input (phase 4)

    /// <summary>Dispatches a mouse event through the browser's input pipeline (Chromium also runs HTML5 drags here).</summary>
    /// <param name="page">The page.</param>
    /// <param name="input">The event.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The work.</returns>
    Task DispatchMouseAsync(BackendPage page, MouseInput input, CancellationToken cancellationToken);

    /// <summary>
    /// Clicks at the current pointer position <paramref name="clickCount"/> times in quick succession (counts 1, 2,
    /// ...), as one sequence so the browser counts the clicks (BiDi counts them only within one action sequence).
    /// </summary>
    /// <param name="page">The page.</param>
    /// <param name="down">The press of the first click (its position, button, buttons and modifiers); later clicks follow it.</param>
    /// <param name="clickCount">How many clicks.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The work.</returns>
    Task DispatchClicksAsync(BackendPage page, MouseInput down, int clickCount, CancellationToken cancellationToken);

    /// <summary>Dispatches a wheel event at a viewport point.</summary>
    /// <param name="page">The page.</param>
    /// <param name="x">The x coordinate.</param>
    /// <param name="y">The y coordinate.</param>
    /// <param name="deltaX">The horizontal delta.</param>
    /// <param name="deltaY">The vertical delta.</param>
    /// <param name="modifiers">The modifiers held (Chromium bit mask).</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The work.</returns>
    Task DispatchWheelAsync(BackendPage page, double x, double y, double deltaX, double deltaY, int modifiers, CancellationToken cancellationToken);

    /// <summary>Dispatches a key event.</summary>
    /// <param name="page">The page.</param>
    /// <param name="input">The event.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The work.</returns>
    Task DispatchKeyAsync(BackendPage page, KeyInput input, CancellationToken cancellationToken);

    /// <summary>Inserts text into the focused field as an input method would: input events, no key events.</summary>
    /// <param name="page">The page.</param>
    /// <param name="text">The text.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The work.</returns>
    Task InsertTextAsync(BackendPage page, string text, CancellationToken cancellationToken);

    /// <summary>Taps a viewport point with one finger (touch start and end).</summary>
    /// <param name="page">The page.</param>
    /// <param name="x">The x coordinate.</param>
    /// <param name="y">The y coordinate.</param>
    /// <param name="modifiers">The modifiers held (Chromium bit mask).</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The work.</returns>
    Task TapAsync(BackendPage page, double x, double y, int modifiers, CancellationToken cancellationToken);

    /// <summary>Releases every key and button the page's input still holds (at context disposal).</summary>
    /// <param name="page">The page.</param>
    /// <param name="heldKeys">The keys PlayTest holds down.</param>
    /// <param name="heldButtons">The buttons PlayTest holds down, with the pointer position.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The work.</returns>
    Task ReleaseInputAsync(BackendPage page, IReadOnlyList<KeyInput> heldKeys, IReadOnlyList<MouseInput> heldButtons, CancellationToken cancellationToken);

    // ------------------------------------------------------------------ the page's surroundings (phase 5)

    /// <summary>
    /// Where the back end reports popups, dialogs, file choosers and downloads. Set once by the engine, right after
    /// the launch and before the first context; null means nobody listens (dialogs then stay open).
    /// </summary>
    IBackendEventSink EventSink { get; set; }

    /// <summary>
    /// Starts closing a page the way a user closes a tab: the page's beforeunload handler runs, and it may raise the
    /// beforeunload dialog, which decides whether the page closes. Returns without waiting for the page to go.
    /// </summary>
    /// <param name="page">The page.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The work of sending the request.</returns>
    Task StartClosingWithBeforeUnloadAsync(BackendPage page, CancellationToken cancellationToken);

    /// <summary>Answers an open dialog.</summary>
    /// <param name="dialog">The dialog.</param>
    /// <param name="accept">True to accept (OK), false to dismiss (Cancel).</param>
    /// <param name="promptText">The text a prompt returns when accepted, or null.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The work.</returns>
    Task HandleDialogAsync(BackendDialog dialog, bool accept, string promptText, CancellationToken cancellationToken);

    /// <summary>
    /// Takes over (or gives back) the page's file choosers: while intercepted, a file input that would open the
    /// browser's file chooser reports it to <see cref="IBackendEventSink.OnFileChooserOpened"/> instead.
    /// </summary>
    /// <param name="page">The page.</param>
    /// <param name="intercepted">True to intercept.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The work.</returns>
    Task SetFileChooserInterceptedAsync(BackendPage page, bool intercepted, CancellationToken cancellationToken);

    /// <summary>Sets the files of a file input (an empty list clears it); the browser fires input and change.</summary>
    /// <param name="element">The input element.</param>
    /// <param name="paths">The files' full paths.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The work.</returns>
    Task SetInputFilesAsync(BackendElement element, IReadOnlyList<string> paths, CancellationToken cancellationToken);

    /// <summary>Accepts the context's downloads into a folder (or refuses them when <paramref name="folder"/> is null).</summary>
    /// <param name="context">The context.</param>
    /// <param name="folder">The folder downloads are written to, or null to refuse every download.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The work.</returns>
    Task SetDownloadBehaviorAsync(BackendContext context, string folder, CancellationToken cancellationToken);

    /// <summary>Cancels a download in progress.</summary>
    /// <param name="context">The context.</param>
    /// <param name="downloadId">The download's protocol id.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The work.</returns>
    /// <exception cref="PlayTestNotSupportedException">The browser cannot cancel a download (Firefox).</exception>
    Task CancelDownloadAsync(BackendContext context, string downloadId, CancellationToken cancellationToken);

    /// <summary>Every cookie of the context.</summary>
    /// <param name="context">The context.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The cookies.</returns>
    Task<IReadOnlyList<BackendCookie>> GetCookiesAsync(BackendContext context, CancellationToken cancellationToken);

    /// <summary>Sets cookies in the context (each with its domain and path; an expiry in the past removes the cookie).</summary>
    /// <param name="context">The context.</param>
    /// <param name="cookies">The cookies.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The work.</returns>
    Task AddCookiesAsync(BackendContext context, IReadOnlyList<BackendCookie> cookies, CancellationToken cancellationToken);

    /// <summary>Removes every cookie of the context.</summary>
    /// <param name="context">The context.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The work.</returns>
    Task ClearCookiesAsync(BackendContext context, CancellationToken cancellationToken);

    /// <summary>The localStorage items of the origin of the page's current document.</summary>
    /// <param name="page">The page.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The items, in the browser's order.</returns>
    Task<IReadOnlyList<KeyValuePair<string, string>>> GetLocalStorageAsync(BackendPage page, CancellationToken cancellationToken);

    /// <summary>Replaces the localStorage of the origin of the page's current document with the items (none: it is cleared).</summary>
    /// <param name="page">The page.</param>
    /// <param name="items">The items.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The work.</returns>
    Task SetLocalStorageAsync(BackendPage page, IReadOnlyList<KeyValuePair<string, string>> items, CancellationToken cancellationToken);

    /// <summary>
    /// Shows an EMPTY document of an origin in a page, without asking the site (its request is answered by PlayTest
    /// through the protocol with an empty HTML document, so none of the site's code runs): the way to read or write
    /// an origin's storage that no page shows. For PlayTest's own short-lived storage pages only.
    /// </summary>
    /// <param name="page">The page (one of PlayTest's storage pages).</param>
    /// <param name="origin">The origin, such as "http://127.0.0.1:41235".</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The work.</returns>
    Task ShowBlankDocumentOfOriginAsync(BackendPage page, string origin, CancellationToken cancellationToken);

    /// <summary>Grants permissions to the context, for one origin or (null) for every origin.</summary>
    /// <param name="context">The context.</param>
    /// <param name="names">The web permission names ("geolocation", "clipboard-read", ...).</param>
    /// <param name="origin">The origin, or null for every origin.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The work.</returns>
    Task GrantPermissionsAsync(BackendContext context, IReadOnlyList<string> names, string origin, CancellationToken cancellationToken);

    /// <summary>Takes back every permission granted to the context.</summary>
    /// <param name="context">The context.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The work.</returns>
    Task ClearPermissionsAsync(BackendContext context, CancellationToken cancellationToken);

    /// <summary>
    /// Called by the engine just before it starts a navigation of the page, for what must be in place for the new
    /// document's origin before it runs (BiDi: permissions granted for every origin are granted per origin).
    /// </summary>
    /// <param name="page">The page.</param>
    /// <param name="url">The absolute address.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The work.</returns>
    Task PrepareNavigationAsync(BackendPage page, string url, CancellationToken cancellationToken);

    // ------------------------------------------------------------------ network, console and errors (phase 6)

    /// <summary>
    /// Sets a context's network settings: its extra headers and offline state at once for every page of the context,
    /// and for pages the browser opens later (popups), also whether they are intercepted from their start.
    /// </summary>
    /// <param name="context">The context.</param>
    /// <param name="settings">The settings.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The work.</returns>
    Task ApplyContextNetworkAsync(BackendContext context, BackendNetworkSettings settings, CancellationToken cancellationToken);

    /// <summary>Sets a page's own extra headers (added to the context's; a page header wins over a context header of the same name).</summary>
    /// <param name="page">The page.</param>
    /// <param name="headers">The page's headers (none: empty).</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The work.</returns>
    Task SetPageExtraHeadersAsync(BackendPage page, IReadOnlyList<KeyValuePair<string, string>> headers, CancellationToken cancellationToken);

    /// <summary>
    /// Pauses (or stops pausing) every request of the page for the engine's routes: a paused request is reported with
    /// <see cref="BackendRequest.Interception"/> and waits until it is continued, fulfilled or aborted. The browser's
    /// cache is bypassed while requests are paused, so every request reaches the routes.
    /// </summary>
    /// <param name="page">The page.</param>
    /// <param name="enabled">True to pause requests.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The work.</returns>
    Task SetRequestInterceptionAsync(BackendPage page, bool enabled, CancellationToken cancellationToken);

    /// <summary>Lets a paused request go on to the network, with the changes given.</summary>
    /// <param name="interception">The paused request.</param>
    /// <param name="overrides">The changes, or null.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The work.</returns>
    Task ContinueInterceptedAsync(BackendInterception interception, BackendRequestOverrides overrides, CancellationToken cancellationToken);

    /// <summary>Answers a paused request with a response made by the test; it never reaches the network.</summary>
    /// <param name="interception">The paused request.</param>
    /// <param name="status">The HTTP status.</param>
    /// <param name="headers">The response headers.</param>
    /// <param name="body">The body.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The work.</returns>
    Task FulfillInterceptedAsync(BackendInterception interception, int status, IReadOnlyList<KeyValuePair<string, string>> headers, byte[] body, CancellationToken cancellationToken);

    /// <summary>Fails a paused request as if the network had failed.</summary>
    /// <param name="interception">The paused request.</param>
    /// <param name="errorCode">The familiar error code ("failed", "aborted", "connectionrefused", ...).</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The work.</returns>
    Task AbortInterceptedAsync(BackendInterception interception, string errorCode, CancellationToken cancellationToken);

    /// <summary>The body of a request's response, once the request has finished.</summary>
    /// <param name="page">The page.</param>
    /// <param name="requestId">The request id.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The body.</returns>
    /// <exception cref="PlayTestException">The browser no longer has the body.</exception>
    Task<byte[]> GetResponseBodyAsync(BackendPage page, string requestId, CancellationToken cancellationToken);

    // ------------------------------------------------------------------ evidence and add-ons (phase 7)

    /// <summary>
    /// Captures the page (or an area or element of it) as an image. The engine has validated the request and checked
    /// the capabilities it needs (<see cref="Capability.ScreenshotWithoutBackground"/>,
    /// <see cref="Capability.ScreenshotAnimationsStopped"/>); anything the capture changed on the page is put back.
    /// </summary>
    /// <param name="page">The page.</param>
    /// <param name="request">What to capture and how.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The image bytes.</returns>
    Task<byte[]> CaptureScreenshotAsync(BackendPage page, ScreenshotRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// The Web Audio contexts of the page's current document, each with its clock read now (realtime contexts).
    /// </summary>
    /// <param name="page">The page.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The contexts, in the order the page created them.</returns>
    /// <exception cref="PlayTestNotSupportedException">The browser cannot observe audio (<see cref="Capability.AudioObservation"/>).</exception>
    Task<IReadOnlyList<BackendAudioContext>> GetAudioContextsAsync(BackendPage page, CancellationToken cancellationToken);

    /// <summary>
    /// Finds out what this browser offers of WebGPU: the browser's own status where its protocol has one, and whether a
    /// page of <paramref name="origin"/> is given an adapter (asked in a context of its own that shows an empty document
    /// of that origin, served by PlayTest, so none of the site's code runs).
    /// </summary>
    /// <param name="origin">The application's origin, such as <c>http://127.0.0.1:41235</c>.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>What was found.</returns>
    Task<BackendWebGpuStatus> ProbeWebGpuAsync(string origin, CancellationToken cancellationToken);
}
