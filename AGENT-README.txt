================================================================================
AGENT-README: CodeBrix.WebPlatform.PlayTest
A Guide for AI Coding Agents - CONSUMING the
CodeBrix.WebPlatform.PlayTest.ApacheLicenseForever NuGet package
================================================================================


OVERVIEW
========
CodeBrix.WebPlatform.PlayTest is a .NET 10 (or later) library for user-level
tests of CodeBrix.WebPlatform web applications, written in C#. A test drives a
real INSTALLED browser (Google Chrome, Microsoft Edge or Mozilla Firefox) the
way a user would - pressing buttons, typing text, moving between pages - and
asserts on what the user would see. The browser is driven directly from .NET
over its own automation protocol (the Chromium protocol for Chrome and Edge,
WebDriver BiDi for Firefox): no Node.js, no separate driver program, and
nothing is ever downloaded.

What the package gives a test project:

    * The browser-driving API in the familiar shape of the well-known
      browser-testing API for .NET: IPage, ILocator, IBrowserContext,
      IBrowser, IBrowserType, the GetBy... locators, auto-waiting actions,
      the retrying Assertions.Expect, AriaRole, and the <Type><Method>Options
      classes, with the same type, member and parameter names. A test file
      written for that API compiles here after changing its using block
      (see MOVING AN EXISTING TEST PROJECT ONTO THIS LIBRARY).
    * The LAUNCH LAYER, PlayTestApplication: one call hosts the
      application's ASP.NET Core backend inside the test process on a real
      loopback port and hands out pages for it (or starts the backend as a
      program of its own, or attaches to a site already running).
    * The RUNNER SIDE for xUnit v3 on Microsoft.Testing.Platform:
      [PlayTestFact] / [PlayTestTheory] with [PlayTestBrowser] (one result
      row per browser), [PlayTestOrientation], command-line switches,
      environment variables and project properties for the run's
      preferences, automatic failure screenshots and screenshot recording.
    * Evidence and add-on support: page and element screenshots with a
      Stable option, PixelStats for statistical checks of rendered pixels,
      WebGPU launch control and information, audio-context observation, and
      game-style input (held keys, continuous pointer movement).
    * PrerenderCheck: opens every prerendered page of a site and fails the
      test when the application did not attach to one of them (see
      PRERENDERED PAGES: PrerenderCheck).

It is the web sibling of CodeBrix.Platform.PlayTest (the test package for
CodeBrix.Platform desktop applications): the attribute names, preference
names, environment variable names, the fixed viewport and the evidence
layout are the same on purpose, so one habit serves both.

How the page is read: the library asks the BROWSER (its accessibility tree,
element boxes, computed styles, hit tests) over the protocol and reasons in
C#. A small catalogue of named script functions of the library's own is
used only where a browser's protocol has no answer (mostly on Firefox); it
works under the application's strict Content-Security-Policy, and nothing is
added to or changed in the page.


INSTALLATION
============
PackageId:  CodeBrix.WebPlatform.PlayTest.ApacheLicenseForever
License:    Apache-2.0 (SPDX: Apache-2.0)
Assembly:   CodeBrix.WebPlatform.PlayTest
Namespace:  CodeBrix.WebPlatform.PlayTest

    dotnet add package CodeBrix.WebPlatform.PlayTest.ApacheLicenseForever

IMPORTANT: the NuGet package id is
CodeBrix.WebPlatform.PlayTest.ApacheLicenseForever (NOT
"CodeBrix.WebPlatform.PlayTest" - the suffix exists only to make the package
license obvious forever). The namespace is CodeBrix.WebPlatform.PlayTest.

Reference it from a TEST project only - never from an application, a
backend or a build program.

NuGet dependencies (arrive with the package; do not add them yourself):
    Microsoft.AspNetCore.Mvc.Testing   hosts the backend inside the test
                                       process; brings the ASP.NET Core
                                       shared framework
    CodeBrix.Imaging.ApacheLicenseForever
                                       decodes PNG screenshots for
                                       PixelStats

Requirements on the machine that runs the tests:
    - the .NET SDK (the test project targets net10.0 or later);
    - at least one supported browser INSTALLED: Google Chrome, Microsoft
      Edge or Mozilla Firefox, on Windows, Linux or macOS. Chrome is the
      default. The package ships no browser and never downloads one;
    - for a CodeBrix.WebPlatform application: its BUILT frontend (the
      application's own build program builds it; see THE FRONTEND-BUILT
      RULE). The Rust toolchain is needed only to build the frontend, as for
      any WebPlatform application.


KEY NAMESPACES / USINGS
=======================
    using CodeBrix.WebPlatform.PlayTest;    // EVERYTHING: the API, the
                                            // attributes, the launch layer,
                                            // PixelStats, the options

Every public type is in that one namespace (even the option classes,
enums and small data types), so one using line serves a test file. The
retrying assertions are a static class:

    using static CodeBrix.WebPlatform.PlayTest.Assertions;   // Expect(...)

or call Assertions.Expect(...) directly. Never write `global using`.


THE TEST PROJECT
================
A PlayTest project is an xUnit v3 test project on the Microsoft.Testing.Platform
runner:

    <Project Sdk="Microsoft.NET.Sdk">
      <PropertyGroup>
        <TargetFramework>net10.0</TargetFramework>
        <OutputType>Exe</OutputType>
        <IsPackable>false</IsPackable>
        <UseMicrosoftTestingPlatformRunner>true</UseMicrosoftTestingPlatformRunner>
      </PropertyGroup>
      <ItemGroup>
        <PackageReference Include="CodeBrix.WebPlatform.PlayTest.ApacheLicenseForever" Version="..." />
        <PackageReference Include="xunit.v3" Version="..." />
      </ItemGroup>
      <ItemGroup>
        <!-- the backend under test, for the in-process launch mode -->
        <ProjectReference Include="..\..\backend\MyApp.Api\MyApp.Api.csproj" />
      </ItemGroup>
    </Project>

  - An xUnit v3 test project is a program: OutputType Exe (set it, or
    reference Microsoft.NET.Test.Sdk, which sets it).
  - UseMicrosoftTestingPlatformRunner MUST be true: without it the test
    program runs with xUnit's own command line and the PlayTest switches
    (--browser, --headed, --screenshotfolder, ...) are not registered.
  - For `dotnet test`, the solution's global.json selects the runner:
        { "test": { "runner": "Microsoft.Testing.Platform" } }
  - Nothing else is added: the package compiles a small runner adapter into
    the test project (C# source from its buildTransitive folder; it binds to
    the project's own xUnit and test-platform versions). It builds clean
    with <Nullable>enable</Nullable> and TreatWarningsAsErrors.
  - A custom Microsoft.Testing.Platform entry point must call its generated
    AddSelfRegisteredExtensions(builder, args), or the switches are missing.
  - The in-process launch mode needs a ProjectReference to the backend and
    the backend's `public partial class Program` (WebPlatform backends
    declare it). No MSBuild of your own is needed for the content root: the
    package's dependency records the backend project's folder.
  - Another runner (VSTest, MSTest, NUnit): the API and PlayTestApplication
    work, environment variables and project properties work; there are no
    [PlayTestFact] cases per browser, no switches, no failure artifacts and
    no recording.


