================================================================================
MAINTAINER-README: the Control Gallery sample (CodeBrix.WebPlatform.PlayTest)
samples/ControlGallery
================================================================================

The library of this repository (src/, tests/, the NuGet package) has its own
maintainer file, MAINTAINER-README.txt at the repository root. This file is
about this sample only.


WHAT IT IS
==========
The Control Gallery is a normal CodeBrix.WebPlatform application with one page
per group of controls and interactions, and the COMPARISON SAMPLE of
CodeBrix.WebPlatform.PlayTest: the same C# test files run against it twice,

  - with Microsoft Playwright for .NET (tests/ControlGallery.Playwright.Tests),
    the reference behaviour, and
  - with CodeBrix.WebPlatform.PlayTest (tests/ControlGallery.PlayTests),

to prove that a test passes both ways and to compare writing tests with the
two libraries, which should feel almost the same. The comparison runs on
Google Chrome only, the Chrome installed on the machine, on both sides.

The application is shaped like the platform's SoundAndPicture sample:

  - one ASP.NET Core backend (the platform's two Backend calls, the platform's
    strict Content-Security-Policy unchanged, attribute-routed controllers, one
    typed SignalR hub, a cookie sign-in) serving the built frontend from
    frontend-built/;
  - one build program (the platform's FrontendBuilder);
  - one frontend application at the site root, in Rust and Dioxus compiled to
    WebAssembly, calling the backend through the GENERATED client code.

No JavaScript of the sample's own: the only JavaScript in the built site is the
glue the Rust toolchain generates (wasm-bindgen, dx). The browser is reached
from Rust through web-sys and js-sys.

It was derived from the repository's fixture application
(tests/CodeBrix.WebPlatform.PlayTest.Tests.Site) and is kept SEPARATE on
purpose (samples are self-contained; the duplication is intentional): the
fixture serves the library's own tests and may grow test-only oddities, the
gallery is a showcase a developer reads.


THE NODE.JS EXCEPTION, AND ITS FENCE
====================================
The CodeBrix.WebPlatform family uses no Node.js anywhere, with ONE exception:
the Microsoft.Playwright NuGet package, referenced by
tests/ControlGallery.Playwright.Tests/ControlGallery.Playwright.Tests.csproj.
Microsoft Playwright for .NET is a thin client over a Node.js driver, which the
package carries (its own node binary and the playwright-core program) and the
build copies into that project's output. The reason for the
exception: the comparison needs the real Microsoft Playwright as its
reference, and there is no Microsoft Playwright without its driver.

The fence:
  - "Microsoft.Playwright" appears in that ONE project file and nowhere else in
    the repository's project files.
  - The package's browser-install step is NEVER run (no playwright.ps1
    install, no Microsoft.Playwright.Program.Main("install"), no npx), and the
    package never downloads anything: the tests launch the INSTALLED Google
    Chrome (Channel = "chrome"). ~/.cache/ms-playwright must not exist after a
    run. If the package ever insists on a browser download, stop: the
    repository must not reach outside nuget.org.
  - The system's own Node.js is never used for anything.
  - The repository's root solution does not include this sample; only
    ControlGallery.slnx does.

The word "Playwright" is allowed inside samples/ControlGallery/ (the project
name, the `#if PLAYWRIGHT` symbol, this file); elsewhere in the repository
only in the root THIRD-PARTY-NOTICES.txt, the one permitted sentence of the
root README.md, the provenance notes of the root MAINTAINER-README.txt, and
the headers and provenance lines of source files adapted from upstream. It
never reaches what a package consumer meets (the package's contracts,
messages, XML documentation and AGENT-README.txt).

Package: Microsoft.Playwright 1.65.1 (MIT, Microsoft Corporation), which
bundles playwright-core (Apache-2.0) and Node.js. It is a dependency of that
test project only; nothing of it is part of the PlayTest package.


