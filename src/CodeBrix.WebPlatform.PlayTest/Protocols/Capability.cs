namespace CodeBrix.WebPlatform.PlayTest.Protocols;

/// <summary>
/// A capability the engine may need from a browser back end, at the level the engine speaks
/// ("find by role and name", "read WebSocket frames"), never at protocol level. Each one is declared
/// supported or unsupported per browser in <see cref="CapabilityTable"/>.
/// </summary>
internal enum Capability
{
    /// <summary>Launch the installed browser with a temporary profile and end it cleanly.</summary>
    LaunchAndClose,

    /// <summary>Isolated browser contexts (own cookies and storage).</summary>
    IsolatedContexts,

    /// <summary>Open and close pages (tabs) in a context.</summary>
    Pages,

    /// <summary>Navigate and wait for load states; reload; history.</summary>
    Navigation,

    /// <summary>Read the document title.</summary>
    PageTitle,

    /// <summary>Follow popups and pages the application opens.</summary>
    Popups,

    /// <summary>Find elements by CSS selector.</summary>
    LocateByCss,

    /// <summary>Find elements by their text.</summary>
    LocateByText,

    /// <summary>Find elements by role and accessible name (exact, substring, case-insensitive, regular expression).</summary>
    LocateByRole,

    /// <summary>Find elements by role including hidden elements (<c>IncludeHidden = true</c>).</summary>
    LocateByRoleIncludingHidden,

    /// <summary>Find a password input by the textbox role.</summary>
    LocatePasswordInputByRole,

    /// <summary>Find elements by label, placeholder, alt text, title or test id.</summary>
    LocateByAttributes,

    /// <summary>Find elements inside open shadow roots.</summary>
    OpenShadowRoots,

    /// <summary>Work inside frames (each element reference carries its frame).</summary>
    Frames,

    /// <summary>Element box and quads, visibility, stability and hit testing (actionability).</summary>
    ElementGeometry,

    /// <summary>Element state: enabled, editable, checked, selected, value, text, attributes, focus.</summary>
    ElementState,

    /// <summary>Scroll an element into view and focus it.</summary>
    ScrollAndFocus,

    /// <summary>Read an element's computed accessible name or role (ToHaveAccessibleName, ToHaveRole).</summary>
    AccessibleNameAndRole,

    /// <summary>Read the whole accessibility tree.</summary>
    FullAccessibilityTree,

    /// <summary>Read an element's JavaScript properties beyond value, checked and indeterminate (ToHaveJSProperty).</summary>
    ElementProperties,

    /// <summary>Mouse input: move, click, double click, right click, hover.</summary>
    MouseInput,

    /// <summary>Keyboard input: text, named keys, chords, held keys released at the end.</summary>
    KeyboardInput,

    /// <summary>Automatic repeat of a held key.</summary>
    KeyAutoRepeat,

    /// <summary>Touch input, including multi-touch.</summary>
    TouchInput,

    /// <summary>Pen input.</summary>
    PenInput,

    /// <summary>Mouse wheel scrolling.</summary>
    WheelInput,

    /// <summary>Drags built from pointer events.</summary>
    PointerDrag,

    /// <summary>HTML5 drag and drop onto a drop zone (DragTo).</summary>
    Html5DragAndDrop,

    /// <summary>Insert text as an input method would (Fill).</summary>
    InsertText,

    /// <summary>Choose options of a select element.</summary>
    SelectOptions,

    /// <summary>Set the files of a file input; observe the file chooser.</summary>
    FileUpload,

    /// <summary>Alert, confirm, prompt and beforeunload dialogs.</summary>
    Dialogs,

    /// <summary>Downloads and their files.</summary>
    Downloads,

    /// <summary>Cancelling a download that is in progress.</summary>
    CancelDownload,

    /// <summary>Copy and paste through the keyboard.</summary>
    Clipboard,

    /// <summary>A fixed viewport (1920x1080 or 1080x1920, scale 1) and screen orientation.</summary>
    Viewport,

    /// <summary>Light or dark colour scheme.</summary>
    ColorScheme,

    /// <summary>The "no-preference" colour scheme (ColorScheme.NoPreference).</summary>
    ColorSchemeNoPreference,

    /// <summary>Reduced motion, forced colours, contrast, pointer and hover media features.</summary>
    OtherMediaFeatures,

    /// <summary>Emulate a touch screen (navigator.maxTouchPoints).</summary>
    TouchScreenEmulation,

    /// <summary>Locale.</summary>
    Locale,

    /// <summary>Time zone.</summary>
    TimeZone,

    /// <summary>The common permissions (geolocation, notifications, camera, microphone, clipboard).</summary>
    Permissions,

    /// <summary>Read, write and clear cookies per context.</summary>
    Cookies,

    /// <summary>Read and write localStorage (saved sign-in state).</summary>
    LocalStorage,

    /// <summary>Observe requests and responses: method, URL, status, headers, timing.</summary>
    NetworkEvents,

    /// <summary>Read request and response bodies.</summary>
    NetworkBodies,

    /// <summary>Read WebSocket frames.</summary>
    WebSocketFrames,

    /// <summary>Observe a WebSocket closing or reporting an error (IWebSocket.Close, IsClosed, SocketError).</summary>
    WebSocketClose,

    /// <summary>Read the body of a navigation's error response that the browser does not display (a 404 with a JSON body).</summary>
    UndisplayedErrorBody,

    /// <summary>Interception: fulfil, abort or delay a request; change its headers.</summary>
    InterceptRequests,

    /// <summary>Interception: replace a response after it has started.</summary>
    ReplaceStartedResponse,

    /// <summary>Interception: change a response's content type.</summary>
    ChangeResponseContentType,

    /// <summary>Console messages and uncaught page errors.</summary>
    ConsoleAndErrors,

    /// <summary>Page, element and full-page screenshots.</summary>
    Screenshots,

    /// <summary>A screenshot without the page's default white background (OmitBackground).</summary>
    ScreenshotWithoutBackground,

    /// <summary>Stopping animations for a screenshot (Animations = Disabled).</summary>
    ScreenshotAnimationsStopped,

    /// <summary>Evaluate the developer's own expression in the page (EvaluateAsync).</summary>
    Evaluate,

    /// <summary>WebGPU with a real adapter.</summary>
    WebGpu,

    /// <summary>Observe Web Audio contexts: existence, state, advancing clock.</summary>
    AudioObservation,
}
