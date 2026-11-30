================================================================================
MAINTAINER-README: the PlayTest Site (the fixture application of
CodeBrix.WebPlatform.PlayTest's own tests)
tests/CodeBrix.WebPlatform.PlayTest.Tests.Site
================================================================================


PURPOSE
=======
The PlayTest Site is the application the library's own tests
(tests/CodeBrix.WebPlatform.PlayTest.Tests) drive in real browsers. It is a
STANDARD CodeBrix.WebPlatform application, shaped like the platform's
SoundAndPicture sample:

  - one ASP.NET Core backend (the platform's two Backend calls, the platform's
    strict Content-Security-Policy, attribute-routed controllers, one typed
    SignalR hub, a cookie sign-in), serving the built frontend from
    frontend-built/;
  - one build program (the platform's FrontendBuilder);
  - one frontend application at the site root, in Rust and Dioxus compiled to
    WebAssembly, calling the backend through the GENERATED client code.

There is no JavaScript of the site's own, no hand-written script, no Node.js
and no plain static HTML test page. The only JavaScript in the built site is
the glue the Rust toolchain generates (wasm-bindgen, dx). The browser is
reached from Rust through web-sys and js-sys only.

Every page is built so that a test can assert a visible, deterministic
outcome:
  - every interactive element has a native element or an ARIA role, an
    accessible name, and a data-testid;
  - every page that has actions writes what happened into a STATUS LINE
    (role="status", test id <page>-status, the newest entry) and a LOG (a
    list, test id <page>-log, items <page>-log-entry, oldest first), because a
    test cannot read the WebAssembly's state. Both have fixed heights, so
    writing to them never moves the controls below them;
  - every page sets the browser's title to "<Page> - PlayTest Site" and shows
    the page's name as its one level-1 heading (test id page-heading).


LAYOUT
======
  backend/PlayTestSite.Api/            the backend (public partial class Program)
    Controllers/  Contracts/  Hubs/  State/
    FixturePicture.cs                   the fixture's picture as SVG text
    WireDeclarations.cs                 [assembly: WireRequestMarker("PlayTestSite")]
    frontend-built/                     BUILD OUTPUT (ignores itself in git)
  build/PlayTestSite.BuildFrontend/    the build program
  frontend/                            Rust / Dioxus
    Cargo.toml  Cargo.lock  Dioxus.toml  index.html  tailwind.css
    assets/fixture-picture.svg          the fixture's picture
    src/main.rs  routes.rs  layout.rs  ui.rs  web.rs  pages/*.rs
    src/generated/ platform/ .cargo/ target/ assets/generated/
                                        BUILD OUTPUT (each ignores itself)
  MAINTAINER-README.txt                 this file

The repository's root nuget.config and temp-packages/ are TEMPORARY (see THE
PACKAGES below).


PREREQUISITES
=============
The .NET SDK the repository's global.json selects, and Rust with the
wasm32-unknown-unknown target. Everything else (dx, wasm-bindgen, wasm-opt,
Tailwind, libgit2, the platform's crates) arrives with the NuGet packages.
`dotnet run --project build/PlayTestSite.BuildFrontend -- check` says what is
missing. Nothing is downloaded at build time beyond the NuGet restore; the
frontend builds offline from the platform's vendored crates
(CrateMode.PlatformCratesOnly).


BUILD AND RUN
=============
All commands from tests/CodeBrix.WebPlatform.PlayTest.Tests.Site/. Build these
projects BY PATH; they are not in the repository's .slnx.

  dotnet run --project build/PlayTestSite.BuildFrontend -- check
      the machine's prerequisites
  dotnet run --project build/PlayTestSite.BuildFrontend -- build
      builds the backend in Release (to map it), writes the generated client
      code and the crates into frontend/, builds the frontend in Release into
      backend/PlayTestSite.Api/frontend-built/ (with .br/.gz copies), and
      writes THIRD-PARTY-NOTICES.txt there
  dotnet run --project build/PlayTestSite.BuildFrontend -- build --debug
      the same, a Debug frontend (quicker, not shrunk, not compressed)
  dotnet build backend/PlayTestSite.Api/PlayTestSite.Api.csproj -c Release
      after every frontend build (copies frontend-built/ into the output)
  dotnet run --project backend/PlayTestSite.Api --configuration Release --no-build --no-launch-profile --urls http://127.0.0.1:5260
      starts the backend on a loopback port (any free port will do); the
      content root is the project folder, so frontend-built/ is served from
      there. Stop it with Ctrl+C.
  dotnet run --project build/PlayTestSite.BuildFrontend -- run
      build, then start the backend on http://127.0.0.1:5260/
  dotnet run --project build/PlayTestSite.BuildFrontend -- serve
      dx serve with hot reload (a person's tool, not for tests; the hub needs
      AdditionalHubOrigins for the dx origin, which the backend does not add)

THE BACKEND READS THE MANIFEST ONCE: restart it after every frontend build.

Measured on the development laptop (2026-11-29): a frontend build with no
compiled crates in frontend/target took about 45 s; a build with nothing
changed about 6 s; a build after a source change about 19 s.

In-process hosting (the library's normal launch mode):
WebApplicationFactory<PlayTestSite.Api.Program> with Kestrel on a loopback
port. The content root is the backend PROJECT folder (Mvc.Testing's manifest),
so the frontend must have been built first. The backend's state is the
singleton service PlayTestSite.Api.State.SiteState.


THE PACKAGES (TEMPORARY FEED)
=============================
The backend and the build program use CodeBrix.WebPlatform 1.0.333.404 and
CodeBrix.WebPlatform.WebGpu 1.0.333.1244, which are NOT on nuget.org yet. The
repository root's nuget.config adds temp-packages/ beside nuget.org;
temp-packages/ holds ONLY these (SHA256SUMS.txt beside them):

  CodeBrix.WebPlatform.Core.ApacheLicenseForever 1.0.333.404
  CodeBrix.WebPlatform.Backend.ApacheLicenseForever 1.0.333.404
  CodeBrix.WebPlatform.BackendMapper.ApacheLicenseForever 1.0.333.404
  CodeBrix.WebPlatform.FrontendBuilder.ApacheLicenseForever 1.0.333.404
  CodeBrix.WebPlatform.FrontendBuilder.LinuxX64.ApacheLicenseForever 1.0.333.404
  CodeBrix.WebPlatform.WebGpu.ApacheLicenseForever 1.0.333.1244
  CodeBrix.WebPlatform.WebGpu.Graphics.ApacheLicenseForever 1.0.333.1244

Every other dependency comes from nuget.org. Only the Linux x64 host-tools
package is in the feed: a build on another machine needs that machine's
host-tools package (FrontendBuilder.<Platform>) at the same version.

WHEN THE PACKAGES ARE PUBLISHED: set WebPlatformPackageVersion (both project
files) and WebGpuPackageVersion (the build program) to the published versions,
delete the root nuget.config and temp-packages/, clear the NuGet cache entries
of the versions above, build the frontend again (MaterializeAsync brings
frontend/Cargo.lock in step; commit it), and run the library's tests.


TEST USERS
==========
  alice / alice-password   (shown as "Alice Example")
  bob   / bob-password     (shown as "Bob Example")
Not secrets: fixed test data of this fixture (State/TestUsers.cs).


THE BACKEND'S ADDRESSES
=======================
Every POST needs the request marker header X-Requested-With: PlayTestSite (the
platform's check; the generated client sends it); without it the answer is
400 missing_request_header. Error answers are the platform's standard
application/problem+json body ({"title","status","code"}); a 401 that means
"not signed in" has an EMPTY body.

  GET  /api/network/fast               {"message":"fast","count":n}
  POST /api/network/echo               {"text"} -> {"text","length","count"}
  GET  /api/network/slow?ms=N          waits N ms (0..30000), {"delayMs":N}
  GET  /api/network/fail               500 server_error "The fixture failed on purpose."
  GET  /api/network/missing            404 not_found "There is no such thing in the fixture."
  GET  /api/network/headers            X-PlayTest-Fixture: headers,
                                       X-PlayTest-Request-Id: n, Cache-Control: no-store
  GET  /api/network/slow-picture.svg?ms=N   the fixture's picture after N ms (default 1500)
  POST /api/forms/submit               the form -> {"number","summary","fields"};
                                       400 validation_failed (fullName) when blank
  POST /api/files/upload               {"input","files":[{"name","contentType","content"(base64)}]}
                                       -> {"input","files":[{"name","size","sha256"}]}
  GET  /api/files/attachment.txt       Content-Disposition: attachment; filename=playtest-attachment.txt
  GET  /api/files/delayed.txt          Content-Disposition: attachment; filename=playtest-delayed.txt
  GET  /api/files/report.csv           text/csv, no Content-Disposition
  POST /api/auth/sign-in               {"userName","password"} -> the user, and the
                                       cookie playtest_session (HttpOnly, SameSite=Strict,
                                       path /api); 401 invalid_credentials (with a body)
  POST /api/auth/sign-out              204, the cookie removed
  GET  /api/auth/me                    the user; 401 (empty) when not signed in
  POST /api/auth/refresh               the platform's session refresh: the user, or 401 (empty)
  GET  /api/test/state                 everything SiteState holds (JSON)
  POST /api/test/reset                 204; SiteState forgets everything
  GET  /api/test/request-headers       the headers of this request as the backend got them,
                                       {"<lower-case name>":"<values joined with , >"}
                                       (the library's tests of extra headers and Referer)
  GET  /api/test/redirect?to=/path     302 to that path of this site (one leading "/";
                                       anything else 400): the redirect-chain tests
  GET  /api/ws/echo                    a plain WebSocket: every text message comes back
                                       as "echo: <text>" (Origin checked; 400 without upgrade)
  /api/hubs/chat                       the SignalR hub ChatHub: Send(author, text) ->
                                       every connected page gets Message({number,author,text})
  /THIRD-PARTY-NOTICES.txt             the built site's notices (build output)
  every other address                  the application's page (the router decides;
                                       an unknown path shows "Page not found")

SiteState (PlayTestSite.Api.State.SiteState, one instance): SignIns,
SignedInUsers, Uploads, FormPosts, ChatMessages, EchoTexts, WebSocketMessages,
FastCount, Snapshot(), Reset().


THE PAGES
=========
Test ids are listed per page; "{x}" stands for the values named. The layout
around every page: site-name ("PlayTest Site"), header-user ("Not signed in" /
"Signed in as <user>"), the navigation (nav "Main") with links nav-home,
nav-locators, nav-actions, nav-forms, nav-input, nav-dialogs, nav-files,
nav-clipboard, nav-network, nav-state, nav-environment, nav-popups,
nav-canvas, nav-audio, nav-slow, nav-redirect (the router's links: real
addresses, no page load; the current page's link is bold), and page-heading.

/  Home
    home-intro; home-pages (list "Pages") with a link per page, test id
    home-nav-<page>.

/locators  Locators (status locators-status, log locators-log)
    Names: buttons "Save" (save-exact), "Save as" (save-as), "save"
      (save-lower), "   Extra    spaces   " (spaced-name; accessible name
      "Extra spaces"), "X" with aria-label "Close panel" (icon-button). A
      click logs "Clicked: <name>".
    Text: text-hello "Hello, PlayTest", text-nested "Nested bold text" (bold
      in a strong), text-unique "Unique text 42".
    Labels: "First name" (label for, label-for), "Last name" (wrapping label,
      label-wrapping), "Search query" (aria-label, search input, label-aria),
      "City" (aria-labelledby, label-labelledby).
    Placeholder "Type a nickname" (placeholder-input); image with alt
      "Fixture picture: a blue square with an orange circle"
      (fixture-picture); span with title "A title attribute" and text "Text
      with a title" (title-span).
    by-test-id "Found by test id"; CSS: #css-target-id / .css-target "Found
      by CSS".
    Several matches: three buttons "Duplicate" (duplicate-1..3); list
      "Products" of three cards (product-card each) with a heading (Apple,
      Banana, Cherry), "Price ..." and a button "Add to cart" (logs "Clicked:
      Add to cart (<name>)") - for filtering by text and by child, and
      chaining.
    Hidden: hidden-display (display:none, "Hidden by display"),
      hidden-visibility (visibility:hidden), zero-size inside zero-size-box
      (0x0, overflow hidden), aria-hidden-box (aria-hidden, "Hidden from
      assistive technology"); disabled-button "Disabled action"; readonly-input
      (value "Read only value", name "Read only field"); visible-text.
    Headings: the page's h1, heading-2 "Level two heading", heading-3,
      heading-4 (h2..h4), and each section's h2.
    List "Fruits" (fruit-list: Apple, Banana, Cherry); table score-table with
      caption "Scores", column headers Name / Score, rows Ada 10, Grace 9,
      Linus 8.
    Shadow root: shadow-host holds an OPEN shadow root (made from Rust through
      web-sys) with a button "Shadow button" (test id shadow-button) and a
      span shadow-text; the button logs "Clicked: Shadow button".

/actions  Actions (actions-status, actions-log)
    click-button "Click me" ("Clicked: Click me"); double-click-button
    "Double-click me" ("Double-clicked"); right-click-button "Right-click me"
    ("Right-clicked"; the browser menu is suppressed); hover-button "Hover me"
    ("Hovered"/"Unhovered"; shows tooltip, role tooltip, "Tooltip text");
    focus-input (label "Focus field": "Focused: Focus field" / "Blurred: Focus
    field").
    Waiting (each timer starts when the page appears; all end after 1 s,
    logged "Timers done"): enabled-later "Enabled later" (disabled for 1 s);
    appears-later "Appeared later" (absent for 1 s); moving-button "Moving
    target" (slides 240 px right for 1 s, then stays); covered-button
    "Covered button" under overlay (a covering element, "Overlay", removed
    after 1 s; a click that lands on it logs "Clicked: Overlay").
    Each logs "Clicked: <name>".
    Counter: increment "Increment", counter-value "Count: n".
    Scrolling: scroll-box (region "Scrolling box", 40 rows, the last one the
      button inner-far-button "Inner far button"); spacer (2400 px); far-button
      "Far down button".

/forms  Forms (forms-status, forms-log)
    Form fixture-form ("Fixture form", novalidate): full-name "Full name"
    (required; full-name-error, role alert, "Enter your full name." on a blank
    submit, with aria-invalid; aria-describedby and aria-errormessage both name
    full-name-error); email "Email"; password "Password"; quantity
    "Quantity" (number 0..99); comments "Comments" (textarea); subscribe
    "Subscribe to the newsletter" (checkbox); terms "Accept the terms" with
    make-indeterminate "Make indeterminate" and terms-state ("Terms:
    checked|unchecked|indeterminate"); plan-group "Plan" with radios
    plan-basic / plan-standard / plan-premium; country "Country" (select:
    Norway no, Sweden se, Denmark dk, Finland fi; default no); toppings
    "Toppings" (multiple select: cheese, ham, olives, pineapple); volume
    "Volume" (range 0..100, default 50; volume-value); date "Date"; time
    "Time"; colour "Colour" (default #336699); editable (contenteditable,
    role textbox, "Editable notes"; editable-value "Editable: ...").
    submit "Submit" posts to /api/forms/submit; form-result shows "Received
    #n from <name> | colour=...; comments=...; ..." (fields sorted). reset
    "Reset" (the form's reset event: the application puts every field back to
    its default and prevents the browser's own reset, which would clear the
    fields whose value Dioxus sets as a property; logs "reset").
    The log records "input <field>=<value>" and "change <field>=<value>" (the
    password: its length only).
    Events field: events-field ("Events field") logs "input: <value>",
    "change: <value>", "keydown: <chord> (<code>)[ repeat]", "keyup: ...".
    A chord is the modifiers held in the order Control, Alt, Shift, Meta, then
    the key's value ("Control+a", "Shift+ArrowRight", "Space").

/input  Keyboard and pointer (input-status, input-log)
    key-area (focusable group "Key area"): "keydown: Control+a (KeyA)",
      "keyup: ...", " repeat" for an auto-repeated key; key-held "Last chord
      down: ...".
    pointer-area ("Pointer area"): logs "pointerdown x,y button=b buttons=n
      type=mouse", "pointerup ...", "click x,y button=b detail=n", "dblclick",
      "contextmenu" (coordinates relative to the area); moves are counted, not
      logged: pointer-moves "Moves: n", pointer-last-move "Last move: x,y
      buttons=n".
    touch-area (button "Touch area"): "touchstart touches=n changed=n at x,y",
      "touchend ...", "tap" (the click that follows).
    wheel-area ("Wheel area"): "wheel dx=.. dy=.. mode=..." (the page does not
      scroll); scroll-log-box (region "Scrolling log box"): "scroll top=n".
    HTML5 drag and drop: drag-item-A / drag-item-B ("Item A", "Item B",
      draggable) onto drop-zone-1 / drop-zone-2 (regions "Zone 1", "Zone 2"):
      "dragstart A", "Dropped A on Zone 1", "dragend A"; drop-zone-1-items lists
      what was dropped.
    Pointer drag: pointer-slider (role slider "Pointer slider", 0..100,
      aria-valuenow): press, move and release on the track (pointer events with
      pointer capture) set the value from the pointer's x; ArrowLeft/Right step
      by 1; "slider drag start at n", "slider drag end at n"; pointer-slider-value
      "Slider value: n"; pointer-slider-thumb.

/dialogs  Dialogs (dialogs-status, dialogs-log)
    show-alert "Show alert": window.alert("Hello from the PlayTest Site"), then
      "Alert closed". show-confirm "Show confirm": confirm("Do you agree?") ->
      "Confirm result: true|false". show-prompt "Show prompt":
      prompt("What is your name?", "Guest") -> "Prompt result: <text>" or
      "Prompt result: (cancelled)".
    warn-on-leave ("Warn before leaving the page"): while checked, leaving or
      reloading the page raises the browser's beforeunload dialog.
    open-dialog "Open dialog" opens fixture-dialog (a dialog element, modal,
      titled "Fixture dialog", dialog-body) with close-dialog "Close dialog";
      Escape cancels it ("Dialog cancelled"); dialog-state "Dialog open:
      true|false".
    menu-button "Actions" (aria-haspopup menu, aria-expanded) opens
      actions-menu (role menu) with menuitems menu-item-Copy, menu-item-Paste,
      menu-item-Delete ("Menu: Copy"); Escape closes it.
    tablist ("Fixture tabs") with tabs tab-first "First tab", tab-second,
      tab-third (aria-selected, aria-controls) and panels panel-0..panel-2
      (role tabpanel; only the selected one is not hidden); ArrowLeft/Right move
      between tabs; "Tab: <label>".

/files  Files (files-status, files-log)
    single-file "Single file", multiple-files "Several files": chosen-single /
      chosen-multiple "Chosen (...): <name> (<size> bytes), ..."; the files are
      uploaded at once, uploaded-single / uploaded-multiple "Uploaded (...):
      <name> <size> <sha256>, ...".
    open-file-chooser "Choose a file" clicks hidden-file-input (display:none)
      from code: chosen-button, uploaded-button.
    download-attachment "Download the attachment" (/api/files/attachment.txt,
      saved as playtest-attachment.txt); download-report "Download the report"
      (/api/files/report.csv with download="playtest-report.csv");
      download-delayed "Download after a delay" (starts
      /api/files/delayed.txt 1.5 s after the click).

/clipboard  Clipboard (clipboard-status, clipboard-log)
    copy-text "Text to copy" (default "PlayTest clipboard text"); copy-button
    "Copy" (navigator.clipboard.writeText: "Copied: <text>" or "Copy failed:
    <reason>"); paste-button "Paste" (readText: "Pasted: <text>", pasted-text);
    source-field "Source field" (logs "copy event", "cut event"); scratch-field
    "Scratch field" (logs "paste event" and "input scratch=...").

/network  Network (network-status, network-log)
    call-fast "Fetch fast JSON" -> result-fast "fast #n"; echo-text + call-echo
    "Post echo" -> result-echo "<text> (n characters, echo #n)"; slow-ms +
    call-slow "Call slow endpoint" -> result-slow "waiting..." then "waited N
    ms"; call-fail -> result-fail "error 500 server_error: The fixture failed
    on purpose."; call-missing -> result-missing "error 404 not_found: There is
    no such thing in the fixture."; call-headers -> result-headers "request n
    with X-PlayTest-Fixture, X-PlayTest-Request-Id, Cache-Control".
    WebSocket: ws-connect, ws-disconnect, ws-text (default "ping"), ws-send;
      ws-state "WebSocket: closed|connecting|open"; ws-messages ("echo:
      ping").
    Chat hub: hub-state "Hub: Connected" (Disconnected, Connecting,
      Reconnecting); chat-author (default "guest"), chat-text, chat-send "Send
      to chat"; chat-messages, each chat-message "#n <author>: <text>" - every
      page connected to the hub (any browser context) gets every message.
    Console: console-log / console-info / console-warn / console-error write
      "PlayTest log line" / "PlayTest info line" / "PlayTest warning line" /
      "PlayTest error line" at those levels. throw-error throws an uncaught
      Error "PlayTest Site deliberate uncaught error" from a timer callback (the
      page keeps working). panic-button "Panic (stops the application)":
      console error "panicked: panicked at src/pages/network.rs:...:
      PlayTest Site deliberate panic", then the uncaught "RuntimeError:
      unreachable"; the application then no longer answers (reload).

/state  State (state-status, state-log)
    signed-in-as "Not signed in" / "Signed in as alice" (from /api/auth/me when
    the page appears). Signed out: sign-in-form ("Sign in") with user-name
    "User name", password "Password", sign-in "Sign in"; sign-in-message (role
    alert) "The user name or password is wrong.". Signed in: sign-out "Sign
    out".
    preference-group "Favourite colour" with radios preference-red /
      preference-green / preference-blue, saved in localStorage under
      "playtest.preference"; preference-value "Preference: green" or
      "Preference: (none)"; preference-clear.
    set-page-cookie sets playtest_page_cookie=yes (path /, visible to the page);
      refresh-cookies; page-cookies "Cookies visible to the page: <names>" (the
      HttpOnly session cookie never appears).

/environment  Environment (no log; values are read again on resize and on a
    colour-scheme change: environment-changes "Changes seen: n")
    viewport-size "Viewport: WxH"; orientation "Orientation:
    landscape|portrait"; pixel-ratio "Device pixel ratio: n"; color-scheme
    "Colour scheme: light|dark" and scheme-swatch (white in light, black in
    dark); language, languages; time-zone "Time zone: <IANA name>"; fixed-date
    "Fixed instant: ..." (2026-03-15 12:00:00 UTC formatted with dateStyle
    full and timeStyle long, in the browser's language and time zone);
    permissions list: permission-geolocation, -notifications,
    -clipboard-read, -camera ("<name>: granted|denied|prompt|unsupported");
    user-agent.
    THE WHOLE SITE follows the colour scheme: the page background is white
    (light) or Tailwind slate-950 (dark), solid.

/popups  Popups (popups-status, popups-log)
    popup-link "Open the target in a new tab" (target _blank,
    /popup-target?from=link); popup-button "Open with window.open"
    (/popup-target?from=window-open; logs "window.open: opened|blocked").
/popup-target  Popup target
    popup-target-marker "This is the popup target page."; popup-opened-by
    "Opened by: link|window-open|nobody"; popup-has-opener "Has opener:
    true|false".

/canvas  Canvas
    WebGPU (the CodeBrix.WebPlatform.WebGpu packages): where WebGPU works, the
    canvas #webgpu-canvas (aria-label "The fixture picture drawn with WebGPU:
    a red square, a green circle and a yellow bar on dark blue.") and
    webgpu-adapter "WebGPU adapter: ...". The canvas element PUBLISHES its
    state as attributes, set from the drawing layer: data-testid
    "webgpu-canvas", data-state "ready" (after the first frame),
    data-frame-count (frames drawn), data-surface "WxH" (device pixels),
    data-adapter (the adapter's name, or its backend and kind where the
    browser gives no name). Where WebGPU is not available: webgpu-fallback
    (role status, data-state "unavailable") "WebGPU is not available in this
    browser (...), so the WebGPU picture is not drawn."
    canvas-2d: a 2D canvas (role img) drawn from Rust through web-sys,
    data-state "ready".
    THE PICTURE (both canvases, 320x180 CSS pixels): background #1e3a8a; red
    square #ef4444 at 20,20 size 80x80; green circle #22c55e centred 200,90
    radius 50; yellow bar #facc15 at 20,140 size 280x20.
    Headless Chrome and Edge on this laptop draw with WebGPU when started
    with --enable-features=Vulkan --enable-gpu (what PlayTestApplication's
    WebGpu = Available, the default, passes; the sample's
    --enable-unsafe-webgpu --use-angle=vulkan works too); without them,
    with Unavailable (--disable-gpu) and in Firefox the fallback shows.
    Animations (phase 7, for the screenshot tests; keyframe rules in
    frontend/tailwind.css): spinner (role img, "A square that turns for
    ever": a 1 s rotation, infinite) and slow-slider (role img, "A square
    that slides once, for four seconds": 200 px to the right, linear, from
    when the page appears, then it stays), both in animation-section.

/audio  Audio (audio-status, audio-log)
    PLAIN browser audio (Web Audio through web-sys; no audio package):
    play-tone "Play tone" (a 440 Hz sine at gain 0.1), stop-tone "Stop";
    audio-state "Audio context: none|suspended|running|closed"; tone-playing
    "Tone playing: true|false". Opened as /audio?autostart (a page load with
    that query), the tone starts with no click: with autoplay allowed the
    context is "running", otherwise "suspended".

/slow  Slow page (slow-status, slow-log)
    Waits on the backend: slow-data "Data: loading" -> "Data: loaded after
    1500 ms" (/api/network/slow?ms=1500); slow-picture (alt "A picture the
    backend answers late", /api/network/slow-picture.svg?ms=1500);
    slow-picture-state "Picture: loading|loaded|failed"; slow-done "Slow page
    loaded" once both are in.

/redirect  Redirecting
    redirect-message, then after 0.5 s the router REPLACES the address with
    /redirected (no history entry is added).
/redirected  Redirected
    redirected-message "You were sent here by the redirecting page."

any other address  Page not found
    not-found-path "There is no page at /<path>."; not-found-home.


EXPECTED CONSOLE AND NETWORK NOISE
==================================
  - /state when nobody is signed in: GET /api/auth/me answers 401, the
    platform's client then calls POST /api/auth/refresh (401 too). Browsers
    may log the 401s.
  - /canvas without WebGPU: the browser may log "No available adapters." as
    information.
  - Every address but /api/... answers the application's page, so a
    file-like address that does not exist (/favicon.ico) is 404; the site
    names its icon (/assets/fixture-picture.svg) so browsers do not ask for
    /favicon.ico.


ASSETS
======
  frontend/assets/fixture-picture.svg (and the same SVG text in
  backend/PlayTestSite.Api/FixturePicture.cs): created for this fixture, a
  blue square, an orange circle and a white triangle, no text. No other
  image, font or sound is in the fixture. Text is drawn in the browser's own
  sans-serif font (Tailwind's default stack), so screenshots of text differ
  between machines; compare canvases and solid areas, not text pixels.


WHAT THE FIXTURE DOES NOT HAVE, AND WHY
=======================================
  - No JavaScript test pages or scripts of its own: everything is Rust through
    web-sys and js-sys (the platform's rule).
  - Inline style attributes are refused by the site's policy: the moving
    button's animation is a keyframe rule in frontend/tailwind.css; the
    slider's thumb is placed through the element's style object (CSSOM,
    allowed).
  - The file upload goes through the generated client as JSON (base64 bytes):
    the platform maps no [FromForm] action, so there is no multipart form
    post.
  - The WebSocket echo is not in the generated code ([WireIgnore]): the
    platform generates clients for REST actions and hubs only; the page uses
    the browser's WebSocket through web-sys.
  - /api/test/state, /api/test/reset, /api/test/request-headers and
    /api/test/redirect are [WireIgnore]: test hooks, never called by the pages.
  - The page title is set with codebrix_webplatform::browser::set_title, not
    Dioxus's document::Title (which runs a script the policy refuses).
  - The router module allows the unreachable_code lint: Dioxus 0.7.10's
    Routable derive generates an unreachable call for the catch-all route
    with the current Rust release.