LAYOUT
======
  ControlGallery.slnx           the sample's solution (backend, build program,
                                both test projects)
  global.json                   a copy of the repository's (SDK and the
                                Microsoft.Testing.Platform runner)
  nuget.config, temp-packages/  TEMPORARY (see THE TEMPORARY FEED)
  backend/ControlGallery.Api/   the backend (public partial class Program)
    Controllers/ Contracts/ Hubs/ State/
    GalleryPicture.cs           the gallery's picture as SVG text
    WireDeclarations.cs         [assembly: WireRequestMarker("ControlGallery")]
    frontend-built/             BUILD OUTPUT (ignores itself in git)
  build/ControlGallery.BuildFrontend/   the build program
  frontend/                     Rust / Dioxus
    Cargo.toml Cargo.lock Dioxus.toml index.html tailwind.css
    assets/gallery-picture.svg
    src/main.rs routes.rs layout.rs ui.rs web.rs pages/*.rs
    src/generated/ platform/ .cargo/ target/ assets/generated/
                                BUILD OUTPUT (each ignores itself)
  tests/Shared/                 the test files BOTH test projects compile
  tests/ControlGallery.Playwright.Tests/   Microsoft Playwright (the exception)
  tests/ControlGallery.PlayTests/          CodeBrix.WebPlatform.PlayTest
    PlayTestOnly/               the tests that show what PlayTest adds (not
                                shared: they do not compile against the
                                reference)


PREREQUISITES
=============
The .NET SDK the global.json selects, Rust with the wasm32-unknown-unknown
target, and Google Chrome installed (the PlayTests project's own tests also
use Microsoft Edge and Firefox; see THE PLAYTESTS PROJECT). Everything else (dx, wasm-bindgen,
wasm-opt, Tailwind, the platform's crates) arrives with the NuGet packages;
the frontend builds offline from the platform's vendored crates
(CrateMode.PlatformCratesOnly).
`dotnet run --project build/ControlGallery.BuildFrontend -- check` says what
is missing.


BUILD AND RUN THE APPLICATION
=============================
All commands from samples/ControlGallery/ (so that its global.json and
nuget.config apply). Never build the sample from the repository root.

  dotnet run --project build/ControlGallery.BuildFrontend -- check
  dotnet run --project build/ControlGallery.BuildFrontend -- build
      builds the backend in Release (to map it), writes the generated client
      code and the crates into frontend/, builds the frontend in Release into
      backend/ControlGallery.Api/frontend-built/ and writes
      THIRD-PARTY-NOTICES.txt there
  dotnet run --project build/ControlGallery.BuildFrontend -- build --debug
      a Debug frontend (quicker, not shrunk, not compressed)
  dotnet run --project build/ControlGallery.BuildFrontend -- run
      build, then start the backend on http://127.0.0.1:5270/
  dotnet run --project backend/ControlGallery.Api --configuration Release --no-build --no-launch-profile --urls http://127.0.0.1:5270
      start the built backend (any free loopback port will do)

The backend reads the built frontend's manifest once at start: restart it (and
re-run the tests) after every frontend build. The tests host the backend from
its PROJECT folder (the content root Microsoft.AspNetCore.Mvc.Testing finds),
so they always see the latest frontend-built/ without another backend build.

Demonstration users (fixed data of the sample, not secrets; State/GalleryUsers.cs):
  alice / alice-password   (shown as "Alice Example")
  bob   / bob-password     (shown as "Bob Example")


RUN THE TESTS
=============
Build the frontend first (above); the tests do not build it. All commands from
samples/ControlGallery/.

THE TWO TEST PROJECTS compile the SAME shared test files (tests/Shared) and
differ only in the library they run them with and in their small fixture:

  tests/ControlGallery.Playwright.Tests   Microsoft Playwright, the reference
                                          (Chrome only, the Node.js exception)
  tests/ControlGallery.PlayTests          CodeBrix.WebPlatform.PlayTest (the
                                          shared tests on the project's default
                                          browser, plus PlayTestOnly/)

  dotnet test --project tests/ControlGallery.Playwright.Tests
      the shared suite with Microsoft Playwright on the installed Chrome
      (headless). One test class: dotnet test --project ... --filter-class
      ControlGallery.Tests.FormTests
  dotnet test --project tests/ControlGallery.PlayTests
      the shared suite with CodeBrix.WebPlatform.PlayTest on Chrome (the
      default browser), and the PlayTest-only tests on the browsers each one
      names (Chrome, Edge, Firefox: one result row per browser, "... [Edge]")
  dotnet test --project tests/ControlGallery.PlayTests --browser edge
  dotnet test --project tests/ControlGallery.PlayTests --browser firefox
      the shared suite on Edge or Firefox instead (the switch changes the
      default browser; the PlayTest-only tests keep their own browsers). On
      Firefox, the shared tests that need what Firefox's protocol cannot do
      FAIL with "<what> is not supported on Firefox; this test cannot pass on
      Firefox." (THE PLAYTESTS PROJECT lists them).
  dotnet test --solution ControlGallery.slnx
      everything in the solution (both projects; do not pass PlayTest
      switches here, the Playwright project does not know them)

The test program can also be run directly, which shows every PlayTest switch
(--help) and the passed tests with --output detailed:
  dotnet tests/ControlGallery.PlayTests/bin/Debug/net10.0/ControlGallery.PlayTests.dll --output detailed

WATCHING A RUN (a desktop session is needed; never in an unattended run):
  CODEBRIX_PLAYTEST_SLOWMO=400 dotnet test --project tests/ControlGallery.PlayTests --headed --filter-class ControlGallery.Tests.FormTests
      the real browser window, every operation slowed down (SlowMo is 250 ms
      when headed unless the variable says otherwise)
  mkdir -p ~/Temp/gallery-shots && dotnet test --project tests/ControlGallery.PlayTests --screenshotfolder ~/Temp/gallery-shots
      a screenshot after every page operation of every test, with
      screenshot-index.json (the folder must exist and be empty)
A failing PlayTests test writes screenshots of its pages and failure.txt (the
recent actions, navigation, console and network) under
tests/ControlGallery.PlayTests/bin/<Configuration>/net10.0/TestResults/PlayTest/.

The tests of both projects form ONE collection: they share one backend and one
browser for the run and run one at a time; every test gets the backend's
memory cleared and its own browser context (landscape 1920x1080, light colour
scheme), closed after it.


SHARED AND PER-PROJECT FILES
============================
tests/Shared/*.cs are compiled into both test projects (linked Compile items).
Each selects its library in its using block, and the family's rule against
`global using` holds:

    #if PLAYWRIGHT
    using Microsoft.Playwright;
    using PlayTestException = Microsoft.Playwright.PlaywrightException;
    #else
    using CodeBrix.WebPlatform.PlayTest;
    #endif

ControlGallery.Playwright.Tests defines PLAYWRIGHT. A shared file uses only
types and members both libraries have (the contracts in
src/CodeBrix.WebPlatform.PlayTest/Contracts carry Microsoft's names), never
names either library outside that block, and holds no test that cannot pass on
Microsoft Playwright with Chrome. A shared test that needs a member our
library lacks does not compile in ControlGallery.PlayTests: that is the parity
gauge. Nothing in the shared files is skipped.

One test class per page or area: NavigationTests, LocatorTests, ActionTests,
AssertionTests, FormTests, KeyboardAndPointerTests, DialogTests, FileTests,
ClipboardTests, NetworkTests, StateTests, EnvironmentTests, PopupTests,
MediaTests (canvas and audio), ScreenshotTests; GallerySteps holds steps
several classes take (signing in).

PER PROJECT (not shared), with the same type names in both, so the shared
files compile unchanged:
  GalleryFixture      starts the backend and the browser once (collection
                      fixture); NewContextAsync, ResetAsync, BackendStateAsync
  GalleryCollection   the collection definition
  ApplicationTests    the base class of every test class, with the helpers
                      Page, Context, BaseUrl, Id("test-id"), Expect(locator),
                      Expect(page), NewContextAsync() (a second user),
                      ResetAsync(), BackendStateAsync()

The honest set-up difference, which is part of the comparison:
  - Playwright.Tests: Microsoft's WebApplicationFactory<Program> subclassed
    with UseKestrel on a free loopback port (UseKestrel is called in the
    factory that is started, never through WithWebHostBuilder, where the port
    is ignored), StartServer, the bound address from IServerAddressesFeature;
    then Playwright.CreateAsync(), Chromium.LaunchAsync with Channel "chrome",
    Headless and the autoplay switch (Args) for the audio page; a context per
    test with the gallery's viewport, colour scheme and base address; the
    backend's memory cleared and read over HTTP (/api/test/reset and
    /api/test/state). The backend's Program is named in full there:
    Microsoft.Playwright has a Program class of its own.
  - PlayTests: PlayTestApplication.LaunchAsync<Program>() does all of that in
    one call from the project's preferences; the backend's memory is cleared
    and read directly through its GalleryState service (in-process hosting).


THE PLAYTESTS PROJECT
=====================
tests/ControlGallery.PlayTests references CodeBrix.WebPlatform.PlayTest as a
PACKAGE (never a project reference; the version is PlayTestPackageVersion in
its project file, the package is in temp-packages/ until it is published), the
backend project (hosted inside the test process), xUnit v3 and
SilverAssertions. UseMicrosoftTestingPlatformRunner is on, so the PlayTest
switches work when the test program runs on its own.

Its fixture is one call: PlayTestApplication.LaunchAsync<Program>() hosts the
backend on a free loopback port (Production environment, so the strict
Content-Security-Policy users get), and app.NewPageAsync() gives each test a
page in a fresh context of the CURRENT CASE's browser and orientation. The
backend's memory is read and cleared directly through its GalleryState service
(app.Services).

PlayTestOnly/ (what the reference library does not have; a consumer copies
from here):
  BrowserTests       [PlayTestTheory] x [PlayTestBrowser(Chrome, Edge,
                     Firefox)]: rows times browsers; a test that needs what
                     Firefox cannot do names Chrome and Edge only; the same
                     assertion on Firefox fails with the capability message
                     (that test checks the message)
  OrientationTests   [PlayTestOrientation(Portrait)] on three browsers
                     (1080x1920, the navigation above the page) and an explicit
                     landscape test
  EvidenceTests      Stable screenshots measured with PixelStats (the 2D
                     canvas on three browsers; the WebGPU canvas on Chrome and
                     Edge after app.WebGpu.RequireAdapter(); the home page);
                     Firefox's missing WebGPU (IsAvailable false,
                     RequireAdapter's message, the page's fallback); the audio
                     context of the tone through app.Audio (Chrome, Edge)

RESULTS (laptop, 2026-11-29; Chrome 158, Edge 158, Firefox 161):
  - The 159 shared tests pass UNCHANGED on Chrome (as with the reference) and
    on Edge.
  - On Firefox 151 pass; the 8 others fail at the call with the capability
    message, as designed (Firefox's protocol has no such command):
      ActionTests.HoverAsync_shows_the_tooltip_that_describes_the_button,
      FormTests.Submitting_without_a_name_shows_the_required_field_message,
      AssertionTests.Role_name_count_and_state_assertions_take_options_and_Not
          "Reading an element's accessible name, description or role is not
          supported on Firefox; ..."
      LocatorTests.Hidden_elements_are_hidden_and_left_out_of_role_queries_unless_asked_for
          "Finding elements by role including hidden ones is not supported on
          Firefox; ..."
      NetworkTests.WebSocket_frames_sent_and_received_are_observed
          "Reading WebSocket frames is not supported on Firefox; ..."
      NetworkTests.WaitForWebSocketAsync_returns_a_socket_the_page_opens_later
          "Observing when a WebSocket closes is not supported on Firefox; ..."
      KeyboardAndPointerTests.DragToAsync_drags_an_item_onto_a_drop_zone,
      KeyboardAndPointerTests.DragAndDropAsync_drags_between_two_selectors
          "HTML5 drag and drop is not supported on Firefox; ..."
  - The PlayTest-only tests pass (24 result rows).
  - What the comparison found and the library fixed is recorded in the
    repository's MAINTAINER-README.txt (DIFFERENCES FROM THE REFERENCE
    BEHAVIOUR, phase 10).

AFTER A LIBRARY CHANGE: see THE TEMPORARY FEED (pack, replace the package, set
the version, clear our package's NuGet cache entry), then run the PlayTests
project on Chrome, and with --browser edge and --browser firefox. The
Playwright project needs running again only when a SHARED file changes.


THE TEMPORARY FEED
==================
nuget.config adds temp-packages/ beside nuget.org. It is a deliberate,
time-limited allowance for this repository. temp-packages/ holds, with
SHA256SUMS.txt beside them, the UNPUBLISHED packages the sample builds on:

  CodeBrix.WebPlatform.Core.ApacheLicenseForever 1.0.333.404
  CodeBrix.WebPlatform.Backend.ApacheLicenseForever 1.0.333.404
  CodeBrix.WebPlatform.BackendMapper.ApacheLicenseForever 1.0.333.404
  CodeBrix.WebPlatform.FrontendBuilder.ApacheLicenseForever 1.0.333.404
  CodeBrix.WebPlatform.FrontendBuilder.LinuxX64.ApacheLicenseForever 1.0.333.404
  CodeBrix.WebPlatform.WebGpu.ApacheLicenseForever 1.0.333.1244
  CodeBrix.WebPlatform.WebGpu.Graphics.ApacheLicenseForever 1.0.333.1244

and the CodeBrix.WebPlatform.PlayTest.ApacheLicenseForever package (packed
from this repository). Everything else
comes from nuget.org. Only the Linux x64 host-tools package is in the feed: a
build on another machine needs that machine's FrontendBuilder.<Platform>
package at the same version.

After a library change, from the repository root:
  1. dotnet build src/CodeBrix.WebPlatform.PlayTest -c Release
     (GeneratePackageOnBuild writes a fresh date-stamped .nupkg into
     src/CodeBrix.WebPlatform.PlayTest/bin/Release/; delete older ones there
     first; `dotnet pack -o` fails with NU5026)
  2. Replace the PlayTest package in samples/ControlGallery/temp-packages/
     with it (remove the old one) and update SHA256SUMS.txt there
     (sha256sum *.nupkg > SHA256SUMS.txt).
  3. Set PlayTestPackageVersion in
     tests/ControlGallery.PlayTests/ControlGallery.PlayTests.csproj.
  4. Delete our package's NuGet cache entry,
     ~/.nuget/packages/codebrix.webplatform.playtest.apachelicenseforever,
     so a stale copy (a package packed again under the same version) is never
     used.

WHEN THE PACKAGES ARE PUBLISHED: set WebPlatformPackageVersion (backend and
build program) and WebGpuPackageVersion (build program) and
PlayTestPackageVersion to the published versions; delete nuget.config and
temp-packages/; clear the NuGet cache entries of the temporary versions; build
the frontend again (MaterializeAsync brings frontend/Cargo.lock in step; commit
it); run both test projects; remove this section.


THE PAGES
=========
Every page sets the browser's title to "<Page> - Control Gallery" and shows its
name as its one level-1 heading (test id page-heading) with a sentence on what
it demonstrates (page-description). Every page with actions writes what
happened into a STATUS LINE (role status, test id <page>-status, the newest
entry) and an EVENT LOG (a list, <page>-log, items <page>-log-entry); both
have fixed heights, so writing to them never moves the controls below.
Every control has a native element or an ARIA role, an accessible name and a
data-testid.

The layout: site-name ("Control Gallery"), header-user ("Not signed in" /
"Signed in as Alice Example"), the navigation (nav "Main", main-nav; links
nav-home, nav-locators, nav-actions, nav-forms, nav-input, nav-dialogs,
nav-files, nav-clipboard, nav-network, nav-state, nav-environment, nav-popups,
nav-canvas, nav-audio, nav-slow, nav-redirect; the current page's link is
bold) and the page (main, page-content). In LANDSCAPE the navigation is a
column beside the page; in PORTRAIT a row of links above it (Tailwind's
landscape: and portrait: variants, no code).

  /             Home: home-intro and the list "Pages" (a link per page with
                its summary, test ids home-nav-<page>).
  /locators     Locators: buttons "Save", "Save as", "save", "   Extra
                spaces   " (name "Extra spaces"), "X" (aria-label "Close
                panel"), the toggle "Bold" (aria-pressed); text "Hello,
                gallery", "Nested bold text", "Unique text 42"; four labels
                (for, wrapping, aria-label "Search query", aria-labelledby
                "City"); placeholder "Type a nickname"; the picture (alt
                "Gallery picture: a blue square with an orange circle",
                gallery-picture); title "A title attribute"; by-test-id; CSS
                #css-target-id / .css-target; three "Duplicate" buttons; the
                list "Products" of three cards (product-card, heading, price,
                "Add to cart", add-to-cart-<name>); four kinds of hidden
                element; disabled-button; readonly-input; headings h2 to h4;
                the list "Fruits"; the table "Scores"; an OPEN shadow root
                (made from Rust) with "Shadow button".
  /actions      Actions: "Click me", "Double-click me", "Right-click me",
                "Hover me" (tooltip, its accessible description), "Focus
                field"; ready after one second: "Enabled later", "Appeared
                later", "Moving target" (slides 240 px), "Covered button"
                (under an overlay); a counter; the region "Scrolling box"
                (button "Inner far button") and "Far down button" below a
                2400 px spacer. The timers start when the page is shown.
  /forms        Forms: the form "Order form" - full name (required: role
                alert message, aria-invalid, aria-errormessage), email,
                password, quantity (number), comments (multi-line), the
                checkboxes "Subscribe to the newsletter" and "Accept the
                terms" (with "Make indeterminate"), the radio group "Plan",
                the select "Country" (no se dk fi), the multiple select
                "Toppings", the slider "Volume", date, time, colour, editable
                notes (contenteditable, role textbox), Submit (posts to
                /api/forms/submit; form-result echoes every field), Reset; and
                the "Events field", which logs input, change, keydown and keyup
                with the key's chord ("Shift+ArrowLeft (ArrowLeft)").
  /input        Keyboard and pointer: the "Key area" (every key down and up,
                " repeat" for a repeated key, key-held); the "Pointer area"
                (pointerdown/up, click with its modifiers, dblclick,
                contextmenu, positions relative to the area; moves counted in
                pointer-moves and pointer-last-move); the "Touch area"; the
                "Wheel area"; the "Scrolling log box"; HTML5 drag and drop
                (Item A, Item B onto Zone 1, Zone 2); the "Pointer slider"
                dragged with pointer events or stepped with the arrow keys.
  /dialogs      Dialogs and menus: "Show alert" ("Hello from the Control
                Gallery"), "Show confirm" ("Do you agree?"), "Show prompt"
                ("What is your name?", default "Guest"); "Warn before leaving
                the page" (beforeunload); the modal dialog "About the gallery";
                the menu "Actions" (first item focused when it opens, arrow
                keys, Escape returns the focus to its button); the tabs
                "Gallery tabs" (click or arrow keys).
  /files        Files: "Single file" and "Several files" (each uploaded at
                once; chosen-* and uploaded-* show name, size and SHA-256);
                "Choose a file" opens a hidden input's chooser from code;
                downloads: "Download the attachment" (gallery-attachment.txt),
                "Download the report" (a download attribute:
                gallery-report.csv), "Download after a delay" (1.5 s).
  /clipboard    Clipboard: "Text to copy", "Copy", "Paste" (the asynchronous
                clipboard), "Source field" and "Scratch field" (keyboard copy
                and paste, their events logged).
  /network      Network: "Fetch fast JSON", "Post echo", "Call slow endpoint"
                (a chosen delay), "Call failing endpoint" (500), "Call missing
                endpoint" (404), "Call headers endpoint"; a WebSocket echo
                (connect, send, disconnect); the chat hub (SignalR): hub-state,
                chat-as, "Send to chat", chat-message items "#n author: text"
                - the author is the signed-in user or "guest", every open page
                sees every message; console lines at log, info, warning and
                error level; "Throw an uncaught error" (a page error; the page
                keeps working).
  /state        Sign-in and storage: the form "Sign in" (sign-in-message on a
                refusal), signed-in-as, "Sign out"; the radio group "Favourite
                colour" kept in localStorage (gallery.preference); "Set the
                page cookie" (gallery_page_cookie) and page-cookies (the
                HttpOnly session cookie gallery_session never shows).
  /environment  Environment: viewport-size, orientation, pixel-ratio,
                environment-changes, color-scheme and scheme-swatch (white or
                black), language, languages, time-zone, fixed-date (2026-03-15
                12:00 UTC in the browser's language and time zone), the
                permissions geolocation, notifications, clipboard-read, camera,
                user-agent. The whole site follows the colour scheme.
  /popups       Popups: "Open the target in a new tab" (target _blank) and
                "Open with window.open"; /popup-target says which opened it and
                whether it has an opener.
  /canvas       Canvas: WebGPU (the CodeBrix.WebPlatform.WebGpu packages) where
                the browser offers it - the canvas #webgpu-canvas publishes
                data-state "ready", data-frame-count, data-surface and
                data-adapter; otherwise webgpu-fallback (data-state
                "unavailable"). Beside it the same picture on a 2D canvas
                (canvas-2d, data-state "ready"), 320x180. Both canvases have
                role img and a label describing the picture (the WebGPU
                canvas gets role="img" from the page with its first frame:
                the WebGpu package's decorative canvas carries only the
                aria-label).
  /audio        Audio: plain browser Web Audio (no audio package): "Play tone"
                (440 Hz, quiet), "Stop", audio-state, tone-playing. Opened as
                /audio?autostart the tone starts without a click (where the
                browser allows sound without a gesture).
  /slow         Slow page: data and a picture the backend answers after 1.5 s;
                slow-done once both are in.
  /redirect     Redirecting: after 0.5 s the router REPLACES the address with
                /redirected.
  any other     Page not found.

The router keeps the query string a page was opened with in memory and drops
it from the address (so /popup-target?from=link shows as /popup-target).


THE BACKEND'S ADDRESSES
=======================
Every POST needs X-Requested-With: ControlGallery (the generated client sends
it). Error answers are the platform's application/problem+json body
({"title","status","code"}).

  GET  /api/network/fast | POST /api/network/echo | GET /api/network/slow?ms=N
  GET  /api/network/fail (500) | /api/network/missing (404) | /api/network/headers
  GET  /api/network/slow-picture.svg?ms=N
  POST /api/forms/submit       POST /api/files/upload
  GET  /api/files/attachment.txt | delayed.txt | report.csv
  POST /api/auth/sign-in | sign-out | refresh     GET /api/auth/session
  GET  /api/ws/echo            a plain WebSocket echo ([WireIgnore])
  /api/hubs/chat               the SignalR hub ChatHub: Send(text)
  GET  /api/test/state, POST /api/test/reset   the state hooks the Playwright
                               fixture uses ([WireIgnore]; the pages never call
                               them)


ASSETS
======
  frontend/assets/gallery-picture.svg (and the same SVG text in
  backend/ControlGallery.Api/GalleryPicture.cs): a blue square, an orange
  circle and a white triangle, no text; created for the repository's fixture
  application and copied from it. No other image, font or sound: the tone is
  generated by the browser, and text uses the browser's own sans-serif font
  (Tailwind's default stack), so screenshots of text differ between machines -
  the shared tests check screenshot sizes, never pixels; the PlayTest-only
  EvidenceTests measure the canvases' drawn picture (made by code, not an
  asset) and the home page's background statistically with PixelStats, with
  tolerances, never text pixels.


WHAT THE SAMPLE DOES NOT HAVE, AND WHY
======================================
  - No JavaScript of its own (the platform's rule): everything is Rust through
    web-sys and js-sys.
  - Inline style attributes are refused by the policy: the moving button's
    animation is a keyframe rule in frontend/tailwind.css; the slider's thumb
    is placed through the element's style object (CSSOM, allowed).
  - The upload goes through the generated client as JSON (base64 bytes): the
    platform maps no [FromForm] action.
  - The page title is set with codebrix_webplatform::browser::set_title, not
    Dioxus's document::Title (which runs a script the policy refuses).
  - The router module allows the unreachable_code lint: Dioxus 0.7.10's
    Routable derive generates an unreachable call for the catch-all route.
  - No touch test in the shared suite: tapping needs a touch-enabled context
    (HasTouch). The PlayTest contracts have HasTouch since the library's
    phase 4 (Chrome and Edge; Firefox cannot emulate a touch screen), so one
    could be added; adding a shared test means running BOTH projects again.