CHOOSING BROWSERS PER TEST
==========================
Use [PlayTestFact] / [PlayTestTheory] in place of [Fact] / [Theory], and
name the browsers with [PlayTestBrowser]:

    [PlayTestFact]
    [PlayTestBrowser(Browser.Chrome, Browser.Firefox)]                   // a missing browser FAILS
    public async Task Sign_in_works() { /* ... */ }

    [PlayTestFact]
    [PlayTestBrowser(Browser.Chrome)]                                    // Chrome required
    [PlayTestBrowser(Browser.Firefox, WhenMissing = MissingBrowser.Skip)] // Firefox optional
    public async Task Dashboard_loads() { /* ... */ }

    [PlayTestTheory]                                                     // rows x browsers
    [PlayTestBrowser(Browser.Chrome, Browser.Edge)]
    [InlineData("alice")]
    [InlineData("bob")]
    public async Task Each_user_sees_their_name(string user) { /* ... */ }

  - Browser: Chrome, Edge, Firefox. MissingBrowser: Fail (default), Skip.
  - [PlayTestFact] / [PlayTestTheory] accept everything [Fact] / [Theory]
    accept (Skip, Explicit, Timeout, DisplayName, ...).
  - EACH BROWSER IS ITS OWN TEST CASE: the display name ends in " [Firefox]"
    and the case carries the trait PlayTestBrowser=Firefox
    (PlayTestBrowsers.TraitName). Results show one row per browser (per row
    and browser for a theory).
  - [PlayTestBrowser] may sit on the method, the class (base classes count)
    or the assembly. The NEAREST level that has any wins, for the browser
    list and for WhenMissing; the attributes at that level merge, each
    browser keeping its own WhenMissing. Naming a browser twice at one
    level, or an attribute naming no browser, fails the case with a message
    naming where.
  - No attribute at any level: the test runs ONCE, on the project default
    browser (Chrome unless the run's Browser preference says otherwise).
  - A browser that is not installed: with MissingBrowser.Fail the case fails
    BEFORE any test code runs (no constructor, no InitializeAsync) with
        CodeBrix.WebPlatform.PlayTest.PlayTestException : This test requires Firefox, which was not found on this host.
    With MissingBrowser.Skip the case is reported skipped with the same
    text. The run-level MissingBrowser preference (--missing-browser
    skip|fail, CODEBRIX_PLAYTEST_MISSING_BROWSER,
    <CodeBrixPlayTestMissingBrowser>) forces one mode for every case.
  - A plain [Fact] / [Theory] carrying [PlayTestBrowser] ON ITS METHOD fails:
        <method> carries [PlayTestBrowser] but uses a plain xUnit [Fact], which does not run once per browser. Use [PlayTestFact] instead of [Fact] to run it once per browser.
    Class- and assembly-level [PlayTestBrowser] are ignored by plain tests,
    so ordinary unit tests can sit beside PlayTests.
  - Run one browser only:
        dotnet test --project MyApp.PlayTests --filter-trait "PlayTestBrowser=Firefox"
        dotnet MyApp.PlayTests.dll --filter-not-trait "PlayTestBrowser=Chrome"
  - The browser cases of one method share their test class and collection,
    so they run one after another.
  - The default browser, and so the case of an unattributed test, is fixed
    at DISCOVERY (an IDE that discovers once and runs later keeps it).

Which browser is this case for?
  - PlayTestRun.CurrentBrowser (Browser?) and PlayTestRun.CurrentOrientation
    (ScreenOrientation?) are set for every [PlayTestFact] / [PlayTestTheory]
    case BEFORE its class is constructed, so the constructor,
    InitializeAsync and the body all see them. They are null elsewhere (a
    plain [Fact], a fixture's start-up): use PlayTestRun.Preferences then.
  - PlayTestApplication.NewPageAsync / NewContextAsync / GetBrowserAsync
    follow the current case's browser by themselves, so a test body names
    no browser.
  - The trait: TestContext.Current.Test.Traits[PlayTestBrowsers.TraitName].
    A fixture implementing xUnit's INotifyTestLifecycleAsync reads it from
    the IXunitTest passed to OnTestStartingAsync.
  - PlayTestBrowsers.IsInstalled(Browser.Firefox) answers whether a browser
    is installed; PlayTestBrowsers.Resolve(method, testClass) gives the
    resolved browser list of a test.


ORIENTATION AND THEME
=====================
Every page has a FIXED viewport at device scale 1:

    Landscape (default)   1920 x 1080 CSS pixels
    Portrait              1080 x 1920 CSS pixels

screen.width / screen.height and the screen orientation follow it. The
colour scheme is the run's simulated OS theme (Light unless the run asks for
Dark).

    [PlayTestFact]
    [PlayTestOrientation(ScreenOrientation.Portrait)]
    public async Task Menu_fits_in_portrait() { /* ... */ }

  - [PlayTestOrientation] may sit on the method, the class (and bases) or
    the assembly; nearest wins. A theory row may carry its own orientation
    as a trait:
        [InlineData("wide", Traits = new[] { PlayTestOrientationAttribute.CaseTraitName, "Landscape" })]
  - Resolution order: the row trait, method, class, assembly, else the run's
    Orientation preference. Any code can resolve it with
    PlayTestOrientationAttribute.Resolve(method, testClass, caseOrientations).
  - Per context: BrowserNewContextOptions.ViewportSize and ColorScheme
    override the fixed values. During a test: page.SetViewportSizeAsync(1080,
    1920) turns or resizes one page; page.EmulateMediaAsync(new() {
    ColorScheme = ColorScheme.Dark }) switches one page's scheme
    (ColorScheme.Null returns it to its context's).
  - ColorScheme.NoPreference works on Chrome and Edge (pages then match the
    light scheme); on Firefox it fails with the Firefox message.
  - The scheme a page sees NEVER follows the desktop's own theme: every
    browser is launched with the simulated theme fixed to light (dark when
    the application's theme is dark), so a test gives the same answer on a
    light-themed and a dark-themed machine.


PREFERENCES: SWITCHES, ENVIRONMENT VARIABLES, PROJECT PROPERTIES
================================================================
Each preference is resolved ONCE, highest priority first:

    code (PlayTestOptions) > command-line switch > environment variable
    > MSBuild property in the test .csproj > default

Values are case-insensitive; an unset or empty environment variable falls
through; only the SELECTED value is parsed (an invalid value that is
overridden never fails); an invalid selected value fails naming its source.

  Browser (the project default browser, for tests with no [PlayTestBrowser])
      code     PlayTestOptions.Browser
      switch   --browser=chrome|edge|firefox
      env      CODEBRIX_PLAYTEST_BROWSER
      MSBuild  <CodeBrixPlayTestBrowser>Chrome|Edge|Firefox</...>
      default  Chrome
  Missing browser (forces one mode for every case)
      code     PlayTestOptions.MissingBrowser
      switch   --missing-browser=skip|fail
      env      CODEBRIX_PLAYTEST_MISSING_BROWSER
      MSBuild  <CodeBrixPlayTestMissingBrowser>Fail|Skip</...>
      default  per test (WhenMissing)
  Orientation
      code     PlayTestOptions.Orientation
      switch   --orientation=landscape|portrait
      env      CODEBRIX_PLAYTEST_ORIENTATION
      MSBuild  <CodeBrixPlayTestPreferredOrientation>Landscape|Portrait</...>
      default  Landscape
  Theme (the simulated OS theme: the pages' colour scheme)
      code     PlayTestOptions.Theme
      switch   --theme=light|dark
      env      CODEBRIX_PLAYTEST_THEME
      MSBuild  <CodeBrixPlayTestPreferredTheme>Light|Dark</...>
      default  Light
  Headed (show the real browser windows)
      code     PlayTestOptions.Headless
      switch   --headed (or --nonheadless) / --headless
      env      CODEBRIX_PLAYTEST_HEADED=1|0 (also true|false; anything else
               fails)
      default  headless
  Sound
      code     PlayTestOptions.Audible
      switch   --audible / --muted
      env      CODEBRIX_PLAYTEST_AUDIBLE=true|false (also 1|0)
      MSBuild  <CodeBrixPlayTestAudible>true|false</...>
      default  silent (the browser is muted)
  SlowMo (a pause before every PlayTest operation, in milliseconds)
      code     PlayTestOptions.SlowMo
      env      CODEBRIX_PLAYTEST_SLOWMO (a finite number >= 0, "." decimal)
      default  250 headed, 0 headless (follows the FINAL headed value)
  Screenshot recording
      code     PlayTestOptions.ScreenshotFolder
      switch   --screenshotfolder=<path>
      default  off

  - The orientation, theme, headed, audible and slow-motion environment
    variables and the project property names are the desktop
    CodeBrix.Platform.PlayTest package's own names, on purpose.
  - Switches work on the test program and through dotnet test:
        dotnet test --project MyApp.PlayTests --browser edge --theme dark
        dotnet MyApp.PlayTests.dll --headed --orientation portrait
    `--theme=dark` and `--theme dark` both work; they appear in --help. When
    running a whole solution, pass them only where every test project is a
    PlayTest project.
  - Invalid values: a bad switch is rejected before any test runs (for
    example "--browser must be chrome, edge or firefox; received
    'safari'."); a bad environment value fails every PlayTest case naming it
    ("CODEBRIX_PLAYTEST_THEME must be Light or Dark; received 'blue'."); a
    bad project property is a build error. --headed with --headless, or
    --audible with --muted, is rejected.
  - Project properties become assembly metadata of the TEST assembly (they
    need GenerateAssemblyInfo, the default). PlayTestOptions.
    ConfigurationAssembly chooses which assembly a launch reads them from.
  - The runner decides the browser cases at discovery, before any fixture
    runs, so for [PlayTestBrowser] defaults only the switch, environment and
    MSBuild levels apply. Code options apply to what a launch resolves:
    PlayTestOptions.ResolvePreferences(), ResolveOrientation(),
    ResolveTheme(), ResolveAudible(), PlayTestPreferences.Resolve(options).
  - PlayTestRun.Preferences is the run's resolved set; every value has a
    ...Source (PlayTestPreferenceSource: Code, CommandLine,
    EnvironmentVariable, ProjectProperty, Default).


LAUNCHING THE APPLICATION: PlayTestApplication
==============================================
PlayTestApplication (sealed, IAsyncDisposable) is the web application under
test: its backend plus the browsers that open it. Start ONE per test process
in a fixture, take a fresh page or context from it per test, dispose it at
the end of the run. Several applications may run in one process (each with
its own port and browsers); several browsers may run in parallel.

Three hosting modes (app.HostingMode, PlayTestHostingMode):

1. IN PROCESS (the normal mode):

    await using var app = await PlayTestApplication.LaunchAsync<MyApp.Api.Program>();
    var page = await app.NewPageAsync();
    await page.GotoAsync("/forms");                      // relative to app.BaseUrl
    var state = app.Services.GetRequiredService<MyAppState>();

  - The backend's own Program runs INSIDE the test process on a real
    loopback port (a free one unless PlayTestOptions.Port fixes it), through
    ASP.NET Core's test host with Kestrel. A browser reaches it like any
    site. The test project references the backend project.
  - app.Services is the backend's service provider: read or prepare backend
    state directly.
  - PlayTestOptions.ConfigureServices replaces services after the
    application's own registrations:
        new PlayTestOptions
        {
            ConfigureServices = services =>                // RemoveAll: using
            {                                              // Microsoft.Extensions.DependencyInjection.Extensions
                services.RemoveAll<IClock>();
                services.AddSingleton<IClock>(new FixedClock());
            },
        }
  - PlayTestOptions.ConfigureWebHost reaches the web host builder (settings,
    logging). The server and its address are PlayTest's.
  - THE ENVIRONMENT IS PRODUCTION by default
    (PlayTestOptions.DefaultEnvironmentName), unlike a bare
    WebApplicationFactory (Development): the test sees the strict
    Content-Security-Policy, headers and error bodies users get. Set
    PlayTestOptions.EnvironmentName = "Development" to change it.
  - If the test project's own namespaces clash with the backend's root
    namespace, reference the backend with Aliases="MyBackend" and use
    `extern alias MyBackend;` in the files that name its types.

2. A SEPARATE PROGRAM:

    await using var app = await PlayTestApplication.LaunchProcessAsync(
        PlayTestProcessStartInfo.ForProject("../../backend/MyApp.Api/MyApp.Api.csproj"));

    await using var app2 = await PlayTestApplication.LaunchProcessAsync(
        new PlayTestProcessStartInfo("dotnet", "MyApp.Api.dll")
        {
            WorkingDirectory = publishFolder,
            Url = "http://127.0.0.1:5251",
        });

  - Starts the backend on startInfo.Url, else on the loopback address at
    PlayTestOptions.Port, else on a free port; the program gets the address
    as ASPNETCORE_URLS and a final "--urls <address>" argument
    (PassUrlsArgument, default true), and ASPNETCORE_ENVIRONMENT from
    EnvironmentName (Production) unless startInfo.Environment sets it.
  - ForProject(path, configuration, noBuild) runs `dotnet run --project
    <path> --no-launch-profile`; arguments for the backend itself go at the
    end of startInfo.Arguments.
  - Waits until the address answers (any HTTP status) for StartTimeout
    (default PlayTestProcessStartInfo.DefaultStartTimeout, 2 minutes); a
    program that exits first or never answers fails with its exit code and
    last output lines. Refuses at once when something already listens there.
  - At disposal the program and every process it started are stopped: asked
    to stop first on Linux and macOS (SIGTERM), killed after a grace period;
    only processes it started.
  - app.Services is not available: read state over HTTP.

3. A SITE ALREADY RUNNING:

    await using var app = await PlayTestApplication.AttachAsync("http://127.0.0.1:5251/");

  - Starts and stops nothing; checks that the address answers. Port,
    environment, the frontend hook and the service options do not apply.

All three offer:
  BaseUrl                the application's address, ending in '/'; every
                         context it makes uses it as BaseURL, so
                         GotoAsync("/x") works
  NewPageAsync(BrowserNewPageOptions options = null)
  NewContextAsync(BrowserNewContextOptions options = null)
                         a FRESH context (own cookies and storage) of the
                         current case's browser with the application's
                         settings: BaseURL, the fixed viewport of the case's
                         orientation, the theme's colour scheme; options the
                         caller sets win. Contexts still open are closed at
                         disposal.
  GetBrowserAsync() / GetBrowserAsync(Browser)
                         the shared IBrowser of a kind; one per kind,
                         launched on first need, shared for the
                         application's life; launched again if closed
  WaitForAsync(probe, predicate, timeout = null, description = "application outcome")
                         polls a Func<T> or Func<Task<T>> probe until the
                         predicate holds (default 10 s,
                         PlayTestApplication.DefaultWaitTimeout); fails with
                         "Timed out after N ms waiting for <description>.
                         Last observed value: <value>"
  Services               (in process only) the backend's IServiceProvider
  HostingMode, EnvironmentName (null when attached)
  Headless, Audible, SlowMo, SystemTheme, Orientation, Browser (the default
  browser), BrowserKind (the browser in use now: the case's, else Browser),
  Preferences (the whole resolved set with sources)
  WebGpu, WebGpuOption, GetWebGpuAsync(Browser)   (see WEBGPU)
  Audio                                           (see SOUND)
  DisposeAsync()         closes its contexts, then its browsers, then stops
                         the backend it started; safe to call twice

The browsers it launches take their settings from the application's
resolved preferences (code options on PlayTestOptions win): headless unless
headed, SlowMo, muted unless audible, sound allowed to start without a user
gesture, the simulated theme, and WebGPU as asked (see WEBGPU).

THE FRONTEND-BUILT RULE
  A CodeBrix.WebPlatform backend serves the BUILT frontend from
  frontend-built/ in its content root (the backend project's folder) and
  reads it once at start. PlayTest NEVER builds the frontend. Before testing
  it checks that the folder holds an application (the frontend build's
  manifest codebrix-frontends.toml and an index.html) and otherwise fails
  with a PlayTestException naming the problem and the build program
  (build/<App>.BuildFrontend/). Build the frontend first, or let the fixture
  do it:

    new PlayTestOptions
    {
        // runs before the backend starts (in-process and separate-program modes)
        EnsureFrontendBuilt = () => RunProgramAsync("dotnet", "run --project ../../build/MyApp.BuildFrontend -- build"),
    }

  (RunProgramAsync is the fixture's own small process runner; PlayTest does
  not depend on the frontend builder.) Separate program: the folder checked
  is startInfo.ContentRoot, else its WorkingDirectory;
  startInfo.CheckFrontendBuilt = false skips the check. Attached sites are
  not checked. After a frontend build, restart the backend (a new launch).

PlayTestOptions members of the launch layer: Port (int?), EnvironmentName,
EnsureFrontendBuilt (Func<Task>), ConfigureServices
(Action<IServiceCollection>), ConfigureWebHost (Action<IWebHostBuilder>),
WebGpu (PlayTestWebGpu?), plus the preference members above. PlayTestOptions
has a copy constructor, PlayTestOptions(PlayTestOptions clone).
PlayTestProcessStartInfo: FileName, Arguments, WorkingDirectory,
Environment, Url, PassUrlsArgument, ContentRoot, CheckFrontendBuilt,
StartTimeout, ForProject(...).


THE LOW-LEVEL ENTRY POINT: PlayTest.CreateAsync
===============================================
For a site that is not started by PlayTestApplication, or for full control:

    using var playTest = await PlayTest.CreateAsync();
    await using var chrome = await playTest.Chromium.LaunchAsync();                                // Google Chrome
    await using var edge = await playTest.Chromium.LaunchAsync(new() { Channel = "msedge" });      // Microsoft Edge
    await using var firefox = await playTest.Firefox.LaunchAsync();                                // Mozilla Firefox
    var page = await chrome.NewPageAsync(new() { BaseURL = "http://127.0.0.1:5251" });

  - IPlayTest: Chromium, Firefox (no WebKit), Selectors, and the indexer
    playTest["chromium"] / playTest["firefox"] (BrowserType.Chromium /
    BrowserType.Firefox). Dispose() closes every browser it launched.
  - Channels: "chrome" (the default) and "msedge"; any other channel fails
    with a message naming the two.
  - BrowserTypeLaunchOptions: Channel, ExecutablePath, Headless, SlowMo,
    Timeout (default 180 s). Unset values come from the run's preferences
    (headless unless headed; SlowMo; muted unless audible). There are no
    extra command-line arguments for the browser.
  - This path does not set WebGPU switches (see WEBGPU) and has no
    application settings: pass BaseURL, ViewportSize and ColorScheme
    yourself if the fixed defaults do not suit.
  - A browser that is not installed fails LaunchAsync with a
    PlayTestException starting "<Browser> was not found on this host." and
    listing every place looked at. ExecutablePath, or the environment
    variable CODEBRIX_PLAYTEST_CHROME_PATH / _EDGE_PATH / _FIREFOX_PATH,
    overrides discovery; a path to a file that does not exist means "not
    installed" (no fallback to discovery).


THE OBJECT MODEL
================
Browser, context, page
  - browser.NewContextAsync(options): an isolated context with its own
    cookies, storage, permissions and downloads (a browser context on Chrome
    and Edge, a user context on Firefox). browser.NewPageAsync(options)
    makes a context for one page; closing that page closes its context, and
    that context refuses a second page (use NewContextAsync).
  - Two contexts in one test are two independent users.
  - Closing a page, context or browser twice is harmless. Any operation on
    a closed one fails with PlayTestException "Target page, context or
    browser has been closed" (or the Reason given to CloseAsync).
  - Events: IBrowser.Disconnected; IBrowserContext.Page, Close, Console,
    Dialog, Request, Response, ...; IPage.Load, DOMContentLoaded, Close,
    Popup, Dialog, Download, FileChooser, Console, PageError, Request,
    Response, RequestFinished, RequestFailed, WebSocket. Handlers run on
    PlayTest's own event queue, in the order the browser reported them;
    never block in one.
  - Only the main frame of a page is reachable (no frames in this version).

Navigation
  - GotoAsync(url, new() { WaitUntil = WaitUntilState.Load }): Load
    (default), DOMContentLoaded, NetworkIdle (500 ms without a request),
    Commit. Returns the main document's IResponse (Status, StatusText, Ok,
    Url, headers, body). An HTTP error status (404, 500) is a COMPLETED
    navigation: the response is returned, nothing is thrown. An address that
    cannot be reached throws. A relative URL is resolved against BaseURL.
    PageGotoOptions.Referer sets the Referer header.
  - ReloadAsync, GoBackAsync, GoForwardAsync return the response, or null
    when there is no such history entry or the move stayed in the document.
  - WaitForURLAsync(glob | Regex | Func<string, bool>): glob rules: "*" (no
    "/"), "**" (anything), "{a,b}", "\" escapes; "?" is a literal; relative
    globs use BaseURL.
  - WaitForLoadStateAsync(state) returns at once if the state was reached.
  - A WebPlatform frontend renders AFTER the load event (WebAssembly):
    wait for what the user sees - the retrying assertions and the
    auto-waiting locators - not for load states.

Time limits
  - Actions and navigation: 30 s by default; context.SetDefaultTimeout /
    SetDefaultNavigationTimeout, page.SetDefaultTimeout /
    SetDefaultNavigationTimeout (the page wins; the navigation limit wins
    for navigation), or the call's Timeout option. 0 means no limit.
  - Assertions: 5 s (Assertions.SetDefaultExpectTimeout, or the call's
    Timeout).
  - Expiry throws System.TimeoutException "Timeout 30000ms exceeded." with
    what was waited for and a CALL LOG of the operation's steps and what the
    page did meanwhile (navigation, console, network).

EvaluateAsync (the test author's own script)
  - page.EvaluateAsync<T>(expression, arg) / EvaluateAsync(expression, arg)
    (JsonElement?) and locator.EvaluateAsync / EvaluateAllAsync. A plain
    expression is evaluated; a text that evaluates to a function (arrow,
    function, async) is called with the one optional argument (serialised
    with System.Text.Json). Promises are awaited. It works under the
    application's strict Content-Security-Policy.
  - Results convert to T through System.Text.Json (property names
    case-insensitive): numbers, strings, booleans, arrays, lists,
    dictionaries, classes, JsonElement; NaN and infinities to double;
    undefined and null to default; dates as ISO text; values JSON cannot
    hold (elements, functions) as {}.
  - A thrown error or rejected promise surfaces as PlayTestException with
    the page's message ("Error: ...").
  - Use arrow functions: a non-arrow `function () { return this; }` sees a
    different `this` on Chrome and Edge (the function) than on Firefox
    (undefined).


LOCATORS
========
    page.GetByRole(AriaRole.Button, new() { Name = "Save" })
    page.GetByText("Welcome back")            page.GetByLabel("Email")
    page.GetByPlaceholder("Search")           page.GetByAltText("Logo")
    page.GetByTitle("Close")                  page.GetByTestId("save-button")
    page.Locator("css selector")              locator.Locator(otherLocator)

  - The same GetBy... methods exist on ILocator for chaining. Refine with
    Filter(new() { HasText / HasTextRegex / HasNotText / Has / HasNot /
    Visible }), First, Last, Nth(i) (negative counts from the end), And,
    Or, Describe("what it is") (the text shown in messages), Visible.
  - LAZY: a locator is resolved again on every use; nothing is held.
  - STRICT: an action or read meant for ONE element fails AT ONCE (not after
    the time limit) when several match, with "strict mode violation:
    <locator> matches N elements" and the matches listed. Pick one with
    First / Last / Nth, or narrow the locator. CountAsync, AllAsync,
    AllInnerTextsAsync, AllTextContentsAsync and EvaluateAllAsync work on
    all matches.
  - Matching: names and texts match a case-insensitive SUBSTRING with
    whitespace collapsed, unless Exact = true (the whole text, case
    included). Regular expressions (NameRegex, HasTextRegex, ...) are
    .NET's. GetByTestId is exact; the attribute is data-testid unless
    playTest.Selectors.SetTestIdAttribute("data-test") changes it (for
    locators created afterwards). GetByLabel also matches aria-label and
    aria-labelledby.
  - Role queries leave hidden elements out unless IncludeHidden = true;
    the role options Checked, Disabled, Expanded, Level, Pressed, Selected,
    Description narrow the match. Accessible names, descriptions and roles
    are the BROWSER's own.
  - SELECTOR STRINGS ARE CSS ONLY (a "css=" prefix is accepted): "text=",
    "xpath=", ">>" and CSS extensions such as ":has-text()" or ":visible"
    fail with a message - use the GetBy... locators, Filter and chaining.
    A CSS selector matches in the document and inside each open shadow
    root, but one selector cannot span a shadow boundary ("#host button"
    does not reach the host's shadow tree); chaining does:
    page.Locator("#host").Locator("button") reaches into the host's. The
    GetBy... locators also find elements inside open shadow roots. Closed
    shadow roots are never reached.
  - The page's selector shortcuts (page.ClickAsync("css"), FillAsync,
    TextContentAsync, ...) take the FIRST match unless the call's Strict =
    true or the context's StrictSelectors = true. Prefer locators.
  - Reads: TextContentAsync, InnerTextAsync, InnerHTMLAsync,
    InputValueAsync, GetAttributeAsync, IsVisibleAsync, IsHiddenAsync,
    IsEnabledAsync, IsDisabledAsync, IsCheckedAsync, IsEditableAsync,
    BoundingBoxAsync, CountAsync. WaitForAsync(new() { State =
    WaitForSelectorState.Visible }) waits for a state.
  - VERY LONG TEXTS: Chrome and Edge hand out at most the first 10,000
    characters of ONE run of text (a DOM text node; a character outside the
    first Unicode plane, such as an emoji or a cuneiform sign, counts as
    two) and put an ellipsis in place of the rest. TextContentAsync,
    GetByText, HasText and the text assertions work on that; Firefox gives
    them the whole text. InnerTextAsync, InnerHTMLAsync and the assertions
    with UseInnerText = true read the whole text on every browser.
  - HALF A CHARACTER (one unit of a surrogate pair: where a long text was cut,
    or in a page's own broken string) reads as U+FFFD, the replacement
    character, in every text the library returns: element texts, attributes,
    EvaluateAsync results, console messages and page errors.


ACTIONS AND AUTO-WAITING
========================
    await page.GetByRole(AriaRole.Button, new() { Name = "Save" }).ClickAsync();
    await page.GetByLabel("Email").FillAsync("alice@example.com");
    await page.GetByLabel("Remember me").CheckAsync();
    await page.GetByLabel("Colour").SelectOptionAsync("blue");
    await page.GetByTestId("item-3").DragToAsync(page.GetByTestId("bin"));

Every action WAITS (the action time limit) until its element is attached,
visible, enabled where it matters, STABLE (not moving) and actually receives
the hit test at the action point (nothing covers it), scrolls it into view
(also inside scrolling boxes), and then sends REAL input through the
browser's input pipeline. A time limit throws System.TimeoutException whose
call log says why it waited ("element is not enabled", "<div ...> intercepts
pointer events", "element is outside of the viewport"). Force = true skips
the checks; Trial = true checks without acting; Scroll = ScrollMode.None never
scrolls.

BEFORE ANY LOCATOR LOOKS AT A PAGE (every read, action and assertion), the
library also waits, at no cost to the test author:
  - for the document's FIRST PAINT on Chrome and Edge (up to about a
    second after the document was committed): before it the browser may not
    have laid the page out at all, elements have no boxes and input does
    not reach them;
  - while a STYLESHEET of the current document is still loading, and a short
    settling time after the last one finished (bounded to a couple of
    seconds per call), on every browser: a WebPlatform frontend adds its
    stylesheet as it first renders, and a box read before it is applied is a
    box the page no longer has a moment later.
So BoundingBoxAsync() right after GotoAsync gives the laid-out box, and a raw
mouse click at its centre lands. Nothing to add to a test.

  - ClickAsync / DblClickAsync (Button, ClickCount, Delay, Modifiers,
    Position), HoverAsync, FocusAsync, TapAsync, ScrollIntoViewIfNeededAsync.
  - FillAsync replaces the text: it focuses the field, selects its text with
    the platform's select-all chord as real keys (Control+A, Meta+A on
    macOS) and inserts the new text; a page logging key events sees those
    keys. Date, time, month, week, local date-time, colour and range inputs
    are set directly ("Malformed value" when the input refuses the value).
    ClearAsync is FillAsync(""). Checkboxes, radios, file and button inputs
    cannot be filled.
  - PressAsync("Enter"), PressSequentiallyAsync("text", new() { Delay = 50 })
    focus first.
  - CheckAsync / UncheckAsync / SetCheckedAsync click only when needed and
    fail when the click did not change the state ("Clicking the checkbox did
    not change its state", for example unchecking a radio button). A label,
    or an element inside one, acts for its control.
  - SelectOptionAsync("x") matches an option's value or label;
    SelectOptionValue { Value, Label, Index } matches exactly; arrays choose
    several options of a multiple list; the chosen values are returned.
  - DragToAsync / page.DragAndDropAsync(source, target): press on the
    source, move to the target (Steps), release. HTML5 drag and drop
    (draggable elements and drop zones) works on Chrome and Edge;
    pointer-event drags (sliders, canvases) work on every browser.
  - TapAsync needs a context made with HasTouch = true.


KEYBOARD, MOUSE, TOUCH (and game-style input)
=============================================
    await page.Keyboard.PressAsync("Control+Shift+K");
    await page.Keyboard.DownAsync("ArrowLeft");       // held key (game input)
    await page.WaitForTimeoutAsync(500);
    await page.Keyboard.UpAsync("ArrowLeft");
    await page.Keyboard.TypeAsync("hello", new() { Delay = 30 });
    await page.Keyboard.InsertTextAsync("text without key events");
    await page.Mouse.MoveAsync(400, 300, new() { Steps = 20 });   // continuous movement
    await page.Mouse.DownAsync();
    await page.Mouse.MoveAsync(600, 300, new() { Steps = 20 });
    await page.Mouse.UpAsync();
    await page.Mouse.WheelAsync(0, 400);
    await page.Mouse.ClickAsync(10, 10, new() { Button = MouseButton.Right });

  - Keys are named as in the familiar API: "a", "KeyA", "Enter",
    "ArrowLeft", "F5", chords "Control+Shift+a", "Shift++". "ControlOrMeta"
    is Meta on macOS and Control elsewhere. US keyboard layout; a character
    the layout lacks is inserted as text. No text is typed while a modifier
    other than Shift is held.
  - A second DownAsync of a held key is reported as a repeat (repeat =
    true); a held key is not repeated over time by the browser.
  - Keys and buttons still held when a context closes are released, so none
    leak into the next test.
  - With Shift held, name keys by CODE ("KeyD") for the same result on every
    browser: Chrome and Edge report a key named by its value ("d") as "d",
    Firefox as "D".
  - Mouse coordinates are viewport CSS pixels; raw mouse moves never scroll
    the page (locator actions do).
  - page.Touchscreen.TapAsync(x, y) and locator.TapAsync() need a HasTouch
    context (Chrome and Edge: one emulated touch point).


ASSERTIONS
==========
    using static CodeBrix.WebPlatform.PlayTest.Assertions;

    await Expect(page.GetByTestId("status")).ToHaveTextAsync("Saved");
    await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Save" })).ToBeEnabledAsync();
    await Expect(page.GetByRole(AriaRole.Listitem)).ToHaveCountAsync(3);
    await Expect(page).ToHaveURLAsync(new Regex("/orders/\\d+$"));
    await Expect(page).ToHaveTitleAsync("Orders");
    await Expect(page.GetByText("Loading")).Not.ToBeVisibleAsync();
    await Expect(page.GetByTestId("total"), "the basket total").ToContainTextAsync("12.50");

  - Every assertion RETRIES until it holds or its time limit (5 s by
    default) runs out, then throws PlayTestAssertionException: the author's
    message (Expect(x, message)), what was expected, the locator, what was
    last seen, the time limit and the call log.
  - Locator assertions: ToBeAttachedAsync, ToBeCheckedAsync,
    ToBeDisabledAsync, ToBeEditableAsync, ToBeEmptyAsync, ToBeEnabledAsync,
    ToBeFocusedAsync, ToBeHiddenAsync, ToBeInViewportAsync,
    ToBeVisibleAsync, ToContainClassAsync, ToContainTextAsync,
    ToHaveAccessibleDescriptionAsync, ToHaveAccessibleErrorMessageAsync,
    ToHaveAccessibleNameAsync, ToHaveAttributeAsync, ToHaveClassAsync,
    ToHaveCountAsync, ToHaveCSSAsync, ToHaveIdAsync, ToHaveJSPropertyAsync,
    ToHaveRoleAsync, ToHaveTextAsync, ToHaveValueAsync, ToHaveValuesAsync,
    and Not. Page assertions: ToHaveTitleAsync, ToHaveURLAsync, and Not.
  - ToHaveURLAsync(string) expects that exact address (a relative one is
    resolved against BaseURL); pass a Regex for a pattern. ToHaveTitleAsync
    takes a string or a Regex.
  - A missing element fails an assertion, also with Not, except the
    presence and visibility assertions (ToBeHiddenAsync,
    Not.ToBeVisibleAsync, ToBeAttachedAsync(new() { Attached = false }),
    Not.ToBeInViewportAsync), which decide by themselves.
  - Several matching elements fail a single-element assertion AT ONCE
    (strict mode, PlayTestException); ToHaveCountAsync and the list forms of
    ToHaveTextAsync, ToContainTextAsync (an ordered subsequence),
    ToHaveClassAsync and ToContainClassAsync (one entry per element) work on
    all matches.
  - Texts are compared with whitespace collapsed; IgnoreCase and
    UseInnerText (rendered text) are available. Regular expressions are
    .NET's.
  - Assert values with your value-assertion library (for example
    SilverAssertions' Should()); assert UI state with the retrying Expect.


CONTEXTS, POPUPS AND SAVED STATE
================================
Popups and new pages
  - Pages the BROWSER opens (a target="_blank" link, window.open, a click
    with a modifier) arrive as pages of the context (context.Page,
    context.WaitForPageAsync / RunAndWaitForPageAsync) and, on the opener,
    as popups (page.Popup, WaitForPopupAsync / RunAndWaitForPopupAsync).
    Start the wait BEFORE the action - the RunAndWait form does that:

        var popup = await page.RunAndWaitForPopupAsync(
            () => page.GetByRole(AriaRole.Link, new() { Name = "Help" }).ClickAsync());
        await Expect(popup).ToHaveTitleAsync("Help");

  - A waiter takes the first page its Predicate accepts, fails after Timeout
    ("Timeout <n>ms exceeded. Waiting for event "popup"."), and fails at once
    when its page or context closes.
  - A popup starts with its context's settings (viewport, colour scheme,
    locale, time zone, touch) and time limits, before its first script runs.
  - popup.OpenerAsync() returns the opening page (the same IPage object),
    also for a target="_blank" link (noopener), or null.
  - context.Pages lists the open pages in the order they opened.
  - page.BringToFrontAsync() makes the page the active one.
  - page.CloseAsync(new() { RunBeforeUnload = true }) closes as a user does:
    the beforeunload handler runs; the call returns without waiting for the
    page to close (listen for page.Close).

Cookies
  - context.CookiesAsync(), CookiesAsync(url), CookiesAsync(urls) (the
    cookies a request to one of them would carry; HttpOnly included).
  - context.AddCookiesAsync(cookies): each Cookie needs Url, or Domain and
    Path; Expires is Unix seconds (-1 or absent: a session cookie).
  - context.ClearCookiesAsync(), with filters Name / NameRegex, Domain /
    DomainRegex, Path / PathRegex.
  - A cookie set without SameSite reads back as Lax on Chrome and Edge and as
    None on Firefox (each browser's own default).

Saved sign-in state
  - await context.StorageStateAsync(new() { Path = "alice.json" }) returns
    (and writes) the cookies and the localStorage of every origin the
    context's pages have shown:
        {"cookies":[...],"origins":[{"origin":"...","localStorage":[{"name":"...","value":"..."}]}]}
    The familiar format: a state saved by either library loads in the other.
  - Start a NEW context signed in:
        var context = await browser.NewContextAsync(new() { StorageStatePath = "alice.json" });
        var context2 = await app.NewContextAsync(new() { StorageState = json });
    The cookies and each origin's localStorage are in place before the first
    page opens. context.SetStorageStateAsync(path) replaces an existing
    context's cookies and localStorage.
  - An origin no page shows is reached through a short-lived hidden tab of
    the context that shows an empty document served by PlayTest (none of the
    site's code runs); it is never one of context.Pages.


DIALOGS
=======
    page.Dialog += async (_, dialog) =>
    {
        // dialog.Type: "alert", "confirm", "prompt", "beforeunload"
        await dialog.AcceptAsync(dialog.Type == "prompt" ? "Alice" : null);
    };

  - context.Dialog and page.Dialog (context handlers first); IDialog.Type,
    Message, DefaultValue, Page, AcceptAsync(promptText), DismissAsync();
    DialogClosed after the answer. Answer each dialog exactly once ("Cannot
    accept dialog which is already handled!").
  - WITH a handler attached, the handler MUST answer: until it does the page
    is frozen and the action that opened the dialog does not finish; it times
    out and its call log says a dialog was waiting.
  - WITHOUT any handler PlayTest answers at once: alert, confirm and prompt
    are DISMISSED (confirm gives false, prompt gives null); beforeunload is
    ACCEPTED, so a page can always be left or closed.
  - The behaviour is the same on every browser.


FILES AND DOWNLOADS
===================
Uploads
  - locator.SetInputFilesAsync(path | paths | FilePayload | payloads), and
    page.SetInputFilesAsync(selector, ...). The element (or a label's
    control) must be an input type="file"; it may be hidden. An empty list
    clears the input. The browser fires input and change.
        await page.GetByLabel("Attachment").SetInputFilesAsync(new FilePayload
        {
            Name = "notes.txt",
            MimeType = "text/plain",
            Buffer = System.Text.Encoding.UTF8.GetBytes("hello"),
        });
  - A FilePayload is written to a temporary folder of the context and set
    from there: the page sees its name and bytes; its File.type follows the
    name's EXTENSION (MimeType is not used) and lastModified is the time it
    was written.
  - Errors: "Node is not an HTMLInputElement", "Not an input[type=file]
    element", "Non-multiple file input can only accept single file", "The
    file to set does not exist: <path>".
  - File choosers: page.FileChooser, WaitForFileChooserAsync /
    RunAndWaitForFileChooserAsync; IFileChooser.IsMultiple, Page,
    SetFilesAsync(...). While a FileChooser handler or waiter exists, the
    browser's own file dialog is replaced by the event.

Downloads
    var download = await page.RunAndWaitForDownloadAsync(
        () => page.GetByRole(AriaRole.Link, new() { Name = "Export" }).ClickAsync());
    await download.SaveAsAsync(Path.Combine(folder, download.SuggestedFilename));

  - IDownload: Url, SuggestedFilename, Page, PathAsync(), SaveAsAsync(path),
    CreateReadStreamAsync(), FailureAsync() (null when complete),
    DeleteAsync(), CancelAsync(); each waits until the download ended.
  - Downloads are accepted by default; the context's downloads folder and
    its files are removed when the context closes: SaveAsAsync what you keep.
  - AcceptDownloads = false: the download is still reported; its file
    members fail with "Pass { acceptDownloads: true } when you are creating
    your browser context."
  - Cancelling a download that has ended does nothing on every browser.


CLIPBOARD, LOCALE, TIME ZONE, PERMISSIONS
=========================================
  - BrowserNewContextOptions.Locale ("de-DE": navigator.language, Intl
    formatting, Accept-Language) and TimezoneId ("Europe/Berlin"), for the
    whole context and its popups. An unknown time zone fails at
    NewContextAsync: "Invalid timezone ID: <id>".
  - context.GrantPermissionsAsync(new[] { "geolocation", "notifications" },
    new() { Origin = app.BaseUrl }) (the origin is optional),
    ClearPermissionsAsync(), BrowserNewContextOptions.Permissions. Names:
    geolocation, notifications, camera, microphone, midi, midi-sysex,
    background-sync, ambient-light-sensor, accelerometer, gyroscope,
    magnetometer, clipboard-read, clipboard-write, payment-handler,
    storage-access, local-fonts, local-network-access, screen-wake-lock,
    persistent-storage, push; any other fails ("Unknown permission:
    <name>"). After ClearPermissionsAsync the page sees "prompt" again
    (reload it). Firefox applies a grant per origin (a grant for every
    origin reaches each origin as pages navigate) and has no clipboard
    permissions (it needs none).
  - THE CLIPBOARD has no API of its own (as in the familiar API): grant
    "clipboard-read" and "clipboard-write" (needed on Chrome and Edge,
    harmless on Firefox), then use the page or the keyboard:
        await context.GrantPermissionsAsync(new[] { "clipboard-read", "clipboard-write" });
        await page.Keyboard.PressAsync("ControlOrMeta+c");
        var text = await page.EvaluateAsync<string>("navigator.clipboard.readText()");
    A browser has ONE clipboard for all its contexts: do not run clipboard
    tests in parallel on one browser.


NETWORK: OBSERVATION, INTERCEPTION, WEBSOCKETS, CONSOLE
=======================================================
Observing requests and responses
    var response = await page.RunAndWaitForResponseAsync(
        () => page.GetByRole(AriaRole.Button, new() { Name = "Save" }).ClickAsync(),
        "**/api/items");
    response.Status.Should().Be(201);
    var item = await response.JsonAsync<Item>();

  - Events on the page and the context: Request, Response, RequestFinished,
    RequestFailed (the context's event first, then the page's). Waits:
    WaitForRequestAsync / WaitForResponseAsync (glob resolved against
    BaseURL, Regex, or a predicate), WaitForRequestFinishedAsync, and the
    RunAndWaitFor... forms, which start waiting BEFORE the action - prefer
    them. A time limit: "Timeout <n>ms exceeded. Waiting for event
    "response"."
  - IRequest: Url, Method, Headers, AllHeadersAsync() (as finally sent,
    with host and cookies), HeaderValueAsync, PostData, PostDataBuffer,
    PostDataJSON(), ResourceType ("document", "fetch", "xhr", "script",
    "stylesheet", "image", "font", ...), IsNavigationRequest,
    RedirectedFrom / RedirectedTo, Failure, ResponseAsync().
  - IResponse: Status, StatusText, Ok (200-299), Url, Headers,
    AllHeadersAsync, HeaderValueAsync, HeaderValuesAsync, BodyAsync,
    TextAsync, JsonAsync, JsonAsync<T> (they wait until the request
    finished), FinishedAsync(), Request. A redirect's response has no body
    ("Response body is unavailable for redirect responses").
  - An HTTP error status is a RESPONSE, not a failed request: RequestFailed
    is for network errors and aborts.
  - GotoAsync, ReloadAsync, GoBackAsync, GoForwardAsync return the same
    IResponse object the Response event reported.
  - page.RequestsAsync() gives the page's latest 100 requests, oldest first.

Interception (routes)
    await page.RouteAsync("**/api/items", route => route.FulfillAsync(new()
    {
        Status = 200,
        Json = new[] { new { id = 1, name = "Stubbed" } },
    }));
    await page.RouteAsync("**/api/slow", async route =>
    {
        await Task.Delay(2000);                  // delay a response
        await route.ContinueAsync();
    });
    await page.RouteAsync(new Regex("\\.png$"), route => route.AbortAsync());

  - page.RouteAsync(url, handler, new() { Times = n }) and
    context.RouteAsync(...): url is a glob, a Regex or a Func<string, bool>;
    the handler is Action<IRoute> or Func<IRoute, Task>. The handler MUST
    answer each request once: FulfillAsync, AbortAsync(errorCode),
    ContinueAsync, or FallbackAsync (the next route). A second answer throws
    "Route is already handled!".
  - Order: the page's routes (newest first), then the context's; when every
    matching route fell back, the request goes to the network with the
    changes the routes passed on.
  - FulfillAsync: Status (200), Json (serialised, application/json) or one
    of Body, BodyBytes, Path (content type from the extension), ContentType,
    Headers.
  - AbortAsync: the RequestAbortErrorCode names ("failed" by default); any
    other code throws "Unknown error code: <code>".
  - ContinueAsync / FallbackAsync: Url, Method, Headers (REPLACES all
    headers: copy route.Request.Headers and add to it), PostData.
  - Remove routes with UnrouteAsync(url[, handler]), by disposing the
    IAsyncDisposable RouteAsync returned, or UnrouteAllAsync(new() {
    Behavior = UnrouteBehavior.Wait }).
  - A handler that THROWS does not leave the request hanging: it is
    continued to the network and the failure is written to the call log
    ("route handler failed").
  - While a page or its context has a route, every request of the page
    passes through PlayTest and the browser's cache is bypassed for it.
    Redirect hops are not routed; CORS preflights are answered automatically.
  - Popups get the context's routes from their start.

Extra headers, offline, Referer
  - BrowserNewContextOptions.ExtraHTTPHeaders, context.SetExtraHTTPHeadersAsync,
    page.SetExtraHTTPHeadersAsync: sent with every request; a page header
    wins over the context's of the same name.
  - BrowserNewContextOptions.Offline / context.SetOfflineAsync(true):
    navigations and fetches fail, navigator.onLine is false.
  - new PageGotoOptions { Referer = "..." } is sent exactly as given; with a
    different Referer among the extra headers the navigation fails
    ("\"referer\" is already specified as extra HTTP header").

WebSockets (a SignalR hub's connection is one)
    var socket = await page.RunAndWaitForWebSocketAsync(
        () => page.GotoAsync("/chat"),
        new() { Predicate = s => s.Url.Contains("/hubs/") });
    socket.FrameReceived += (_, frame) => received.Add(frame.Text);   // Chrome and Edge

  - page.WebSocket, WaitForWebSocketAsync / RunAndWaitForWebSocketAsync on
    every browser; IWebSocket.Url is the ws:/wss: address.
  - Chrome and Edge also report FrameSent, FrameReceived (IWebSocketFrame
    Text / Binary), SocketError, Close and IsClosed. On Firefox those fail
    with the Firefox message: assert on what the page SHOWS instead.
  - WebSocket handshakes are not reported as requests.

Two users and live updates (the SignalR pattern)
    var alice = await app.NewPageAsync();
    var bob = await app.NewPageAsync();                    // another context: another user
    await SignInAsync(alice, "alice");
    await SignInAsync(bob, "bob");
    await alice.GotoAsync("/chat");
    await bob.GotoAsync("/chat");
    await alice.GetByLabel("Message").FillAsync("Hello Bob");
    await alice.GetByRole(AriaRole.Button, new() { Name = "Send" }).ClickAsync();
    await Expect(bob.GetByText("Hello Bob")).ToBeVisibleAsync();   // arrives live

Console and page errors
  - page.Console / context.Console, WaitForConsoleMessageAsync,
    RunAndWaitForConsoleMessageAsync. IConsoleMessage.Type ("log", "debug",
    "info", "warning", "error", ...), Text (arguments joined with spaces,
    objects as {a: 1}, arrays as [1, 2]; no %s formatting), Location
    ("url:line:column"), Timestamp, Page.
  - page.PageError (the error's text and stack), page.PageErrorsAsync(),
    page.ConsoleMessagesAsync(): what came since the page's last new
    document (the latest 200).


EVIDENCE: SCREENSHOTS, FAILURE ARTIFACTS, RECORDING
===================================================
Screenshots
    byte[] png  = await page.ScreenshotAsync();                               // the viewport, PNG
    byte[] full = await page.ScreenshotAsync(new() { FullPage = true });
    byte[] area = await page.ScreenshotAsync(new() { Clip = new Clip { X = 0, Y = 0, Width = 200, Height = 100 } });
    byte[] jpg  = await page.ScreenshotAsync(new() { Type = ScreenshotType.Jpeg, Quality = 80, Path = "shots/home.jpg" });
    byte[] el   = await page.GetByTestId("chart").ScreenshotAsync(new() { Stable = true });

  - Captures are at scale 1: one pixel is one CSS pixel.
  - Options: Path (folders are made; the bytes are returned too), Type Png
    (default) / Jpeg / Webp (without Type the Path's extension decides:
    .png, .jpg, .jpeg; another extension fails), Quality 0-100 (not with
    png), FullPage, Clip (trimmed to the viewport or page; nothing left
    fails), OmitBackground, Caret (Hide by default), Animations (Allow by
    default; Disabled freezes them: finite ones at their end, infinite ones
    at their start), Scale, Timeout.
  - Stable = true (PlayTest's addition, as on the desktop): captures again
    about every 100 ms until two consecutive captures are identical, and
    returns that one; fails with System.TimeoutException ("... Waiting for
    two consecutive identical screenshots.") when the area never settles.
    An endless animation inside the area never settles: capture an area
    without it, or use Animations = ScreenshotAnimations.Disabled (Chrome,
    Edge). Keep Stable out of files shared with another test library.
  - Element screenshots wait until the element is visible (like an action),
    scroll it into view and capture its box (on Chrome and Edge enclosed in
    whole pixels: a box at a fractional position is one pixel wider).
  - Captures do not wait for web fonts by themselves: use Stable when text
    may still be settling.
  - Firefox never draws the text caret in captures (Caret = Hide always
    holds; Initial cannot show one).

Failure artifacts (automatic, xUnit v3 projects)
  - When a test BODY fails, PlayTest writes, before the test's clean-up
    closes its pages, a folder
        TestResults/PlayTest/<namespace below the root>/<Class>/<method>[/<Browser>][/test-case-N]/
    under the run's working directory (under Microsoft.Testing.Platform the
    test project's output folder, bin/<Configuration>/<tfm>/), holding
    page-1.png, page-2.png, ... (each open page of the test) and failure.txt
    (the test, browser, errors, each page's address, and the recent event
    stream of the test's contexts: actions with their steps and timing,
    navigation, console, requests and responses). The test's output names
    the folder: "PlayTest failure artifacts (...): <folder>".
  - Nothing is written for passed or skipped tests, for a test that failed
    before its body, or for one that never had a PlayTest page.
  - A test's pages: those of contexts it made (also in its constructor or
    InitializeAsync for [PlayTestFact] / [PlayTestTheory] cases) and any
    page it acted on. Parallel tests each get their own.

Screenshot recording (--screenshotfolder)
    mkdir -p ~/Temp/run-1
    dotnet test --project MyApp.PlayTests --screenshotfolder ~/Temp/run-1

  - The folder must already exist and be EMPTY (relative, absolute and ~/
    paths accepted); PlayTestOptions.ScreenshotFolder sets it from code.
    Needs an xUnit v3 project.
  - The desktop package's layout: screenshot-index.json, and per test
    screenshot-start.png (each page at the start of the body; -page-2 for a
    second page), screenshot-1.png, screenshot-2.png, ... (after every
    outermost PlayTest page operation: action, wait, assertion; nested
    operations and retries add none), screenshot-final.png (also when the
    test failed). Browser cases add a <Browser>/ level, theory rows
    test-case-N/, repeated runs attempt-N/.
  - The index records the run (machine, assemblies, resolved preferences
    with sources) and per test its id, name, browser, arguments, outcome,
    errors, duration, failure-artifacts folder and every screenshot (kind,
    step, operation, target, page, address, viewport, colour scheme).
  - Unlike the desktop package, tests may run in parallel while recording.


PIXEL STATISTICS: PixelStats
============================
THE RULE: PixelStats measures the PNG bytes a screenshot returned IN THE
RUNNING TEST. No stored pictures, no baselines, no comparison with a picture
from another machine or run. GPU output, fonts and anti-aliasing differ
between machines, drivers and browsers, so assertions over rendered content
are STATISTICAL (fractions, bounds, averages, with tolerances). The only
exact comparisons are between two captures of the same run.

    var canvas = page.GetByTestId("scene-canvas");
    var first = PixelStats.FromPng(await canvas.ScreenshotAsync(new() { Stable = true }));
    var clear = PixelColor.Parse("#1E1E2E");

    first.IsUniform.Should().BeFalse(first.ToString());           // something was drawn
    first.Coverage(clear, tolerance: 8).Should().BeInRange(0.4, 0.9);
    first.Bounds(clear).Should().NotBeNull();                     // where the content is
    first.Half(PixelHalf.Left).MeanLuminance(clear)
        .Should().BeGreaterThan(first.Half(PixelHalf.Right).MeanLuminance(clear));

    await page.Keyboard.PressAsync("ArrowRight");                 // an input changes the picture
    var second = PixelStats.FromPng(await canvas.ScreenshotAsync(new() { Stable = true }));
    second.DiffersFrom(first).Should().BeTrue();
    second.Difference(first, tolerance: 8).ChangedFraction.Should().BeGreaterThan(0.05);

  - PixelStats.FromPng(byte[]) is the only way in. Bytes that are not a
    PNG, or a damaged PNG, throw PlayTestException saying what is wrong. An
    instance never changes.
  - PixelColor (R, G, B, A; unpremultiplied 8-bit): PixelColor.Parse("#RGB"
    / "#RGBA" / "#RRGGBB" / "#RRGGBBAA"), FromRgb(r, g, b), FromArgb(a, r,
    g, b) (alpha first, as on the desktop), Black, White, Transparent;
    ToString() is CSS hex. A tolerance is the largest allowed difference of
    any one channel (0-255). Luminance is Rec. 709 (0-255).
  - Members:
        Width, Height                 the capture's size in CSS pixels
        GetPixel(x, y)                one pixel (spot checks only)
        Region(x, y, w, h), Region(PixelBounds)
                                      measure one rectangle (outside the
                                      capture: ArgumentOutOfRangeException)
        Half(PixelHalf)               Left / Right / Top / Bottom
        IsBlank                       every pixel transparent or black
        IsUniform                     one colour only (a canvas that drew
                                      nothing, inside a page capture)
        DistinctColorCount            1 = flat; a rendered scene has many
        Coverage(color, tolerance = 8)
                                      the fraction of (near) that colour
        DominantColor(tolerance = 0)  the colour most pixels have (null when
                                      empty)
        AverageColor(background = null, tolerance = 8)
        Bounds(background, tolerance = 8)
                                      PixelBounds? around the non-background
        Centroid(background, tolerance = 8)
                                      (double X, double Y)? of the content
        MeanLuminance(background = null, tolerance = 8)
        LuminanceVariance()           shading / texture / edges; 0 when flat
        MirrorSymmetry(PixelAxis, tolerance = 8)
                                      1 = perfectly mirror-symmetric
        Difference(other, tolerance = 0)
                                      PixelDifference (ChangedFraction,
                                      MaxChannelDelta); sizes must match
        DifferenceBounds(other, tolerance = 0)
                                      where it changed, or null
        DiffersFrom(other, tolerance = 0)
                                      did anything change (true for a
                                      different size)
        ToString()                    size, colours, dominant colour,
                                      luminance: for assertion messages
  - Differences in one area: after.Region(r).Difference(before.Region(r)).
  - Do NOT compare GetPixel values with numbers written down on another
    machine, assert DistinctColorCount or MaxChannelDelta equal to an exact
    number for GPU content, or assert exact colours of anti-aliased edges.
    Firefox may paint a white as #FEFEFE: keep a tolerance.


HEADED MODE AND SlowMo
======================
  - Headless by default. --headed (or --nonheadless),
    CODEBRIX_PLAYTEST_HEADED=1 or PlayTestOptions.Headless = false shows the
    real browser windows; a desktop session is needed. Keep unattended runs
    headless.
  - SlowMo pauses before every PlayTest operation: 250 ms headed and 0
    headless by default; CODEBRIX_PLAYTEST_SLOWMO=<ms> or
    PlayTestOptions.SlowMo changes it.
        CODEBRIX_PLAYTEST_SLOWMO=400 dotnet test --project MyApp.PlayTests --headed --filter-class MyApp.Tests.FormTests


WEBGPU
======
    await using var app = await PlayTestApplication.LaunchAsync<MyApp.Api.Program>();   // WebGpu: Available
    var page = await app.NewPageAsync();
    app.WebGpu.RequireAdapter();     // fails with the reason when the browser has no adapter
    await page.GotoAsync("/scene");

    await using var noGpu = await PlayTestApplication.LaunchAsync<MyApp.Api.Program>(
        new PlayTestOptions { WebGpu = PlayTestWebGpu.Unavailable });                       // the fallback path

  - PlayTestOptions.WebGpu: null or Available (default) starts Chrome and
    Edge with what the platform needs for a real adapter; Unavailable starts
    them with the GPU switched off, so the application's own fallback shows.
    It holds for the application's whole life: test the fallback with an
    application of its own. The low-level IBrowserType.LaunchAsync path sets
    nothing.
  - app.WebGpu (PlayTestWebGpuInfo) describes the CURRENT case's browser:
    Browser, Requested, IsAvailable (a page of the application is given an
    adapter), AdapterVendor, AdapterArchitecture, AdapterDevice,
    AdapterDescription, FeatureStatus (Chrome and Edge's own status),
    GpuDescription, UnavailableReason, RequireAdapter(), ToString(). It is
    found once, when that browser launches: reading it before then throws
    (call NewPageAsync / NewContextAsync / GetBrowserAsync first, or await
    app.GetWebGpuAsync(Browser.Edge)). app.WebGpuOption is what was asked.
  - Whether a machine gives a real adapter depends on its GPU and driver;
    assert IsAvailable or call RequireAdapter() before testing GPU output,
    and check GPU pictures with PixelStats tolerances.
  - Firefox is never given WebGPU: IsAvailable is false and RequireAdapter()
    fails with the Firefox message.
  - The probe asks a page of the application's own origin; a non-secure
    origin (plain http on a non-loopback host) has no WebGPU interface (the
    reason says so).


SOUND
=====
    await page.GotoAsync("/player");                          // sound may start without a click
    var running = await app.Audio.WaitForRunningAsync(page);  // a running context whose clock advances
    running.IsRunning.Should().BeTrue();
    var all = await app.Audio.ContextsAsync(page);            // every audio context of the document

  - Silent by default (the browser is muted): --audible / --muted,
    CODEBRIX_PLAYTEST_AUDIBLE, <CodeBrixPlayTestAudible>,
    PlayTestOptions.Audible; app.Audible / app.Audio.Audible report it. A
    muted browser still runs its audio, so the observations are the same.
  - Sound may always start without a user gesture
    (app.Audio.StartsWithoutUserGesture): no artificial click is needed.
  - PlayTestAudioContext: Id, Type ("realtime" / "offline"), State
    ("suspended" / "running" / "closed"), IsRunning, SampleRate,
    CallbackBufferSize, MaxOutputChannelCount, CurrentTime (seconds),
    RenderCapacity. A new document starts with no contexts.
  - WaitForRunningAsync(page, timeout): default 10 s; fails with "Timed out
    after ... waiting for a running audio context whose clock advances. Last
    seen: ...".
  - Assert existence, state and an advancing clock - never an exact sample
    rate or buffer size (they depend on the sound device). Whether it SOUNDS
    right is for a person listening (--audible --headed).
  - Chrome and Edge only (see WHAT FIREFOX CANNOT DO); sound still plays on
    Firefox without a click.


READING APPLICATION STATE
=========================
The frontend runs inside the browser, so there is no way to read its model
objects from C#. Instead:
  - in-process mode: read and prepare the BACKEND directly,
    app.Services.GetRequiredService<T>(); combine with WaitForAsync when
    the page's request may still be on its way:
        var saved = await app.WaitForAsync(
            () => app.Services.GetRequiredService<OrderStore>().Count,
            count => count == 1, description: "the order to be stored");
  - separate program or attached site: over HTTP, with the asynchronous
    WaitForAsync form;
  - in the page: page.EvaluateAsync<T>("...") as in the familiar API;
  - for a canvas application (WebGPU, games, plots): let the application
    PUBLISH its key state as attributes or accessible text on the canvas
    element or a status element (data-state="ready", aria-label with the
    score), and assert those with the retrying Expect; check the picture
    itself with PixelStats.


BROWSERS: DISCOVERY AND ENVIRONMENT VARIABLES
=============================================
  - Each launch starts the INSTALLED browser with a fresh temporary
    profile (no first-run pages, no default-browser check, no sign-in or
    sync prompts, no background updates), removed at teardown; the browser
    process tree is ended at teardown, also when a test fails, and a later
    run sweeps what a killed run left behind.
  - Discovery: the standard install locations and the PATH names on Linux
    (the real binaries, not the wrapper scripts), the standard application
    bundles on macOS, the registry and the Program Files locations on
    Windows. Override per browser:
        CODEBRIX_PLAYTEST_CHROME_PATH    CODEBRIX_PLAYTEST_EDGE_PATH
        CODEBRIX_PLAYTEST_FIREFOX_PATH
    (an override to a missing file means "not installed": the way to
    simulate a missing browser.)
  - All environment variables:
        CODEBRIX_PLAYTEST_BROWSER          chrome | edge | firefox
        CODEBRIX_PLAYTEST_MISSING_BROWSER  skip | fail
        CODEBRIX_PLAYTEST_ORIENTATION      landscape | portrait
        CODEBRIX_PLAYTEST_THEME            light | dark
        CODEBRIX_PLAYTEST_HEADED           1 | 0 | true | false
        CODEBRIX_PLAYTEST_AUDIBLE          true | false | 1 | 0
        CODEBRIX_PLAYTEST_SLOWMO           milliseconds
        CODEBRIX_PLAYTEST_CHROME_PATH, _EDGE_PATH, _FIREFOX_PATH
                                           a browser executable
  - Chrome and Edge behave the same. Firefox is driven over WebDriver BiDi,
    whose commands cover less: see the next section.


WHAT FIREFOX CANNOT DO
======================
A call that needs something the browser's protocol cannot do FAILS AT THE
CALL - it is never skipped - with PlayTestNotSupportedException (a
PlayTestException) and exactly this message form:

    <What> is not supported on Firefox; this test cannot pass on Firefox.

Each <What> below is the exact text; the right column says which calls meet
it. Everything else works on Firefox.

  Finding elements by role including hidden ones
      GetByRole(..., new() { IncludeHidden = true })
  Reading an element's accessible name, description or role
      GetByRole(..., new() { Description = ... });
      ToHaveAccessibleDescriptionAsync; ToHaveAccessibleNameAsync with a
      regular expression or IgnoreCase (an exact name works)
  Reading an element's JavaScript properties other than value, checked and indeterminate
      ToHaveJSPropertyAsync for any other property
  Touch input
      TapAsync, page.Touchscreen.TapAsync
  Emulating a touch screen
      BrowserNewContextOptions.HasTouch = true (fails at NewContextAsync)
  HTML5 drag and drop
      DragToAsync / DragAndDropAsync with a draggable source (an element
      with draggable="true", a link or an image); pointer-event drags work
  Cancelling a download
      IDownload.CancelAsync of a download still running
  Emulating the "no-preference" colour scheme
      ColorScheme.NoPreference
  Reading WebSocket frames
      IWebSocket.FrameSent / FrameReceived handlers
  Observing when a WebSocket closes
      IWebSocket.Close / SocketError handlers, IsClosed
  Reading the body of an error page the browser does not display
      BodyAsync / TextAsync / JsonAsync of a navigation's error response
      that Firefox does not display (for example GotoAsync to an API
      address that answers 404 with JSON); its status and headers work
  Taking a screenshot without the page's default background
      ScreenshotAsync with OmitBackground = true (png, webp)
  Stopping animations for a screenshot
      ScreenshotAsync with Animations = ScreenshotAnimations.Disabled
  Using WebGPU
      app.WebGpu.RequireAdapter() (IsAvailable is false)
  Observing audio contexts
      app.Audio.ContextsAsync / WaitForRunningAsync

Differences on Firefox that are not failures:
  - Role names are matched in two steps: an exact name (Exact = true) is
    the browser's own match; a substring, any-case or regular-expression
    name is matched on a name the library computes and the browser then
    confirms, so an element whose name the two compute differently is not
    found by such a query - use Exact = true then. A password input is found
    by role textbox only through its name.
  - Captures never show the text caret.
  - Every Firefox page is a window of its own, and only one window has the
    focus: with tests running in parallel, another test's new window can
    take it. The focused element stays focused (ToBeFocusedAsync holds),
    but a focus ring or other focus-dependent style can be missing from a
    screenshot. Chrome and Edge keep every page focused.
  - A popup's very first request can occasionally slip past a CONTEXT
    route; route on the popup page itself if that matters.
  - Key naming with Shift held (see KEYBOARD, MOUSE, TOUCH); default
    SameSite of cookies (see CONTEXTS, POPUPS AND SAVED STATE).

To run a test on Chrome and Edge only, name them:
[PlayTestBrowser(Browser.Chrome, Browser.Edge)].


PRERENDERED PAGES: PrerenderCheck
=================================
A CodeBrix.WebPlatform frontend built with prerendering sends pages whose
text is in the HTML; the application then ATTACHES to the page that is there
instead of drawing it. When the page does not suit it, the application draws
the page afresh in place. That page looks right and works, so no person and
no ordinary test notices that every visitor's browser throws the prerendered
page away; only a line on the console says so. PrerenderCheck opens every
prerendered page and fails the test when one was not attached to:

    using System.Threading.Tasks;
    using CodeBrix.WebPlatform.PlayTest;
    using Xunit;

    public sealed class PrerenderedPagesTests(AppFixture fixture) : IClassFixture<AppFixture>
    {
        [PlayTestFact]
        [PlayTestBrowser(Browser.Chrome)]
        public async Task The_application_attaches_to_every_prerendered_page()
        {
            // The list the frontend build wrote: one address per line.
            var addresses = PrerenderCheck.ReadAddressFile(AppFixture.PrerenderedPagesFile);

            await PrerenderCheck.ExpectAttachedAsync(fixture.Application, addresses);
        }
    }

(AppFixture is the fixture of COMPLETE EXAMPLES; PrerenderedPagesFile is the
path of the list, a string of your own.)

THE LIST is written by the frontend build of CodeBrix.WebPlatform, one file for
each frontend application, in the backend project's folder:

    frontend-built/_codebrix-prerendered/pages.txt          the application at
                                                            the site's root
    frontend-built/<name>/_codebrix-prerendered/pages.txt   a named one

It holds only pages that were really prerendered, and it is there after a
RELEASE frontend build only, when at least one page was. In place of
ReadAddressFile the platform's Core library, which every backend brings, can
read it; it knows the folder and the file name, and gives an empty list where
there is no file:

    using CodeBrix.WebPlatform.Core.Applications;
    using CodeBrix.WebPlatform.Core.PreRendering;

    var addresses = PreRenderedPages.ReadList("backend/MyApp.Api/frontend-built",
        FrontendApplication.Default);      // or FrontendApplication.Named("sales")

The members (static class PrerenderCheck)
  ExpectAttachedAsync(PlayTestApplication application,
                      IEnumerable<string> addresses,
                      PrerenderCheckOptions options = null)
  ExpectAttachedAsync(IBrowserContext context, string baseUrl,
                      IEnumerable<string> addresses,
                      PrerenderCheckOptions options = null)
      Opens every address and throws PlayTestAssertionException unless the
      check passed. The message gives the counts, the failed pages with their
      outcome and reason (the first ones, with a count of the rest) and what
      to do about each kind. Returns the PrerenderCheckReport.
  RunAsync(...)  the same two forms: returns the report and does NOT fail on
      a page that is not attached. For a report of your own, or to fail later
      with report.ThrowIfFailed().
  ReadAddressFile(string path)
      IReadOnlyList<string> from a text file with ONE ADDRESS PER LINE, UTF-8,
      LF or CRLF, blank lines skipped. A line that is no address, or a file
      that is not there, throws PlayTestException. An empty file gives no
      address, and the check then fails.
  ReadSitemapAsync(string baseUrl)
      The addresses in the site's own /sitemap.xml and the files it names,
      fetched from the site under test (pass app.BaseUrl) whatever host the
      sitemap names. See below.

  - Addresses start at the site's root and are percent-encoded: "/",
    "/sources/7". Anything else throws ArgumentException; the site's own
    address is app.BaseUrl or the baseUrl argument.
  - The form with the application uses a fresh context of the current case's
    browser, and closes it. The form with a context is for pages opened with
    a state of your own (a colour scheme, a saved state, a narrow viewport);
    the context stays open.
  - Each address is opened in a new page, which is closed again.

PrerenderCheckOptions
  Timeout              milliseconds for ONE page, from opening its address to
                       the end of its attach. Default 45000, longer than the
                       30 s after which an application that still waits for
                       an answer or a piece of its code says so on the
                       console (it goes on waiting, and the page stays as it
                       arrived), so that reason reaches the report. With a
                       limit under 30 s it does not. 0: no limit; a page
                       that waits for ever then keeps the check waiting.
  PagesAtOnce          how many pages are open at the same time. Default 4.
                       The results keep the order of the addresses.
  AllowNotPrerendered  true: a page that is not prerendered is reported but is
                       no failure. Default false: the list says it should be
                       prerendered. At least one page must be attached all the
                       same, or the check fails.

PrerenderCheckReport: Pages (every PrerenderedPageResult, in the order of the
addresses: Address, Outcome, Reason), Failures, Passed, Count(outcome), Site,
Message, ThrowIfFailed().

The outcomes (PrerenderOutcome), and what to do
  Attached           The application attached to the page as it arrived. Good.
  DrawnAfresh        The application drew the page again in place. The page
                     breaks the rule THE PAGE THE APPLICATION DRAWS BEFORE IT
                     IS ATTACHED MUST BE THE PAGE THE BUILD MACHINE DREW.
                     Reason is the application's own and says what did not
                     agree. Look in the page's components for what a build
                     machine cannot know or answers differently - the time,
                     the window's size, a saved setting, who is signed in, a
                     random value - and let it wait for
                     codebrix_webplatform::browser::attached().await before
                     it changes what is drawn. A page that cannot keep the
                     rule should not be prerendered.
  Stopped            A part of the page the application expected was not there
                     at all, so it stopped: the page stays as it arrived and
                     nothing on it works. Reason is the console error.
  NotAttachedInTime  The page still waited for its application when the time
                     limit ended. The page can be read, but nothing of the
                     application works on it yet. Reason begins with the
                     application's own when it wrote one: it was still
                     waiting for an answer (a request the backend did not
                     answer, or one asked again without end) or for a piece
                     of its code that did not load. Without one it says how
                     long the page waited: the application did not load or
                     failed early, or the time limit is too short for it to
                     say more. Then come an uncaught error, a console error
                     and a file that did not arrive, when the browser
                     reported one. Look for that request or file: make the
                     backend answer it, or build the frontend again and
                     restart the backend when a file is missing.
  NotPrerendered     The server sent the application's own page: the build
                     left this page out (its report says why), prerendering is
                     off, the build was a Debug build, or the backend was
                     started before the build.
  CouldNotBeOpened   Nothing answered, the status was not 200 (a prerendered
                     page is answered 200 at its own address), the server
                     redirected, or the page went away or could not be read
                     while it was checked. Reason has the status or the error.
                     The other pages are checked all the same; only a browser
                     or a context that is gone ends the check with an
                     exception.

Without the build's list: the sitemap
    var addresses = await PrerenderCheck.ReadSitemapAsync(app.BaseUrl);
    await PrerenderCheck.ExpectAttachedAsync(app, addresses, new() { AllowNotPrerendered = true });

  A sitemap lists the site's PUBLIC pages, not exactly the prerendered ones.
  Expect NotPrerendered for some of them (a page with prerendering switched
  off, or one the build left out) and allow it as above; look at
  report.Pages to see which. Pages that are prerendered but not in the
  sitemap are not checked, so prefer the build's list where you have it. A
  site without a sitemap throws PlayTestException.

Browsers and time
  - The check works the same on Chrome, Edge and Firefox. A page is as good
    as its attach in each, so check on every browser you support; opening a
    page takes longest on Firefox, so for a site of very many pages run the
    whole list on Chrome and a part of it on the others.
  - Text that differs while the page's structure is the same is not
    something the application can notice, so this check cannot report it.


EXIT CODES AND RUN SUMMARIES
============================
  - All selected tests passed (or some skipped): exit code 0.
  - Failures: a non-zero exit code (2 from the test program).
  - EVERY selected test skipped (for example a missing browser with
    --missing-browser skip): exit code 0 from the test program and from
    dotnet test; dotnet test prints "Zero tests ran" in its summary. A CI
    step that must notice an all-skipped run should check the summary (or
    pass --minimum-expected-tests 1), not the exit code alone.
  - A filter that selects NO test at all: exit code 8.
  - "Zero tests ran" from dotnet test can also hide an option error: run the
    test program directly to see the diagnostic.


MOVING AN EXISTING TEST PROJECT ONTO THIS LIBRARY
=================================================
A test project written for the familiar browser-testing API moves over with
its TEST CODE UNCHANGED: the types, members, option classes and enums have
the familiar names, all in one namespace.

The test files
  - Change the using block:
        using CodeBrix.WebPlatform.PlayTest;    // replaces the old namespace
  - Three names differ, because the familiar ones carry the other library's
    product name: the static entry point is PlayTest (PlayTest.CreateAsync()),
    its interface IPlayTest, and the base exception PlayTestException. The
    assertion exception is PlayTestAssertionException; timeouts are
    System.TimeoutException as before.
  - To keep one file compiling against both libraries during a move, select
    the library in the using block and alias the exception:
        #if OLD_LIBRARY
        using TheOldNamespace;
        using PlayTestException = TheOldNamespace.TheOldExceptionName;
        #else
        using CodeBrix.WebPlatform.PlayTest;
        #endif

The project file
  1. Replace the old package with
     CodeBrix.WebPlatform.PlayTest.ApacheLicenseForever; drop
     Microsoft.AspNetCore.Mvc.Testing if it was there only to host the
     backend (PlayTest brings it).
  2. Keep xUnit v3 and Microsoft.Testing.Platform; set
     UseMicrosoftTestingPlatformRunner to true.
  3. Keep the ProjectReference to the backend.
  4. Remove every browser-install step from scripts and CI: there is no
    download, no driver and no Node.js. An installed browser is used.

The fixture (the one part that is rewritten - it shrinks)
  The old fixture typically subclasses WebApplicationFactory<Program> with
  Kestrel on a free port, starts it, reads the bound address, creates the
  library, launches Chrome by channel with extra arguments, and makes a
  context per test with a viewport, colour scheme and base URL. Here that is
  one call, and the per-test context comes from the application (usings:
  CodeBrix.WebPlatform.PlayTest, Microsoft.AspNetCore.Hosting,
  Microsoft.Extensions.Logging, Xunit):

    public sealed class AppFixture : IAsyncLifetime
    {
        public PlayTestApplication Application { get; private set; }

        public async ValueTask InitializeAsync()
            => Application = await PlayTestApplication.LaunchAsync<MyApp.Api.Program>(new PlayTestOptions
            {
                ConfigureWebHost = builder => builder.ConfigureLogging(l => l.SetMinimumLevel(LogLevel.Warning)),
            });

        public async ValueTask DisposeAsync() => await Application.DisposeAsync();
    }

    // per test (for example in the base class's InitializeAsync):
    Page = await Fixture.Application.NewPageAsync();   // fresh context: BaseURL, 1920x1080, light scheme
    Context = Page.Context;

  What the old fixture did by hand and PlayTest does by default: Kestrel on
  a free loopback port and the content root; the viewport (1920 x 1080 here,
  where the old library's default is 1280 x 720 - set ViewportSize if a test
  relied on that); the colour scheme; BaseURL; headless; sound allowed to
  start without a click (no autoplay argument); one shared browser per kind.

Behaviour a moved suite may notice
  - The backend runs in PRODUCTION by default (a bare factory picks
    Development); set PlayTestOptions.EnvironmentName to keep Development.
  - Backend state can be read and prepared through app.Services instead of
    test-only HTTP endpoints (those still work).
  - Selector strings are CSS only (no text=, xpath=, >>, :has-text,
    :visible): use GetBy..., Filter, chaining, Or / And.
  - Regular expressions are .NET's (JavaScript-only syntax is not
    translated).
  - Accessible names are the browser's own.
  - Error and timeout message texts are worded by this library (each strict
    violation still contains "strict mode violation"); a test that asserts
    an exact message text of the old library may need its expected text
    changed.
  - FillAsync selects the old text with real select-all keys.
  - Waits need no change; the locators additionally wait for the first paint
    and for loading stylesheets (see ACTIONS AND AUTO-WAITING).
  - Edge and Firefox come for free: run the same suite with --browser edge
    or --browser firefox (see WHAT FIREFOX CANNOT DO).

What to add after moving (PlayTest only - keep it out of files shared with
the old library): [PlayTestFact] / [PlayTestTheory] with
[PlayTestBrowser(...)]; [PlayTestOrientation]; Stable screenshots with
PixelStats; app.WebGpu and app.Audio checks. Failure artifacts arrive by
themselves.


COMPLETE EXAMPLES
=================

The fixture, the collection and a base class (xUnit v3):

    using System.Collections.Generic;
    using System.Threading.Tasks;
    using CodeBrix.WebPlatform.PlayTest;
    using Microsoft.AspNetCore.Hosting;          // ConfigureLogging on the web host builder
    using Microsoft.Extensions.Logging;
    using Xunit;

    namespace MyApp.PlayTests;

    public sealed class AppFixture : IAsyncLifetime
    {
        public PlayTestApplication Application { get; private set; }

        public async ValueTask InitializeAsync()
            => Application = await PlayTestApplication.LaunchAsync<MyApp.Api.Program>(new PlayTestOptions
            {
                ConfigureWebHost = builder => builder.ConfigureLogging(logging => logging.SetMinimumLevel(LogLevel.Warning)),
            });

        public async ValueTask DisposeAsync()
        {
            if (Application != null)
            {
                await Application.DisposeAsync();
            }
        }
    }

    [CollectionDefinition(Name)]
    public sealed class AppCollection : ICollectionFixture<AppFixture>
    {
        public const string Name = "My application";
    }

    public abstract class ApplicationTests : IAsyncLifetime
    {
        private readonly List<IBrowserContext> contexts = new List<IBrowserContext>();

        protected ApplicationTests(AppFixture fixture) => Fixture = fixture;

        protected AppFixture Fixture { get; }

        protected IPage Page { get; private set; }

        protected static ILocatorAssertions Expect(ILocator locator) => Assertions.Expect(locator);

        protected static IPageAssertions Expect(IPage page) => Assertions.Expect(page);

        protected async Task<IBrowserContext> NewContextAsync(BrowserNewContextOptions options = null)
        {
            var context = await Fixture.Application.NewContextAsync(options);
            contexts.Add(context);
            return context;
        }

        public async ValueTask InitializeAsync()
        {
            Page = await Fixture.Application.NewPageAsync();   // the current case's browser and orientation
            contexts.Add(Page.Context);
        }

        public async ValueTask DisposeAsync()
        {
            foreach (var context in contexts)
            {
                await context.CloseAsync();
            }
            contexts.Clear();
        }
    }

A test class:

    using System.Threading.Tasks;
    using CodeBrix.WebPlatform.PlayTest;
    using Xunit;

    namespace MyApp.PlayTests;

    [Collection(AppCollection.Name)]
    public sealed class SignInTests(AppFixture fixture) : ApplicationTests(fixture)
    {
        [PlayTestFact]
        [PlayTestBrowser(Browser.Chrome, Browser.Edge, Browser.Firefox)]
        public async Task Signing_in_shows_the_user_name()
        {
            //Arrange
            await Page.GotoAsync("/sign-in");

            //Act
            await Page.GetByLabel("User name").FillAsync("alice");
            await Page.GetByLabel("Password").FillAsync("alice-password");
            await Page.GetByRole(AriaRole.Button, new() { Name = "Sign in" }).ClickAsync();

            //Assert
            await Expect(Page).ToHaveURLAsync("/home");     // relative to BaseURL
            await Expect(Page.GetByTestId("user-name")).ToHaveTextAsync("Alice Example");
        }

        [PlayTestFact]
        [PlayTestOrientation(ScreenOrientation.Portrait)]
        public async Task The_menu_button_shows_in_portrait()
        {
            //Act
            await Page.GotoAsync("/");

            //Assert
            await Expect(Page.GetByRole(AriaRole.Button, new() { Name = "Menu" })).ToBeVisibleAsync();
        }
    }

A canvas test with PixelStats (Chrome and Edge, WebGPU):

    [PlayTestFact]
    [PlayTestBrowser(Browser.Chrome, Browser.Edge)]
    public async Task The_scene_draws_on_the_canvas()
    {
        //Arrange
        Fixture.Application.WebGpu.RequireAdapter();
        await Page.GotoAsync("/scene");
        var canvas = Page.Locator("#scene[data-state='ready']");
        await Expect(canvas).ToBeVisibleAsync(new() { Timeout = 15000 });

        //Act
        var picture = PixelStats.FromPng(await canvas.ScreenshotAsync(new() { Stable = true }));

        //Assert
        picture.IsUniform.Should().BeFalse(picture.ToString());
        picture.Coverage(PixelColor.Parse("#1E3A8A"), tolerance: 16).Should().BeGreaterThan(0.3);
    }

A test without the launch layer (the low-level entry point):

    [Fact]
    public async Task A_site_that_is_already_running_answers()
    {
        using var playTest = await PlayTest.CreateAsync();
        await using var browser = await playTest.Chromium.LaunchAsync();
        var page = await browser.NewPageAsync(new() { BaseURL = "http://127.0.0.1:5251" });

        var response = await page.GotoAsync("/");

        response.Ok.Should().BeTrue();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToBeVisibleAsync();
    }

(Should() above is SilverAssertions; use any value-assertion library.)


MINIMUM VIABLE PROJECT TEMPLATE
===============================
    <Project Sdk="Microsoft.NET.Sdk">
      <PropertyGroup>
        <TargetFramework>net10.0</TargetFramework>
        <OutputType>Exe</OutputType>
        <Nullable>disable</Nullable>
        <ImplicitUsings>disable</ImplicitUsings>
        <IsPackable>false</IsPackable>
        <UseMicrosoftTestingPlatformRunner>true</UseMicrosoftTestingPlatformRunner>
        <!-- optional project preferences -->
        <CodeBrixPlayTestBrowser>Chrome</CodeBrixPlayTestBrowser>
        <CodeBrixPlayTestPreferredOrientation>Landscape</CodeBrixPlayTestPreferredOrientation>
        <CodeBrixPlayTestPreferredTheme>Light</CodeBrixPlayTestPreferredTheme>
      </PropertyGroup>
      <ItemGroup>
        <ProjectReference Include="..\..\backend\MyApp.Api\MyApp.Api.csproj" />
      </ItemGroup>
      <ItemGroup>
        <PackageReference Include="CodeBrix.WebPlatform.PlayTest.ApacheLicenseForever" Version="*" />
        <PackageReference Include="xunit.v3" Version="*" />
        <PackageReference Include="SilverAssertions.ApacheLicenseForever" Version="*" />
      </ItemGroup>
    </Project>

global.json beside the solution:

    {
      "sdk": { "version": "<the SDK you use>", "rollForward": "latestFeature" },
      "test": { "runner": "Microsoft.Testing.Platform" }
    }

(Pin each Version to the current release rather than "*".)


PERFORMANCE TIPS
================
  - Start the application ONCE per test process (a collection or assembly
    fixture); take a fresh context or page per test. A context is cheap; a
    browser launch is not.
  - Browsers are shared per kind and launched on first need: tests of
    several browsers in one run pay one launch each.
  - Prefer the RunAndWaitFor... forms and the retrying assertions to fixed
    delays; never WaitForTimeoutAsync to "let the page settle".
  - Use Stable screenshots only where the picture may still change; a plain
    capture is quicker.
  - PixelStats: one FromPng per capture, then measure as often as you like
    (it is immutable); measure a Region rather than a whole page capture
    when only one area matters.


COMMON PITFALLS TO AVOID
========================
  - Referencing the package from an application or backend project. It is
    for test projects only.
  - Searching for a package named plain "CodeBrix.WebPlatform.PlayTest". The
    package id ends in ".ApacheLicenseForever".
  - Forgetting UseMicrosoftTestingPlatformRunner: the switches are then
    unknown to the test program.
  - Putting [PlayTestBrowser] on a plain [Fact] or [Theory]: the test fails
    with a message; use [PlayTestFact] / [PlayTestTheory].
  - Expecting a missing browser to skip: the default is FAIL; say
    WhenMissing = MissingBrowser.Skip, or pass --missing-browser skip.
  - Testing a frontend that was not built: the launch fails with the
    frontend-built message. Build it (or use EnsureFrontendBuilt), and
    relaunch after a rebuild (the backend reads it once at start).
  - Expecting the Development environment: the backend runs in Production
    unless EnvironmentName says otherwise.
  - Selector strings with "text=", "xpath=", ">>" or ":has-text": CSS only;
    use the GetBy... locators.
  - Acting on a locator that matches several elements: strict mode fails at
    once. Use First / Nth or narrow it.
  - Waiting for load states before asserting on a WebPlatform page: the
    page renders after load; assert with Expect, which retries.
  - Answering a dialog in a handler that never answers: the action times
    out. With no handler at all, dialogs are dismissed for you.
  - Reading app.WebGpu before the case's browser launched: open a page
    first, or await app.GetWebGpuAsync(browser).
  - Comparing screenshots pixel-exactly with pictures from another machine
    or run: assert statistically with PixelStats.
  - Asserting an exact audio sample rate.
  - Running clipboard tests in parallel on one browser (one clipboard).
  - Using Firefox for a capability it lacks: name Chrome and Edge in
    [PlayTestBrowser] for such a test (see WHAT FIREFOX CANNOT DO).
  - Relying on the old library's 1280 x 720 viewport: here it is 1920 x 1080
    (or 1080 x 1920 in portrait).
  - Treating "Zero tests ran" with exit code 0 as success in CI.
  - Taking a prerendered page that looks right for one the application
    attached to: a page drawn afresh looks the same. Check with
    PrerenderCheck.


WHAT THIS PACKAGE DOES NOT DO
=============================
  - It does not ship, download or install a browser. A browser must already
    be installed on the machine that runs the tests.
  - It does not use Node.js, and needs no separate driver program.
  - It does not build the application's frontend.
  - It does not drive Safari or WebKit.
  - It does not reach into frames or embedded pages (the main frame only),
    service workers or web workers.
  - It has no element or JavaScript handles (use locators and
    EvaluateAsync), no init scripts or exposed functions, no SetContentAsync,
    no tracing, video recording, HAR files, controlled clock, geolocation,
    device presets or extra browser command-line arguments.
  - It does not compare screenshots with stored baselines.
  - It does not take selector strings other than CSS.
  - It has no HTTP-only API client: plain HttpClient serves for calling a
    backend directly.


WORKING EXAMPLES ON GITHUB
==========================
  The Control Gallery sample (an application with every kind of control,
  and a test project that uses this package as a consumer does):
      https://github.com/ellisnet/CodeBrix.WebPlatform.PlayTest/tree/main/samples/ControlGallery
    the fixture and base class (PlayTestApplication)
      https://github.com/ellisnet/CodeBrix.WebPlatform.PlayTest/tree/main/samples/ControlGallery/tests/ControlGallery.PlayTests
    tests of every control and interaction (locators, actions, assertions,
    forms, keyboard and pointer, dialogs, files, clipboard, network, saved
    state, emulation, popups, media, screenshots)
      https://github.com/ellisnet/CodeBrix.WebPlatform.PlayTest/tree/main/samples/ControlGallery/tests/Shared
    [PlayTestBrowser] across browsers, orientation, PixelStats, WebGPU, sound
      https://github.com/ellisnet/CodeBrix.WebPlatform.PlayTest/tree/main/samples/ControlGallery/tests/ControlGallery.PlayTests/PlayTestOnly

  The library's own tests, by area:
    launch layer (the three hosting modes)
      https://github.com/ellisnet/CodeBrix.WebPlatform.PlayTest/tree/main/tests/CodeBrix.WebPlatform.PlayTest.Tests/Hosting
    browsers, contexts, pages, locators, actions, input, assertions,
    dialogs, files, downloads, screenshots
      https://github.com/ellisnet/CodeBrix.WebPlatform.PlayTest/tree/main/tests/CodeBrix.WebPlatform.PlayTest.Tests/Engine
    network, routes, WebSockets, console
      https://github.com/ellisnet/CodeBrix.WebPlatform.PlayTest/tree/main/tests/CodeBrix.WebPlatform.PlayTest.Tests/Network
    PixelStats, WebGPU, sound, failure artifacts
      https://github.com/ellisnet/CodeBrix.WebPlatform.PlayTest/tree/main/tests/CodeBrix.WebPlatform.PlayTest.Tests/Evidence
    attributes and preferences
      https://github.com/ellisnet/CodeBrix.WebPlatform.PlayTest/tree/main/tests/CodeBrix.WebPlatform.PlayTest.Tests/Runner
    prerendered pages
      https://github.com/ellisnet/CodeBrix.WebPlatform.PlayTest/tree/main/tests/CodeBrix.WebPlatform.PlayTest.Tests/Prerendering


QUICK REFERENCE CARD
====================
Install:      dotnet add package CodeBrix.WebPlatform.PlayTest.ApacheLicenseForever
Using:        using CodeBrix.WebPlatform.PlayTest;
Project:      xUnit v3, OutputType Exe,
              <UseMicrosoftTestingPlatformRunner>true</...>,
              ProjectReference to the backend
Needs:        an installed Chrome, Edge or Firefox; the built frontend

Launch:       await using var app = await PlayTestApplication.LaunchAsync<Program>(options);
              PlayTestApplication.LaunchProcessAsync(PlayTestProcessStartInfo.ForProject(path))
              PlayTestApplication.AttachAsync(url)
Per test:     var page = await app.NewPageAsync();   // fresh context
              var second = await app.NewContextAsync();   // another user
Backend:      app.Services.GetRequiredService<T>(); app.WaitForAsync(probe, predicate)
Low level:    using var pt = await PlayTest.CreateAsync();
              await pt.Chromium.LaunchAsync(new() { Channel = "msedge" }); pt.Firefox

Tests:        [PlayTestFact] / [PlayTestTheory]
              [PlayTestBrowser(Browser.Chrome, Browser.Edge, Browser.Firefox)]
              [PlayTestBrowser(Browser.Firefox, WhenMissing = MissingBrowser.Skip)]
              [PlayTestOrientation(ScreenOrientation.Portrait)]
              PlayTestRun.CurrentBrowser / CurrentOrientation / Preferences

Locate:       GetByRole(AriaRole.Button, new() { Name = "Save" }), GetByText,
              GetByLabel, GetByPlaceholder, GetByAltText, GetByTitle,
              GetByTestId (data-testid), Locator(css); Filter, First, Last,
              Nth, And, Or
Act:          ClickAsync, FillAsync, PressAsync, CheckAsync, SelectOptionAsync,
              HoverAsync, DragToAsync, SetInputFilesAsync, TapAsync (HasTouch)
Input:        page.Keyboard.DownAsync / UpAsync / PressAsync,
              page.Mouse.MoveAsync(x, y, new() { Steps = n })
Assert:       await Expect(locator).ToHaveTextAsync(...); Expect(page).ToHaveURLAsync(...)
              .Not....; 5 s retry; PlayTestAssertionException
Wait:         RunAndWaitForPopupAsync / ...DownloadAsync / ...ResponseAsync /
              ...WebSocketAsync / ...ConsoleMessageAsync
Route:        page.RouteAsync("**/api/x", r => r.FulfillAsync(new() { Json = ... }))
Evidence:     ScreenshotAsync(new() { Stable = true }); PixelStats.FromPng(bytes)
              failures: bin/<cfg>/<tfm>/TestResults/PlayTest/...
              --screenshotfolder <empty folder>
GPU / sound:  app.WebGpu.RequireAdapter(); app.Audio.WaitForRunningAsync(page)
Prerendered:  await PrerenderCheck.ExpectAttachedAsync(app, PrerenderCheck.ReadAddressFile(path))
              PrerenderCheck.RunAsync(...) -> report without failing;
              PrerenderCheckOptions { Timeout, PagesAtOnce, AllowNotPrerendered }
Switches:     --browser --missing-browser --orientation --theme --headed
              --headless --audible --muted --screenshotfolder
Environment:  CODEBRIX_PLAYTEST_BROWSER / _MISSING_BROWSER / _ORIENTATION /
              _THEME / _HEADED / _AUDIBLE / _SLOWMO / _CHROME_PATH /
              _EDGE_PATH / _FIREFOX_PATH
Firefox gap:  "<What> is not supported on Firefox; this test cannot pass on
              Firefox." (PlayTestNotSupportedException)
Time limits:  actions and navigation 30 s; assertions 5 s; launch 180 s;
              System.TimeoutException with a call log

Target: .NET 10 or later
License: Apache-2.0


================================================================================
END OF AGENT-README
================================================================================
