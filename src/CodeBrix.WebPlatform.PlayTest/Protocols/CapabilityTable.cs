using System;
using System.Collections.Generic;
using System.Linq;

namespace CodeBrix.WebPlatform.PlayTest.Protocols;

/// <summary>One cell of the capability table.</summary>
internal sealed class CapabilitySupport
{
    private CapabilitySupport(bool supported, bool verified, string route, string reason)
    {
        IsSupported = supported;
        IsVerified = verified;
        Route = route;
        Reason = reason;
    }

    /// <summary>True when the browser can do it.</summary>
    public bool IsSupported { get; }

    /// <summary>True when a phase 1 probe or a gate test proved the verdict; false when it still waits for its phase's proof.</summary>
    public bool IsVerified { get; }

    /// <summary>How the back end answers (protocol commands, or "catalogue function NAME").</summary>
    public string Route { get; }

    /// <summary>Why it is unsupported (null when supported).</summary>
    public string Reason { get; }

    /// <summary>A proved route.</summary>
    public static CapabilitySupport Proved(string route) => new CapabilitySupport(true, true, route, null);

    /// <summary>A route believed to work but not yet probed; its phase must prove it.</summary>
    public static CapabilitySupport NotYetProved(string route) => new CapabilitySupport(true, false, route, null);

    /// <summary>Proved impossible on this browser.</summary>
    public static CapabilitySupport Unsupported(string reason) => new CapabilitySupport(false, true, null, reason);
}

/// <summary>
/// THE capability table: capability x browser -> supported, or unsupported with the reason. Filled
/// from the phase 1 proof records only (Chrome 158, Edge 158, Firefox 161 on Linux); nothing is
/// declared unsupported from memory, and a route nobody has probed yet is marked "not yet proved".
/// Chrome and Edge share one column: phase 1 found no behavioural difference in 200+ checks.
/// A call that needs an unsupported capability goes through <see cref="Require"/>, the single place
/// that builds the failure.
/// </summary>
internal static class CapabilityTable
{
    private static readonly Dictionary<Capability, Row> Rows = Build();

    /// <summary>Every capability, in declaration order.</summary>
    public static IReadOnlyList<Capability> All { get; } = Enum.GetValues<Capability>();

    /// <summary>The phrase used in messages, such as "Reading WebSocket frames".</summary>
    /// <param name="capability">The capability.</param>
    /// <returns>The phrase.</returns>
    public static string Describe(Capability capability) => Rows[capability].Phrase;

    /// <summary>The table cell.</summary>
    /// <param name="capability">The capability.</param>
    /// <param name="browser">The browser.</param>
    /// <returns>The cell.</returns>
    public static CapabilitySupport Get(Capability capability, Browser browser)
        => browser == Browser.Firefox ? Rows[capability].Firefox : Rows[capability].Chromium;

    /// <summary>True when the browser supports the capability.</summary>
    /// <param name="capability">The capability.</param>
    /// <param name="browser">The browser.</param>
    /// <returns>True when supported.</returns>
    public static bool IsSupported(Capability capability, Browser browser) => Get(capability, browser).IsSupported;

    /// <summary>The failure message, exactly: "Reading WebSocket frames is not supported on Firefox; this test cannot pass on Firefox."</summary>
    /// <param name="capability">The capability.</param>
    /// <param name="browser">The browser.</param>
    /// <returns>The message.</returns>
    public static string NotSupportedMessage(Capability capability, Browser browser)
        => Describe(capability) + " is not supported on " + browser + "; this test cannot pass on " + browser + ".";

    /// <summary>Throws <see cref="PlayTestNotSupportedException"/> when the browser lacks the capability.</summary>
    /// <param name="capability">The capability.</param>
    /// <param name="browser">The browser.</param>
    /// <exception cref="PlayTestNotSupportedException">The browser cannot do it.</exception>
    public static void Require(Capability capability, Browser browser)
    {
        if (!IsSupported(capability, browser))
        {
            throw new PlayTestNotSupportedException(NotSupportedMessage(capability, browser));
        }
    }

    /// <summary>The capabilities a browser lacks.</summary>
    /// <param name="browser">The browser.</param>
    /// <returns>The unsupported capabilities.</returns>
    public static IReadOnlyList<Capability> Unsupported(Browser browser) => All.Where(c => !IsSupported(c, browser)).ToArray();

