# CodeBrix.WebPlatform.PlayTest Blueprints: Not yet covered by a sample

This file lists the topics that the ControlGallery application and its tests
do not demonstrate yet, so a reader looking for one of them knows the gap is
known rather than hidden in another file. It holds no recipes. Where the
repository's AGENT-README documents a topic, the item names its section; where
another blueprint file or the blueprints of another CodeBrix.WebPlatform
repository come close, the item names them.

This file is one of the CodeBrix.WebPlatform.PlayTest blueprints. The [index](BLUEPRINTS-Index.md)
lists every recipe across all of the blueprint files and explains the
conventions the code blocks follow.

## Related blueprints

- [BLUEPRINTS-PlayTest-SetupAndFixtures.md](BLUEPRINTS-PlayTest-SetupAndFixtures.md) - the in-process launch, the fixture, browsers per test and the run's switches that the sample does show
- [BLUEPRINTS-PlayTest-FormsKeyboardAndPointer.md](BLUEPRINTS-PlayTest-FormsKeyboardAndPointer.md) - the keyboard and mouse input the tests do show, held keys included
- [BLUEPRINTS-PlayTest-CanvasAudioAndEvidence.md](BLUEPRINTS-PlayTest-CanvasAudioAndEvidence.md) - the PixelStats checks, WebGPU, sound and evidence the tests do show
- [BLUEPRINTS-PlayTest-NetworkAndRealTime.md](BLUEPRINTS-PlayTest-NetworkAndRealTime.md) - the routes, requests and sockets the tests do show
- [BLUEPRINTS-PlayTest-DialogsFilesAndPopups.md](BLUEPRINTS-PlayTest-DialogsFilesAndPopups.md) - the uploads and downloads the tests do show

---

## Not yet covered by a sample

**Starting the application under test**

- Starting the backend as a program of its own with
  `PlayTestApplication.LaunchProcessAsync` - from its project with
  `PlayTestProcessStartInfo.ForProject`, or from a published folder - and
  how that program is stopped at the end of the run (the AGENT-README section
  LAUNCHING THE APPLICATION: PlayTestApplication documents it). The backend
  side of reading such a backend's state over HTTP is "Expose state and reset
  endpoints for a test that runs the backend in another process" in
  BLUEPRINTS-PlayTest-MakingPagesTestable.md.
- Testing a site that is already running, with
  `PlayTestApplication.AttachAsync(url)` (the AGENT-README section LAUNCHING
  THE APPLICATION: PlayTestApplication documents it).
- Driving a browser without the launch layer: `PlayTest.CreateAsync()`, with
  Chrome, Edge (`Channel = "msedge"`) or Firefox launched by the test and the
  base address, viewport and colour scheme set by hand (the AGENT-README
  section THE LOW-LEVEL ENTRY POINT: PlayTest.CreateAsync documents it).
- Replacing a backend service for the whole run - a fixed clock or a fake -
  with `PlayTestOptions.ConfigureServices` (the AGENT-README section
  LAUNCHING THE APPLICATION: PlayTestApplication documents it).
- Running the backend under test in the Development environment
  (`EnvironmentName`), on a fixed port (`Port`), or referenced through an
  extern alias when its namespaces clash with the test project's (the
  AGENT-README section LAUNCHING THE APPLICATION: PlayTestApplication
  documents it).
- Building the frontend from the fixture before the backend starts, with
  `PlayTestOptions.EnsureFrontendBuilt` (the AGENT-README section THE
  FRONTEND-BUILT RULE documents it). Building it beforehand with the build
  program is "Build the frontend before the tests run" in
  BLUEPRINTS-PlayTest-SetupAndFixtures.md.
- Waiting for backend state that a page's request is still writing, with
  `app.WaitForAsync(probe, predicate)` (the AGENT-README section READING
  APPLICATION STATE documents it).
- A test project with its own Microsoft.Testing.Platform entry point, and what
  PlayTest still offers under another test runner such as VSTest, MSTest or
  NUnit (the AGENT-README section THE TEST PROJECT documents it).

**Choosing browsers and run preferences**

- `[PlayTestBrowser]` on a test class, a base class or the whole assembly,
  where the nearest level that names browsers wins (the AGENT-README section
  CHOOSING BROWSERS PER TEST documents it).
- Finding out in a fixture which browser a case is for - the browser trait
  read in xUnit's `INotifyTestLifecycleAsync` - and asking
  `PlayTestBrowsers.IsInstalled` or `PlayTestBrowsers.Resolve` (the
  AGENT-README section CHOOSING BROWSERS PER TEST documents it).
- Setting a run's defaults in the test project file (`<CodeBrixPlayTestBrowser>`,
  `<CodeBrixPlayTestPreferredOrientation>`, `<CodeBrixPlayTestPreferredTheme>`,
  `<CodeBrixPlayTestAudible>`) or in code on `PlayTestOptions`, and reading
  the resolved set with the source of each value from `PlayTestRun.Preferences`
  (the AGENT-README section PREFERENCES: SWITCHES, ENVIRONMENT VARIABLES,
  PROJECT PROPERTIES documents it).
- Pointing PlayTest at a browser outside the standard install locations, or
  simulating a missing browser, with `CODEBRIX_PLAYTEST_CHROME_PATH` (and its
  Edge and Firefox twins) or `ExecutablePath` (the AGENT-README section
  BROWSERS: DISCOVERY AND ENVIRONMENT VARIABLES documents it).

**Touch and game-style input**