    private sealed class Row
    {
        public Row(string phrase, CapabilitySupport chromium, CapabilitySupport firefox)
        {
            Phrase = phrase;
            Chromium = chromium;
            Firefox = firefox;
        }

        public string Phrase { get; }

        public CapabilitySupport Chromium { get; }

        public CapabilitySupport Firefox { get; }
    }

    private static Dictionary<Capability, Row> Build()
    {
        CapabilitySupport P(string route) => CapabilitySupport.Proved(route);
        CapabilitySupport N(string route) => CapabilitySupport.NotYetProved(route);
        CapabilitySupport U(string reason) => CapabilitySupport.Unsupported(reason);
        const string Catalogue = " (injected catalogue function)";

        var rows = new Dictionary<Capability, Row>
        {
            [Capability.LaunchAndClose] = new Row("Launching and closing the browser",
                P("--remote-debugging-port=0 + DevToolsActivePort; Browser.close; recorded-tree kill"),
                P("--remote-debugging-port=0 + WebDriverBiDiServer.json; browser.close; recorded-tree kill")),
            [Capability.IsolatedContexts] = new Row("Isolated browser contexts",
                P("Target.createBrowserContext / disposeBrowserContext"),
                P("browser.createUserContext / removeUserContext")),
            [Capability.Pages] = new Row("Opening and closing pages",
                P("Target.createTarget / closeTarget, flat sessions"),
                P("browsingContext.create / close")),
            [Capability.Navigation] = new Row("Navigation",
                P("Page.navigate + Page.lifecycleEvent; status from Network.responseReceived"),
                P("browsingContext.navigate wait none/interactive/complete; reload without ignoreCache (network.setCacheBehavior instead); traverseHistory")),
            [Capability.PageTitle] = new Row("Reading the page title",
                P("DOM.getDocument + DOM.querySelectorAll('title') + DOM.describeNode (protocol only)"),
                P("browsingContext.locateNodes css 'title', node serialisation text (protocol only)")),
            [Capability.Popups] = new Row("Following popups and new pages",
                P("Target.setAutoAttach (browser level, paused at start) + Target.attachedToTarget with openerId; set up before it runs (phase 5)"),
                P("browsingContext.contextCreated with originalOpener; user-context emulation reaches the new tab (phase 5)")),
            [Capability.LocateByCss] = new Row("Finding elements by CSS selector",
                P("DOM.querySelectorAll on the document and on each open shadow root"),
                P("browsingContext.locateNodes css (+ startNodes per open shadow root)")),
            [Capability.LocateByText] = new Row("Finding elements by text",
                P("Accessibility StaticText names / DOM.performSearch / DOMSnapshot layout text"),
                P("browsingContext.locateNodes xpath text match, then the visibility check (the innerText locator is unsupported in Firefox 161)")),
            [Capability.LocateByRole] = new Row("Finding elements by role and name",
                P("Accessibility.getFullAXTree matched in C#"),
                P("locateNodes accessibility (exact, case-sensitive); other name rules: candidates by role, names built in C#, confirmed by an exact query")),
            [Capability.LocateByRoleIncludingHidden] = new Row("Finding elements by role including hidden ones",
                P("hidden elements are left out of the accessibility tree; their role, name and states come from the DOM snapshot by the ARIA rules (phase 4)"),
                U("the accessibility locator always excludes hidden elements and has no option to include them")),
            [Capability.LocatePasswordInputByRole] = new Row("Finding a password input by the textbox role",
                P("the accessibility tree reports a password input as textbox (phase 4)"),
                P("password inputs taken from the DOM and confirmed by the accessibility locator by name alone (phase 4); an unnamed password input is not found by role")),
            [Capability.LocateByAttributes] = new Row("Finding elements by label, placeholder, alt text, title or test id",
                P("accessibility names (label) and DOM attribute queries"),
                P("accessibility locator (label) and css / xpath attribute queries")),
            [Capability.OpenShadowRoots] = new Row("Finding elements inside open shadow roots",
                P("the accessibility tree crosses open shadow roots; DOM.querySelectorAll per shadow root"),
                P("locateNodes with startNodes = each open shadow root (found by serialisation)")),
            [Capability.Frames] = new Row("Working inside frames",
                P("Accessibility.getFullAXTree {frameId} per frame; out-of-process frames need session auto-attach (not yet probed)"),
                P("each frame is its own browsing context")),
            [Capability.ElementGeometry] = new Row("Reading element boxes, visibility and hit tests",
                P("DOM.getContentQuads / getBoxModel, CSS.getComputedStyleForNode, DOM.getNodeForLocation"),
                P("elementBox, computedStyle, hitTest" + Catalogue)),
            [Capability.ElementState] = new Row("Reading element state",
                P("accessibility properties, Runtime.getProperties, DOMSnapshot, DOM.describeNode"),
                P("elementState, elementText" + Catalogue + "; attributes from node serialisation")),
            [Capability.ScrollAndFocus] = new Row("Scrolling elements into view and focusing them",
                P("DOM.scrollIntoViewIfNeeded, DOM.focus"),
                P("scrollIntoView, focusElement" + Catalogue)),
            [Capability.AccessibleNameAndRole] = new Row("Reading an element's accessible name, description or role",
                P("Accessibility.getPartialAXTree / getFullAXTree"),
                U("the accessibility locator only matches; no command returns an element's role or name")),
            [Capability.FullAccessibilityTree] = new Row("Reading the full accessibility tree",
                P("Accessibility.getFullAXTree"),
                U("WebDriver BiDi has no command for it")),
            [Capability.ElementProperties] = new Row("Reading an element's JavaScript properties other than value, checked and indeterminate",
                P("Runtime.getProperties on the element (native accessors are read without calling a function)"),
                U("WebDriver BiDi serialises attributes, not properties; the catalogue's elementState reads value, checked and indeterminate only, and no general property reader is proposed")),
            [Capability.MouseInput] = new Row("Mouse input",
                P("Input.dispatchMouseEvent"),
                P("input.performActions pointer source + our own hit test")),
            [Capability.KeyboardInput] = new Row("Keyboard input",
                P("Input.dispatchKeyEvent, commands for portable shortcuts"),
                P("input.performActions key source; releaseActions")),
            [Capability.KeyAutoRepeat] = new Row("Repeating a held key automatically",
                P("Input.dispatchKeyEvent autoRepeat on a second key down of a held key (no browser repeats a held key over time by itself)"),
                P("a second keyDown of a held key is reported with repeat = true (phase 4 probe); a held key is not repeated over time")),
            [Capability.TouchInput] = new Row("Touch input",
                P("Input.dispatchTouchEvent + Emulation.setTouchEmulationEnabled"),
                U("taps need a touch-enabled context (HasTouch), which needs touch-screen emulation; Firefox's touch pointer actions reach the page as pointer events and a click, but its touch events stay off (phase 4)")),
            [Capability.PenInput] = new Row("Pen input",
                N("Input.dispatchMouseEvent pointerType 'pen' (not probed in phase 1)"),
                U("'Unimplemented pointerMove for pointerType pen'")),
            [Capability.WheelInput] = new Row("Mouse wheel scrolling",
                P("Input.dispatchMouseEvent mouseWheel"),
                P("input.performActions wheel source")),
            [Capability.PointerDrag] = new Row("Dragging with the pointer",
                P("mouseMoved steps between press and release"),
                P("pointer moves between down and up")),
            [Capability.Html5DragAndDrop] = new Row("HTML5 drag and drop",
                P("Input.setInterceptDrags / dragIntercepted / dispatchDragEvent"),
                U("a synthesized drag fires dragstart but never dragover or drop")),
            [Capability.InsertText] = new Row("Inserting text",
                P("Input.insertText"),
                P("insertText" + Catalogue + ": key actions would send key events")),
            [Capability.SelectOptions] = new Row("Choosing select options",
                P("selectOptions" + Catalogue + ": a select's option list is browser interface the Input domain does not reach"),
                P("selectOptions" + Catalogue)),
            [Capability.FileUpload] = new Row("Uploading files",
                P("Page.setInterceptFileChooserDialog / fileChooserOpened, DOM.setFileInputFiles"),
                P("input.setFiles, input.fileDialogOpened")),
            [Capability.Dialogs] = new Row("Handling dialogs",
                P("Page.javascriptDialogOpening / handleJavaScriptDialog"),
                P("browsingContext.userPromptOpened / handleUserPrompt (an action stays unanswered until its dialog is handled)")),
            [Capability.Downloads] = new Row("Downloads",
                P("Browser.setDownloadBehavior + downloadWillBegin / downloadProgress"),
                P("browser.setDownloadBehavior + downloadWillBegin / downloadEnd")),
            [Capability.CancelDownload] = new Row("Cancelling a download",
                P("Browser.cancelDownload"),
                U("WebDriver BiDi has no command that cancels a download (a finished download needs none: cancelling it does nothing on every browser)")),
            [Capability.Clipboard] = new Row("Copying and pasting",
                P("key events with commands copy / paste; Browser.grantPermissions"),
                P("Ctrl+C / Ctrl+V key events (no permission needed)")),
            [Capability.Viewport] = new Row("Setting the viewport",
                P("Emulation.setDeviceMetricsOverride (+ screenOrientation) on every page"),
                P("browsingContext.setViewport (per user context), emulation.setScreenOrientationOverride")),
            [Capability.ColorScheme] = new Row("Emulating the colour scheme",
                P("Emulation.setEmulatedMedia prefers-color-scheme"),
                P("emulation.setMediaFeaturesOverride on the user context; launch preference")),
            [Capability.ColorSchemeNoPreference] = new Row("Emulating the \"no-preference\" colour scheme",
                P("Emulation.setEmulatedMedia prefers-color-scheme no-preference (the page then matches light, phase 3)"),
                U("emulation.setMediaFeaturesOverride accepts only light, dark or null (Firefox 161, phase 3 probe)")),
            [Capability.OtherMediaFeatures] = new Row("Emulating reduced motion, forced colours, contrast, pointer or hover media features",
                N("Emulation.setEmulatedMedia features (only prefers-color-scheme was probed)"),
                U("emulation.setMediaFeaturesOverride accepts only prefers-color-scheme")),
            [Capability.TouchScreenEmulation] = new Row("Emulating a touch screen",
                P("Emulation.setTouchEmulationEnabled"),
                U("emulation.setTouchOverride is an unknown command")),
            [Capability.Locale] = new Row("Emulating the locale",
                P("Emulation.setLocaleOverride + setUserAgentOverride acceptLanguage (navigator.language)"),
                P("emulation.setLocaleOverride")),
            [Capability.TimeZone] = new Row("Emulating the time zone",
                P("Emulation.setTimezoneOverride"),
                P("emulation.setTimezoneOverride")),
            [Capability.Permissions] = new Row("Granting permissions",
                P("Browser.grantPermissions"),
                P("permissions.setPermission (clipboard needs none: not a Firefox permission)")),
            [Capability.Cookies] = new Row("Reading and writing cookies",
                P("Storage.getCookies / setCookies per browser context"),
                P("storage.getCookies / setCookie / deleteCookies per user context")),
            [Capability.LocalStorage] = new Row("Reading and writing localStorage",
                P("DOMStorage.getDOMStorageItems / setDOMStorageItem"),
                P("readLocalStorage, writeLocalStorage" + Catalogue)),
            [Capability.NetworkEvents] = new Row("Observing requests and responses",
                P("Network.requestWillBeSent / responseReceived / loadingFinished"),
                P("network.beforeRequestSent / responseStarted / responseCompleted / fetchError")),
            [Capability.NetworkBodies] = new Row("Reading request and response bodies",
                P("Network.getResponseBody, Fetch.getResponseBody"),
                P("network.addDataCollector / getData")),
            [Capability.WebSocketFrames] = new Row("Reading WebSocket frames",
                P("Network.webSocketFrameSent / webSocketFrameReceived"),
                U("no WebSocket frame events of any kind, only the handshake request")),
            [Capability.WebSocketClose] = new Row("Observing when a WebSocket closes",
                P("Network.webSocketClosed / webSocketFrameError"),
                U("only the handshake request is reported; nothing says when the connection closes or fails (phase 6)")),
            [Capability.UndisplayedErrorBody] = new Row("Reading the body of an error page the browser does not display",
                P("Network.getResponseBody (Chrome and Edge show their own error page and keep the body)"),
                U("Firefox ends such a navigation with NS_ERROR_NET_ERROR_RESPONSE and its data collector reports the body as aborted (phase 6)")),
            [Capability.InterceptRequests] = new Row("Intercepting requests",
                P("Fetch.enable + requestPaused; fulfillRequest / failRequest / continueRequest"),
                P("network.addIntercept beforeRequestSent; provideResponse / failRequest / continueRequest")),
            [Capability.ReplaceStartedResponse] = new Row("Replacing a response after it has started",
                P("Fetch requestPaused at the Response stage + fulfillRequest"),
                U("provideResponse works only at beforeRequestSent")),
            [Capability.ChangeResponseContentType] = new Row("Changing a response's content type",
                P("Fetch.fulfillRequest / continueResponse with headers"),
                U("continueResponse cannot modify content-type")),
            [Capability.ConsoleAndErrors] = new Row("Reading console messages and page errors",
                P("Runtime.consoleAPICalled / exceptionThrown, Log.entryAdded"),
                P("log.entryAdded")),
            [Capability.Screenshots] = new Row("Taking screenshots",
                P("Page.captureScreenshot (clip in document coordinates from Page.getLayoutMetrics, captureBeyondViewport; launch feature CDPScreenshotNewSurface); the text caret hidden by a protocol-made inspector stylesheet (CSS.createStyleSheet, invisible to the page) (phase 7)"),
                P("browsingContext.captureScreenshot (origin viewport or document; box or element clip); its captures never show the text caret (phase 7)")),
            [Capability.ScreenshotWithoutBackground] = new Row("Taking a screenshot without the page's default background",
                P("Emulation.setDefaultBackgroundColorOverride transparent around the capture (phase 7)"),
                U("browsingContext.captureScreenshot draws the default white background and WebDriver BiDi has no command that changes it (phase 7)")),
            [Capability.ScreenshotAnimationsStopped] = new Row("Stopping animations for a screenshot",
                P("Animation.enable (reports the running animations), the timeline frozen (setPlaybackRate 0), seekAnimations: finite ones to their end, infinite ones to 0; the rate restored after the capture (phase 7)"),
                U("WebDriver BiDi has no animation module, and stopping the page's animations without one would need a script of the library's own (phase 7)")),
            [Capability.Evaluate] = new Row("Evaluating an expression in the page",
                P("Runtime.evaluate (works under a strict Content-Security-Policy)"),
                P("script.evaluate (works under a strict Content-Security-Policy)")),
            [Capability.WebGpu] = new Row("Using WebGPU",
                P("--enable-features=Vulkan --enable-gpu on Linux (Available), --disable-gpu (Unavailable); SystemInfo.getInfo + webGpuInfo" + Catalogue + " (phase 7)"),
                U("Firefox 161 has no WebGPU here ('gpu' in navigator is false)")),
            [Capability.AudioObservation] = new Row("Observing audio contexts",
                P("WebAudio.enable in every page's paused set-up; contextCreated / contextChanged / contextWillBeDestroyed, reset per main-frame document; getRealtimeData (phase 7)"),
                U("no protocol route to the page's audio contexts")),
        };

        foreach (var capability in Enum.GetValues<Capability>())
        {
            if (!rows.ContainsKey(capability))
            {
                throw new InvalidOperationException("The capability table has no row for " + capability + ".");
            }
        }
        return rows;
    }
}

/// <summary>The capability column of one back end, with the throwing helper.</summary>
internal sealed class BrowserCapabilities
{
    /// <summary>Creates the view for a browser.</summary>
    /// <param name="browser">The browser.</param>
    public BrowserCapabilities(Browser browser)
    {
        Browser = browser;
    }

    /// <summary>The browser.</summary>
    public Browser Browser { get; }

    /// <summary>True when supported.</summary>
    /// <param name="capability">The capability.</param>
    /// <returns>True when supported.</returns>
    public bool Supports(Capability capability) => CapabilityTable.IsSupported(capability, Browser);

    /// <summary>Throws <see cref="PlayTestNotSupportedException"/> when unsupported.</summary>
    /// <param name="capability">The capability.</param>
    public void Require(Capability capability) => CapabilityTable.Require(capability, Browser);
}