- Touch: a context made with `HasTouch = true`, `locator.TapAsync()` and
  `page.Touchscreen.TapAsync(x, y)`, on Chrome and Edge (the AGENT-README
  sections KEYBOARD, MOUSE, TOUCH and ACTIONS AND AUTO-WAITING document it).
  The page side is "Handle touch events on an element" in
  BLUEPRINTS-ControlsAndBrowserBehaviours.md.
- Game-style input on a canvas: a key held across a wait while the game's
  frame loop runs, a mouse button held while the pointer moves in steps, and
  the picture compared before and after (the AGENT-README sections KEYBOARD,
  MOUSE, TOUCH and PIXEL STATISTICS: PixelStats document it).

**Pictures, WebGPU and evidence**

- Comparing two captures of the same run: `Difference`, `DiffersFrom`,
  `DifferenceBounds`, and a difference inside one region (the AGENT-README
  section PIXEL STATISTICS: PixelStats documents it).
- Finding where drawn content is and what it looks like: `Bounds`,
  `Centroid`, `AverageColor`, `MeanLuminance`, `LuminanceVariance` and
  `MirrorSymmetry` (the AGENT-README section PIXEL STATISTICS: PixelStats
  documents it).
- An animated or interactive canvas under test - a picture that changes with
  time or input - rather than a still one (the AGENT-README sections READING
  APPLICATION STATE and PIXEL STATISTICS: PixelStats document the approach).
- Testing the WebGPU fallback on Chrome or Edge with a second application
  launched with `PlayTestWebGpu.Unavailable` (the AGENT-README section WEBGPU
  documents it). A `Pattern` recipe in the CodeBrix.WebPlatform repository's
  BLUEPRINTS-Testing-DocumentsCachesAndContent.md launches such an application.
- Screenshot options for moving or see-through content: frozen animations
  (`Animations = ScreenshotAnimations.Disabled`), `OmitBackground`, `Caret`
  and `Scale` (the AGENT-README section EVIDENCE: SCREENSHOTS, FAILURE
  ARTIFACTS, RECORDING documents it).
- Turning screenshot recording on from code (`PlayTestOptions.ScreenshotFolder`)
  and reading the run's `screenshot-index.json` (the AGENT-README section
  EVIDENCE: SCREENSHOTS, FAILURE ARTIFACTS, RECORDING documents it).
- A page that plays sound through the CodeBrix.WebPlatform.Audio add-in rather
  than plain Web Audio, observed from a test with `app.Audio` (the
  AGENT-README section SOUND documents it).

**Network, downloads and assertions**

- Routes matched by a regular expression or a predicate, a route that answers
  only a set number of times (`Times`), and routes taken away again
  (`UnrouteAsync`, `UnrouteAllAsync`, or disposing what `RouteAsync` returned)
  (the AGENT-README section NETWORK: OBSERVATION, INTERCEPTION, WEBSOCKETS,
  CONSOLE documents it).
- Navigating with a Referer (`PageGotoOptions.Referer`), and following a
  redirect through `IRequest.RedirectedFrom` and `RedirectedTo` (the
  AGENT-README section NETWORK: OBSERVATION, INTERCEPTION, WEBSOCKETS, CONSOLE
  documents it).
- A download the context refuses (`AcceptDownloads = false`), and one
  cancelled while it runs (`IDownload.CancelAsync`) (the AGENT-README section
  FILES AND DOWNLOADS documents it).
- An assertion that carries the test's own words (`Expect(locator, "the
  basket total")`), and a role query narrowed by accessible description
  (`GetByRole(..., new() { Description = ... })`) (the AGENT-README sections
  ASSERTIONS and LOCATORS document them).

**Prerendered pages**

- Checking that the application attaches to every prerendered page of a site
  rather than drawing it afresh, with `PrerenderCheck.ExpectAttachedAsync` and
  the build's list of prerendered pages, or the site's sitemap with
  `AllowNotPrerendered` (the AGENT-README section PRERENDERED PAGES:
  PrerenderCheck documents it, with a complete test). ControlGallery does not
  prerender its pages.

**Moving an existing test suite**

- Moving a whole existing browser-test project onto PlayTest: the project-file
  steps and the fixture that shrinks to one launch call (the AGENT-README
  section MOVING AN EXISTING TEST PROJECT ONTO THIS LIBRARY documents it).
  Keeping one test file compiling against both libraries is "Compile one test
  file against PlayTest and another browser-testing library" in
  BLUEPRINTS-PlayTest-SetupAndFixtures.md.

**The application under test**

- Uploading large files as multipart form data or as a stream: the platform
  maps no `[FromForm]` action, and the uploads here travel as base64 inside a
  JSON body ("Choose files and upload them as base64 inside a JSON body" in
  BLUEPRINTS-BackendAndBuild.md).
- A toast or another live region beyond the status line, tested as it
  appears and goes away; toasts themselves are in the CodeBrix.WebPlatform
  repository's blueprints, from its WorkSite sample.

**Outside what PlayTest does**

These are not part of the library, so a test reaches them by other means or
not at all (the AGENT-README section WHAT THIS PACKAGE DOES NOT DO lists
them):

- Frames and iframes, service workers and web workers: only a page's main
  frame is reached.
- Safari and WebKit.
- A controlled clock, geolocation, device presets, tracing, video recording
  and HAR files.
- Comparing screenshots with stored baselines; PixelStats measures the
  captures of the running test instead.
- Element and JavaScript handles, init scripts, exposed functions and
  `SetContentAsync`; locators and `EvaluateAsync` take their place.
