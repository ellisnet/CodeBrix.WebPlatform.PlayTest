# CodeBrix.WebPlatform.PlayTest Blueprints: PlayTest setup, fixtures and running the suite

These recipes cover getting browser tests for a CodeBrix.WebPlatform
application off the ground with the PlayTest library: the test project with its
runner and its reference to the backend, the built frontend the tests need,
one fixture that hosts the backend inside the test process and gets the browser
ready once per run, a base class that gives every test a fresh browser context
and page and clears the backend's memory first, and the steps several test
classes share. They go on to running the suite - headless or headed, on
another browser, in slow motion, in portrait, one test on several browsers and
a test that leaves out the browser that cannot do what it needs - the habits
that keep a suite fast and free of flaky failures, and keeping test files
compiling against both libraries while an existing suite moves onto PlayTest.

Every recipe is taken from the ControlGallery sample, whose pages exist to be
tested and whose tests exercise the whole PlayTest API. Reach for this file
first when you add browser tests to an application, when a run behaves
differently on one machine or browser, or when you are deciding how a test
should start and what it may assume.

This file is one of the CodeBrix.WebPlatform.PlayTest blueprints. The [index](BLUEPRINTS-Index.md)
lists every recipe across all of the blueprint files and explains the
conventions the code blocks follow.

## Recipes in this file

- [Set up a PlayTest test project](#set-up-a-playtest-test-project)
- [Build the frontend before the tests run](#build-the-frontend-before-the-tests-run)
- [Start the application once per run in a collection fixture](#start-the-application-once-per-run-in-a-collection-fixture)
- [Give every test a fresh page and close it afterwards](#give-every-test-a-fresh-page-and-close-it-afterwards)
- [Read and reset the backend's state directly through its services](#read-and-reset-the-backends-state-directly-through-its-services)
- [Write a step several test classes share](#write-a-step-several-test-classes-share)
- [Run the tests headless, headed, on another browser or in slow motion](#run-the-tests-headless-headed-on-another-browser-or-in-slow-motion)
- [Run one test on several browsers](#run-one-test-on-several-browsers)
- [Leave out a browser that cannot do what a test needs](#leave-out-a-browser-that-cannot-do-what-a-test-needs)
- [Run a test in portrait](#run-a-test-in-portrait)
- [Keep browser tests stable](#keep-browser-tests-stable)
- [Compile one test file against PlayTest and another browser-testing library](#compile-one-test-file-against-playtest-and-another-browser-testing-library)

## Related blueprints

- [BLUEPRINTS-PlayTest-LocatorsAndActions.md](BLUEPRINTS-PlayTest-LocatorsAndActions.md) - what a test does once it has its page: open addresses, find elements, assert and act
- [BLUEPRINTS-PlayTest-MakingPagesTestable.md](BLUEPRINTS-PlayTest-MakingPagesTestable.md) - the page and backend side of a testable application, including the state service the fixture reads and clears
- [BLUEPRINTS-PlayTest-CanvasAudioAndEvidence.md](BLUEPRINTS-PlayTest-CanvasAudioAndEvidence.md) - the screenshots and failure.txt a failing test leaves, and what the browser-specific tests check
- [BLUEPRINTS-BackendAndBuild.md](BLUEPRINTS-BackendAndBuild.md) - the backend and the build program the tests host and rely on
- [BLUEPRINTS-NotYetCovered.md](BLUEPRINTS-NotYetCovered.md) - the other hosting modes, the low-level entry point and the preference settings no test here uses

---

## Setting up the test project

### Set up a PlayTest test project

**Also seen in.** AGENT-README.txt, THE TEST PROJECT and MINIMUM VIABLE PROJECT TEMPLATE.

**When you want this.** You are adding browser tests to a CodeBrix.WebPlatform
application: tests that open the real frontend in an installed Chrome, Edge or
Firefox, act like a user and check what the user would see.

**The shape.** A test project of its own under `tests/`: an xUnit v3 program on
the Microsoft.Testing.Platform runner, a project reference to the backend (so
the backend can be hosted inside the test process), the PlayTest package and a
value-assertion library. The solution's `global.json` selects the same runner
for `dotnet test`. Nothing else is added: the package compiles a small runner
adapter into the project by itself.

**Code.**

```xml
<!-- Adapted from CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/ControlGallery.PlayTests/ControlGallery.PlayTests.csproj -->
<Project Sdk="Microsoft.NET.Sdk">

  <PropertyGroup>
    <TargetFramework>...</TargetFramework>
    <Nullable>disable</Nullable>
    <ImplicitUsings>disable</ImplicitUsings>
    <RootNamespace>ControlGallery.Tests</RootNamespace>
    <AssemblyName>ControlGallery.PlayTests</AssemblyName>
    <IsPackable>false</IsPackable>
    <!-- The Microsoft.Testing.Platform runner, so that the PlayTest switches (browser, orientation, headed, ...) are
         registered when the test program runs on its own as well as under dotnet test. -->
    <UseMicrosoftTestingPlatformRunner>true</UseMicrosoftTestingPlatformRunner>
    <!-- The version of the CodeBrix.WebPlatform.PlayTest package: published, from nuget.org. -->
    <PlayTestPackageVersion>...</PlayTestPackageVersion>
  </PropertyGroup>

  <!-- ... (the linked shared test files: see "Compile one test file against PlayTest and another browser-testing library") -->

  <ItemGroup>
    <!-- The backend under test, hosted inside the test process by PlayTestApplication.LaunchAsync<Program>(). -->
    <ProjectReference Include="..\..\backend\ControlGallery.Api\ControlGallery.Api.csproj" />
  </ItemGroup>

  <ItemGroup>
    <!--
      The library under test. It brings Microsoft.AspNetCore.Mvc.Testing with it (the in-process hosting and the
      backend's content root), so this project does not name that package itself.
    -->
    <PackageReference Include="CodeBrix.WebPlatform.PlayTest" Version="$(PlayTestPackageVersion)" />
    <PackageReference Include="Microsoft.NET.Test.Sdk" Version="..." />
    <PackageReference Include="xunit.runner.visualstudio" Version="...">
      <PrivateAssets>all</PrivateAssets>
      <IncludeAssets>runtime; build; native; contentfiles; analyzers; buildtransitive</IncludeAssets>
    </PackageReference>
    <PackageReference Include="xunit.v3" Version="..." />
    <PackageReference Include="SilverAssertions" Version="..." />
  </ItemGroup>

</Project>
```

The package identifiers above are shown without their license suffix and the
versions and target framework as `...`; the application's own project file is
the source of truth.
`Microsoft.NET.Test.Sdk` sets `OutputType` to `Exe` (an xUnit v3 test project
is a program); without it, set `<OutputType>Exe</OutputType>` yourself.

The runner is chosen for `dotnet test` in the `global.json` beside the
sample's solution:

```json5
// Adapted from CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/global.json
{
    "sdk": {
        "version": "...",
        "rollForward": "latestFeature",
        "allowPrerelease": false
    },
    "test": {
        "runner": "Microsoft.Testing.Platform"
    }
}
```

**Watch for.**
- `UseMicrosoftTestingPlatformRunner` MUST be true, or the PlayTest switches
  (`--browser`, `--headed`, `--screenshotfolder`, ...) are not registered when the
  test program runs.
- Reference the package from a TEST project only - never from the backend, the
  frontend build program or an application library.
- The in-process launch needs the project reference to the backend and the
  backend's `public partial class Program` (WebPlatform backends declare it).
- The test project references the backend project, but nothing builds the
  frontend for it: build the frontend first (see "Build the frontend before the
  tests run").
- The sample writes `Nullable` and `ImplicitUsings` as `disable` and names every
  using line in each file; never `global using`.

**See also.** AGENT-README.txt, THE TEST PROJECT, INSTALLATION.

### Build the frontend before the tests run

**Also seen in.** AGENT-README.txt, THE FRONTEND-BUILT RULE.

**When you want this.** Always: PlayTest tests the BUILT frontend the backend
serves, and never builds it.

**The shape.** The application's build program builds the frontend into the
backend project's `frontend-built/`; the backend reads it once at start. The
launch checks that the folder holds an application and fails with a
`PlayTestException` naming the build program if not. A fixture can build it
itself through `PlayTestOptions.EnsureFrontendBuilt` (not used by the gallery).

**Code.**

```text
# From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/MAINTAINER-README.txt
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
```

```text
# From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/MAINTAINER-README.txt
Build the frontend first (above); the tests do not build it. All commands from
samples/ControlGallery/.
```

**Watch for.**
- After every frontend build, run the tests again: a new launch reads the new
  build. The in-process host uses the backend's PROJECT folder as the content
  root, so no backend rebuild is needed for a new frontend.
- A Debug frontend (`build --debug`) is quicker to build for a test loop.

## Fixtures and the base class

### Start the application once per run in a collection fixture

**Also seen in.** AGENT-README.txt, COMPLETE EXAMPLES (AppFixture).

**When you want this.** Every browser test needs the backend running on a real
address and a browser to open it. Starting both is the expensive part of a run,
so it happens once, and every test shares it.

**The shape.** An xUnit `IAsyncLifetime` fixture calls
`PlayTestApplication.LaunchAsync<Program>()` - the backend's own `Program` runs
inside the test process on a free loopback port - and disposes the application
at the end of the run. A collection definition shares the fixture with every
test class; tests in one collection run one at a time.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/ControlGallery.PlayTests/GalleryFixture.cs
/// <summary>
/// Starts what every test needs ONCE for the whole run, the CodeBrix.WebPlatform.PlayTest way: one call hosts the
/// gallery's backend inside this process on a free loopback port and gets the browser ready (Chrome by default,
/// headless, landscape 1920x1080, light theme, sound allowed to start without a click - the project's preferences).
/// Because the backend runs in this process, its state is read and cleared through its own services.
/// </summary>
public sealed class GalleryFixture : IAsyncLifetime
{
    /// <summary>The application under test: the hosted backend and the browser.</summary>
    public PlayTestApplication Application { get; private set; }

    /// <summary>The backend's address, without a trailing slash (http://127.0.0.1:port).</summary>
    public string BaseUrl => Application.BaseUrl.TrimEnd('/');

    /// <inheritdoc/>
    public async ValueTask InitializeAsync()
    {
        Application = await PlayTestApplication.LaunchAsync<ControlGallery.Api.Program>(new PlayTestOptions
        {
            // The backend's own log, warnings and errors only (as in the other test project).
            ConfigureWebHost = builder => builder.ConfigureLogging(logging => logging.SetMinimumLevel(LogLevel.Warning)),
        });
    }
```

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/ControlGallery.PlayTests/GalleryFixture.cs
    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        if (Application != null)
        {
            await Application.DisposeAsync();
        }
    }
}

/// <summary>The one collection every test class belongs to: the tests share the fixture and run one at a time.</summary>
[CollectionDefinition(Name)]
public sealed class GalleryCollection : ICollectionFixture<GalleryFixture>
{
    /// <summary>The collection's name.</summary>
    public const string Name = "Control Gallery";
}
```

Each test class joins the collection and takes the fixture through its
primary constructor:

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/FormTests.cs
[Collection(GalleryCollection.Name)]
public sealed class FormTests(GalleryFixture fixture) : ApplicationTests(fixture)
{
    private ILocator Log => Id("forms-log");
```

**Watch for.**
- The one call does what a hand-written fixture would do in many steps: Kestrel
  on a free loopback port, the backend's content root, the browser launched on
  first need (headless, the fixed 1920x1080 landscape viewport, the light
  scheme, sound allowed to start without a click) and `BaseUrl` for relative
  addresses.
- The backend runs in the PRODUCTION environment by default, so the tests see the
  strict Content-Security-Policy and the error bodies users get. Set
  `PlayTestOptions.EnvironmentName = "Development"` only if you mean it.
- `ConfigureWebHost` reaches the web host builder (here: only warnings and errors
  from the backend's log). `ConfigureServices` replaces services after the
  application's own registrations; `Port` fixes the port.
- `BaseUrl` ends in `/`; the fixture trims it so tests can write
  `BaseUrl + "/actions"`.
- `DisposeAsync` closes the contexts, then the browsers, then stops the backend.
  Guard it with a null check: `InitializeAsync` may have failed.
- Two other hosting modes exist when the backend cannot run in the test process:
  `PlayTestApplication.LaunchProcessAsync(PlayTestProcessStartInfo.ForProject(...))`
  and `PlayTestApplication.AttachAsync(url)` (AGENT-README.txt, LAUNCHING THE
  APPLICATION). The sample uses the in-process mode only.

**See also.** "Give every test a fresh page and close it afterwards";
AGENT-README.txt, LAUNCHING THE APPLICATION: PlayTestApplication, PERFORMANCE TIPS.

### Give every test a fresh page and close it afterwards

**Also seen in.** AGENT-README.txt, COMPLETE EXAMPLES (ApplicationTests).

**When you want this.** Tests must not see each other's cookies, storage, open
pages or held keys. A browser context is cheap; a browser launch is not. So
each test gets a NEW context and page from the shared application.

**The shape.** An abstract base class implements `IAsyncLifetime`: before each
test it clears the backend's memory and asks the application for a page
(`NewPageAsync` - a fresh context of the current case's browser and
orientation, with the base address, viewport and colour scheme set). It keeps
every context the test opens and closes them all after the test. It also holds
the small helpers every test uses.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/ControlGallery.PlayTests/ApplicationTests.cs
/// <summary>
/// The base of every test class, and the small helpers the shared tests use, written for
/// CodeBrix.WebPlatform.PlayTest. Every test starts with the backend's memory cleared and a fresh browser context and
/// page (landscape 1920x1080, light colour scheme); everything a test opens is closed after it.
/// </summary>
public abstract partial class ApplicationTests : IAsyncLifetime
{
    private readonly List<IBrowserContext> contexts = new List<IBrowserContext>();

    /// <summary>Creates the test class around the shared fixture.</summary>
    /// <param name="fixture">The backend and browser of the run.</param>
    protected ApplicationTests(GalleryFixture fixture)
    {
        Fixture = fixture;
    }

    /// <summary>The backend and browser of the run.</summary>
    protected GalleryFixture Fixture { get; }

    /// <summary>The test's browser context.</summary>
    protected IBrowserContext Context { get; private set; }

    /// <summary>The test's page.</summary>
    protected IPage Page { get; private set; }

    /// <summary>The backend's address, without a trailing slash.</summary>
    protected string BaseUrl => Fixture.BaseUrl;

    /// <summary>The element of a test id on the test's page.</summary>
    /// <param name="testId">The <c>data-testid</c>.</param>
    /// <returns>The locator.</returns>
    protected ILocator Id(string testId) => Page.GetByTestId(testId);

    /// <summary>The retrying assertions on a locator.</summary>
    /// <param name="locator">The locator.</param>
    /// <returns>The assertions.</returns>
    protected static ILocatorAssertions Expect(ILocator locator) => Assertions.Expect(locator);

```

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/ControlGallery.PlayTests/ApplicationTests.cs
    /// <summary>
    /// Another browser context, for a second user: the gallery's settings unless the options say otherwise. It is
    /// closed after the test.
    /// </summary>
    /// <param name="options">Settings of the test's own, or null.</param>
    /// <returns>The context.</returns>
    protected async Task<IBrowserContext> NewContextAsync(BrowserNewContextOptions options = null)
    {
        var context = await Fixture.NewContextAsync(options);
        contexts.Add(context);
        return context;
    }

    /// <summary>Clears what the backend remembers.</summary>
    /// <returns>The reset.</returns>
    protected Task ResetAsync() => Fixture.ResetAsync();

    /// <summary>What the backend remembers, as JSON (camel-case names).</summary>
    /// <returns>The state.</returns>
    protected Task<JsonElement> BackendStateAsync() => Fixture.BackendStateAsync();

    /// <inheritdoc/>
    public async ValueTask InitializeAsync()
    {
        await ResetAsync();
        // The high-level shape: the application hands out a page in a fresh context of its own settings.
        Page = await Fixture.Application.NewPageAsync();
        Context = Page.Context;
        contexts.Add(Context);
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        foreach (var context in contexts)
        {
            await context.CloseAsync();
        }

        contexts.Clear();
    }
}
```

**Watch for.**
- `NewPageAsync` and `NewContextAsync` follow the CURRENT test case's browser and
  orientation by themselves (see "Run one test on several browsers"), so the
  base class names no browser.
- Keys and mouse buttons still held when a context closes are released, so none
  leak into the next test.
- A context made through the application (rather than `browser.NewContextAsync`)
  gets the application's settings; options the caller sets win.
- The `Expect` helpers forward to `Assertions.Expect`; a file can instead write
  `using static CodeBrix.WebPlatform.PlayTest.Assertions;`.
- The `Id(...)` helper is `Page.GetByTestId(...)`: the gallery gives every control
  a `data-testid` (see "Give every control a native role, an accessible name
  and a test id" in BLUEPRINTS-PlayTest-MakingPagesTestable.md).

**See also.** "Test live updates between two signed-in users" in
BLUEPRINTS-PlayTest-NetworkAndRealTime.md (a second user in a context of its
own).

### Read and reset the backend's state directly through its services

**Also seen in.** AGENT-README.txt, READING APPLICATION STATE.

**When you want this.** A test wants to know what the backend received (a form
post, an upload, a chat message) or must start from an empty backend, without
adding test-only HTTP endpoints.

**The shape.** The backend keeps what it remembers in one singleton service
(`GalleryState`). Because the in-process launch runs the backend in the test
process, `app.Services` is the backend's own service provider: the fixture
resets the service before each test and serializes a snapshot of it for
assertions.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/ControlGallery.PlayTests/GalleryFixture.cs
    /// <summary>Clears what the backend remembers, directly through its state service.</summary>
    /// <returns>The reset.</returns>
    public Task ResetAsync()
    {
        Application.Services.GetRequiredService<GalleryState>().Reset();
        return Task.CompletedTask;
    }

    /// <summary>What the backend remembers, read directly from its state service, as JSON (camel-case names).</summary>
    /// <returns>The state.</returns>
    public Task<JsonElement> BackendStateAsync()
    {
        var snapshot = Application.Services.GetRequiredService<GalleryState>().Snapshot();
        return Task.FromResult(JsonSerializer.SerializeToElement(snapshot, JsonSerializerOptions.Web));
    }
```

The backend's state service, registered as a singleton in its `Program`:

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/backend/ControlGallery.Api/State/GalleryState.cs
/// <summary>
/// Everything the backend remembers, in one singleton service, so that a test that runs the backend inside its own
/// process can read it (and prepare it) through the backend's services, and a test against a running backend can
/// read it with <c>GET /api/test/state</c> and clear it with <c>POST /api/test/reset</c>. Every member is safe to use
/// from several requests at once. Nothing here survives a restart.
/// </summary>
public sealed class GalleryState
```

A test checks what the backend received after the page posted the form:

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/FormTests.cs
    [Fact]
    public async Task Submitting_the_form_posts_it_to_the_backend_and_shows_the_answer()
    {
        await Page.GotoAsync("/forms");
        var form = Page.GetByRole(AriaRole.Form, new() { Name = "Order form" });
        await form.GetByLabel("Full name").FillAsync("Ada Lovelace");
        await form.GetByLabel("Email").FillAsync("ada@example.org");
        await form.GetByLabel("Subscribe to the newsletter").CheckAsync();
        await form.GetByLabel("Basic").CheckAsync();
        await form.GetByLabel("Country").SelectOptionAsync("dk");
        await form.GetByLabel("Toppings").SelectOptionAsync(new[] { "ham" });

        await form.GetByRole(AriaRole.Button, new() { Name = "Submit" }).ClickAsync();

        await Expect(Id("form-result")).ToHaveTextAsync(
            "Received #1 from Ada Lovelace | colour=#336699; comments=; country=dk; date=; email=ada@example.org; fullName=Ada Lovelace; "
            + "plan=basic; quantity=1; subscribe=true; time=; toppings=ham; volume=50");
        var state = await BackendStateAsync();
        state.GetProperty("formPosts").GetArrayLength().Should().Be(1);
        state.GetProperty("formPosts")[0].GetProperty("fullName").GetString().Should().Be("Ada Lovelace");
    }
```

**Watch for.**
- Assert what the page SHOWS first (`form-result` above, a retrying assertion);
  by the time it shows the answer, the backend has stored it. When a request
  may still be on its way, wait with `app.WaitForAsync(probe, predicate)`, which
  polls until the predicate holds (AGENT-README.txt, READING APPLICATION STATE).
- `ConfigureServices` on `PlayTestOptions` can REPLACE a service (a fixed clock,
  a fake mail sender) after the application's own registrations.
- `app.Services` exists only in the in-process mode; with a separate program or
  an attached site, read state over HTTP (see "Expose state and reset endpoints
  for a test that runs the backend in another process" in
  BLUEPRINTS-PlayTest-MakingPagesTestable.md).

**See also.** "Keep everything the backend remembers in one singleton a test
can read and clear" in BLUEPRINTS-PlayTest-MakingPagesTestable.md (the
backend's side of the same service); "Submit a form and check what the backend
received" in BLUEPRINTS-PlayTest-FormsKeyboardAndPointer.md.

### Write a step several test classes share

**When you want this.** Several test classes need the same preparation - here
signing a demonstration user in - and it should read as one step.

**The shape.** A static class with an async method that takes the page to act
on, drives the UI as a visitor would and ENDS with a retrying assertion that
the step finished, so the caller can act at once.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/GallerySteps.cs
namespace ControlGallery.Tests;

/// <summary>Steps several test classes take, written once.</summary>
public static class GallerySteps
{
    /// <summary>The first demonstration user.</summary>
    public const string Alice = "alice";

    /// <summary>The second demonstration user.</summary>
    public const string Bob = "bob";

    /// <summary>Signs a demonstration user in on the "Sign-in and storage" page, as a visitor would.</summary>
    /// <param name="page">The page to sign in on (it is taken to /state).</param>
    /// <param name="userName">alice or bob.</param>
    /// <returns>The sign-in, finished when the page shows the user.</returns>
    public static async Task SignInAsync(IPage page, string userName)
    {
        await page.GotoAsync("/state");
        var form = page.GetByRole(AriaRole.Form, new() { Name = "Sign in" });
        await form.GetByLabel("User name").FillAsync(userName);
        await form.GetByLabel("Password").FillAsync(userName + "-password");
        await form.GetByRole(AriaRole.Button, new() { Name = "Sign in" }).ClickAsync();
        await Assertions.Expect(page.GetByTestId("signed-in-as")).ToHaveTextAsync("Signed in as " + userName);
    }
}
```

Used from any test, for the test's own page or a second user's:

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/StateTests.cs
    [Fact]
    public async Task Signing_in_and_out_changes_who_the_pages_show()
    {
        await GallerySteps.SignInAsync(Page, GallerySteps.Alice);

        await Expect(Id("header-user")).ToHaveTextAsync("Signed in as Alice Example");
        (await BackendStateAsync()).GetProperty("signedInUsers")[0].GetString().Should().Be("alice");

        await Page.ReloadAsync();
        await Expect(Id("signed-in-as")).ToHaveTextAsync("Signed in as alice");

        await Page.GetByRole(AriaRole.Button, new() { Name = "Sign out" }).ClickAsync();
        await Expect(Id("signed-in-as")).ToHaveTextAsync("Not signed in");
        await Expect(Id("header-user")).ToHaveTextAsync("Not signed in");
        await Expect(Page.GetByRole(AriaRole.Form, new() { Name = "Sign in" })).ToBeVisibleAsync();
    }
```

**Watch for.**
- Taking the page as a parameter lets one step serve two users in one test
  (see "Test live updates between two signed-in users" in
  BLUEPRINTS-PlayTest-NetworkAndRealTime.md).
- The step scopes its locators to the form (`form.GetByLabel(...)`): the page
  has other fields, and a narrower locator avoids strict-mode violations.
- The final assertion is what makes the step safe: a step that only clicked
  would leave the next action racing the sign-in.

## Running the suite

### Run the tests headless, headed, on another browser or in slow motion

**Also seen in.** AGENT-README.txt, PREFERENCES and HEADED MODE AND SlowMo.

**When you want this.** Day-to-day running: the whole suite unattended, one class
while you watch, the suite on another browser.

**The shape.** Tests run HEADLESS by default. Switches on `dotnet test` or on the
test program itself choose the browser (`--browser`), orientation, theme,
`--headed`, `--audible` and recording; environment variables
(`CODEBRIX_PLAYTEST_...`) and project properties (`<CodeBrixPlayTest...>`) set the
same preferences. Run from the sample's folder so its `global.json` applies.

**Code.**

```text
# From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/MAINTAINER-README.txt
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
```

```text
# Adapted from CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/MAINTAINER-README.txt
The test program can also be run directly, which shows every PlayTest switch
(--help) and the passed tests with --output detailed:
  dotnet tests/ControlGallery.PlayTests/bin/Debug/.../ControlGallery.PlayTests.dll --output detailed

```

**Watch for.**
- Priority: code (`PlayTestOptions`) > switch > environment variable > project
  property > default.
- `--headed` needs a desktop session; keep unattended runs headless. SlowMo is
  250 ms headed and 0 headless unless `CODEBRIX_PLAYTEST_SLOWMO` says otherwise.
- `--browser` changes the DEFAULT browser (the shared `[Fact]` tests); tests with
  `[PlayTestBrowser]` keep their own browsers.
- When running a whole solution, pass PlayTest switches only if every test
  project in it is a PlayTest project.
- An all-skipped run exits with code 0 and "Zero tests ran"; a CI step that must
  notice should check the summary or pass `--minimum-expected-tests 1`.

### Run one test on several browsers

**Also seen in.** AGENT-README.txt, CHOOSING BROWSERS PER TEST.

**When you want this.** The same user journey must work on Chrome, Edge and
Firefox, and the results should show one row per browser.

**The shape.** Use `[PlayTestFact]` / `[PlayTestTheory]` in place of `[Fact]` /
`[Theory]` and name the browsers with `[PlayTestBrowser(...)]`. Each browser is
its own test case ("... [Firefox]", trait `PlayTestBrowser=Firefox`); a theory
runs rows x browsers. The fixture's `NewPageAsync` opens the page in the
CURRENT case's browser, so the body names no browser.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/ControlGallery.PlayTests/PlayTestOnly/BrowserTests.cs
/// <summary>
/// PLAYTEST ONLY (not in tests/Shared): one test, several browsers. [PlayTestFact] and [PlayTestTheory] run a test once
/// per browser that [PlayTestBrowser] names, each as its own result row ("... [Firefox]", trait PlayTestBrowser=Firefox).
/// The fixture's NewPageAsync opens the page in the CURRENT case's browser, so the test body names no browser.
/// A test that needs what one browser cannot do leaves that browser out of its list; what Firefox cannot do fails at
/// the call with a message saying so, never silently.
/// </summary>
[Collection(GalleryCollection.Name)]
public sealed class BrowserTests(GalleryFixture fixture) : ApplicationTests(fixture)
{
    [PlayTestTheory]
    [PlayTestBrowser(Browser.Chrome, Browser.Edge, Browser.Firefox)]
    [InlineData(GallerySteps.Alice, "Alice Example")]
    [InlineData(GallerySteps.Bob, "Bob Example")]
    public async Task Each_user_signs_in_and_sees_their_name_on_every_browser(string userName, string shownAs)
    {
        Fixture.Application.BrowserKind.Should().Be(PlayTestRun.CurrentBrowser.Value);

        await GallerySteps.SignInAsync(Page, userName);

        await Expect(Id("header-user")).ToHaveTextAsync("Signed in as " + shownAs);
    }
```

**Watch for.**
- A browser that is not installed FAILS the case by default, before any test
  code runs. Say `[PlayTestBrowser(Browser.Firefox, WhenMissing =
  MissingBrowser.Skip)]` for an optional browser, or pass
  `--missing-browser skip` for the run.
- `[PlayTestBrowser]` may sit on the method, the class or the assembly; the
  NEAREST level that has any wins.
- A plain `[Fact]` carrying `[PlayTestBrowser]` on its method fails with a
  message telling you to use `[PlayTestFact]`.
- `PlayTestRun.CurrentBrowser` and `CurrentOrientation` are set before the class
  is constructed; `app.BrowserKind` is the browser in use now.
- Run one browser's cases only: `--filter-trait "PlayTestBrowser=Firefox"`.

### Leave out a browser that cannot do what a test needs

**Also seen in.** AGENT-README.txt, WHAT FIREFOX CANNOT DO.

**When you want this.** A test needs something one browser's protocol cannot do
(Firefox: accessible descriptions, hidden-role queries, touch, HTML5 drag and
drop, WebSocket frames, WebGPU, audio contexts, ...).

**The shape.** Name only the browsers that can: `[PlayTestBrowser(Browser.Chrome,
Browser.Edge)]`. On a browser that cannot, the call FAILS AT ONCE with
`PlayTestNotSupportedException` and a fixed message - never a silent skip - so
a test can even assert that.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/ControlGallery.PlayTests/PlayTestOnly/BrowserTests.cs
    // Firefox's protocol cannot read an element's accessible description, so this test names Chrome and Edge only.
    [PlayTestFact]
    [PlayTestBrowser(Browser.Chrome, Browser.Edge)]
    public async Task The_tooltip_is_the_accessible_description_of_its_button()
    {
        await Page.GotoAsync("/actions");
        var hover = Page.GetByRole(AriaRole.Button, new() { Name = "Hover me" });

        await hover.HoverAsync();

        await Expect(hover).ToHaveAccessibleDescriptionAsync("Tooltip text");
    }

    // What the same assertion does on Firefox: it fails at once, saying why (here the failure is what the test checks).
    [PlayTestFact]
    [PlayTestBrowser(Browser.Firefox)]
    public async Task On_Firefox_an_assertion_it_cannot_make_fails_saying_so()
    {
        await Page.GotoAsync("/actions");
        var hover = Page.GetByRole(AriaRole.Button, new() { Name = "Hover me" });
        await hover.HoverAsync();

        Func<Task> describe = () => Expect(hover).ToHaveAccessibleDescriptionAsync("Tooltip text");

        await describe.Should().ThrowAsync<PlayTestNotSupportedException>()
            .WithMessage("Reading an element's accessible name, description or role is not supported on Firefox; this test cannot pass on Firefox.");
    }
```

**Watch for.**
- The message form is always "<What> is not supported on Firefox; this test
  cannot pass on Firefox." The AGENT-README lists every <What> and the calls
  that meet it.
- Running the SHARED suite with `--browser firefox` makes the shared tests that
  need such a call fail with that message (the gallery's MAINTAINER-README
  lists them); the PlayTest-only tests keep their own browsers.

### Run a test in portrait

**Also seen in.** AGENT-README.txt, ORIENTATION AND THEME.

**When you want this.** A responsive layout must be checked at a phone- or
tablet-like shape, every time, on every machine.

**The shape.** `[PlayTestOrientation(ScreenOrientation.Portrait)]` gives the
test a 1080x1920 page (at scale 1); `Landscape` (1920x1080) is the default and
can be named explicitly so a test stays landscape even in a run started with
`--orientation portrait`. Compare element boxes to check the layout.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/ControlGallery.PlayTests/PlayTestOnly/OrientationTests.cs
/// <summary>
/// PLAYTEST ONLY: the fixed viewport and its orientation. Every page is 1920x1080 (landscape) at scale 1 unless the
/// test, its class or the assembly asks for portrait (1080x1920) with [PlayTestOrientation]; a whole run can be turned
/// with --orientation portrait. The gallery lays its navigation out beside the page in landscape and above it in
/// portrait.
/// </summary>
[Collection(GalleryCollection.Name)]
public sealed class OrientationTests(GalleryFixture fixture) : ApplicationTests(fixture)
{
    [PlayTestFact]
    [PlayTestOrientation(ScreenOrientation.Portrait)]
    [PlayTestBrowser(Browser.Chrome, Browser.Edge, Browser.Firefox)]
    public async Task A_portrait_test_gets_a_1080x1920_page_with_the_navigation_above_it()
    {
        await Page.GotoAsync("/environment");

        await Expect(Id("viewport-size")).ToHaveTextAsync("Viewport: 1080x1920");
        await Expect(Id("orientation")).ToHaveTextAsync("Orientation: portrait");
        var navigation = await Id("main-nav").BoundingBoxAsync();
        var content = await Id("page-content").BoundingBoxAsync();
        (navigation.Y + navigation.Height).Should().BeLessThanOrEqualTo(content.Y);
    }

    // Named explicitly, so the test stays landscape even in a run started with --orientation portrait.
    [PlayTestFact]
    [PlayTestOrientation(ScreenOrientation.Landscape)]
    public async Task A_landscape_test_has_the_navigation_beside_the_page()
    {
        await Page.GotoAsync("/environment");

        await Expect(Id("viewport-size")).ToHaveTextAsync("Viewport: 1920x1080");
        await Expect(Id("orientation")).ToHaveTextAsync("Orientation: landscape");
        var navigation = await Id("main-nav").BoundingBoxAsync();
        var content = await Id("page-content").BoundingBoxAsync();
        (navigation.X + navigation.Width).Should().BeLessThanOrEqualTo(content.X);
    }
}
```

**Watch for.**
- The attribute may sit on the method, the class (and bases) or the assembly;
  nearest wins. A theory row may carry its own orientation as a trait
  (`PlayTestOrientationAttribute.CaseTraitName`).
- The gallery's layout switches with Tailwind's `landscape:` and `portrait:`
  variants (no code), which follow the viewport's shape.
- In a shared test, `Page.SetViewportSizeAsync(1080, 1920)` turns one page
  instead (see "Check the fixed viewport, scale and colour scheme" in
  BLUEPRINTS-PlayTest-StateAndEnvironment.md).

### Keep browser tests stable

**Also seen in.** AGENT-README.txt, PERFORMANCE TIPS and COMMON PITFALLS TO AVOID.

**When you want this.** Before a suite grows: the habits that keep it fast and
free of flaky failures, as the gallery's tests practise them.

**The shape.** A checklist drawn from the tests above.

**Code.** The habits in one test - a scoped locator, an action that waits by
itself, a retrying assertion on what the page shows, then a value check:

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/FormTests.cs
    [Fact]
    public async Task Submitting_the_form_posts_it_to_the_backend_and_shows_the_answer()
    {
        await Page.GotoAsync("/forms");
        var form = Page.GetByRole(AriaRole.Form, new() { Name = "Order form" });
        await form.GetByLabel("Full name").FillAsync("Ada Lovelace");
        await form.GetByLabel("Email").FillAsync("ada@example.org");
        await form.GetByLabel("Subscribe to the newsletter").CheckAsync();
        await form.GetByLabel("Basic").CheckAsync();
        await form.GetByLabel("Country").SelectOptionAsync("dk");
        await form.GetByLabel("Toppings").SelectOptionAsync(new[] { "ham" });

        await form.GetByRole(AriaRole.Button, new() { Name = "Submit" }).ClickAsync();

        await Expect(Id("form-result")).ToHaveTextAsync(
            "Received #1 from Ada Lovelace | colour=#336699; comments=; country=dk; date=; email=ada@example.org; fullName=Ada Lovelace; "
            + "plan=basic; quantity=1; subscribe=true; time=; toppings=ham; volume=50");
        var state = await BackendStateAsync();
        state.GetProperty("formPosts").GetArrayLength().Should().Be(1);
        state.GetProperty("formPosts")[0].GetProperty("fullName").GetString().Should().Be("Ada Lovelace");
    }
```

**Watch for.**
- Start the application ONCE per run; give each test a fresh context and page;
  reset the backend's state before each test.
- Never wait with fixed delays (`WaitForTimeoutAsync`) to "let the page settle":
  actions wait for their element, assertions retry, and the `RunAndWaitFor...`
  forms start waiting before the action.
- Find elements as a user does - role and name, label, text - and narrow them
  (scope to a form, a list, a region; `Exact = true`; `Filter`) so strict mode
  never trips.
- Assert UI state with the retrying `Expect`; assert values with
  `Should()` after the UI has shown the state.
- Raise the time limit only on the one slow wait.
- Bound every hand-made wait (`TaskCompletionSource`) with a timeout and the
  test's cancellation token.
- Check pictures statistically (`PixelStats`, tolerances), sizes not pixels for
  text, and never compare with pictures from another machine.
- Name the browsers a test can pass on; Firefox's gaps fail loudly by design.
- Do not run clipboard tests in parallel on one browser (one clipboard).

## Moving an existing suite onto PlayTest

### Compile one test file against PlayTest and another browser-testing library

**Also seen in.** AGENT-README.txt, MOVING AN EXISTING TEST PROJECT ONTO THIS LIBRARY.

**When you want this.** You are moving a suite written for the familiar .NET
browser-testing API onto PlayTest, and want each test file to keep compiling
against both libraries while the move is under way, so a test can be shown to
pass the same way with both. The gallery's `tests/Shared` folder is written
this way.

**The shape.** The test projects link the same files. Each shared file selects
its library in its using block with a conditional-compilation symbol, and
aliases the other library's base exception to `PlayTestException`, so
`ThrowAsync<PlayTestException>()` compiles both ways. Each project supplies the
per-project pieces with the SAME type and member names: `GalleryFixture`,
`GalleryCollection`, `ApplicationTests`.

**Code.**

The using block, in the AGENT-README's words (the sample writes the real
library and symbol names in the same shape):

```csharp
// From CodeBrix.WebPlatform.PlayTest/AGENT-README.txt
        #if OLD_LIBRARY
        using TheOldNamespace;
        using PlayTestException = TheOldNamespace.TheOldExceptionName;
        #else
        using CodeBrix.WebPlatform.PlayTest;
        #endif
```

Each project links the shared files with one item:

```xml
<!-- From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/ControlGallery.PlayTests/ControlGallery.PlayTests.csproj -->
    <Compile Include="..\Shared\*.cs" LinkBase="Shared" />
```

A fixture written for the other library keeps the same member names
(`NewContextAsync`, `ResetAsync`, `BackendStateAsync`), so the shared tests call
them unchanged; it fills in by hand the settings PlayTest's application gives a
context by default:

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/ControlGallery.Playwright.Tests/GalleryFixture.cs
    /// <summary>
    /// A new browser context (a fresh browser profile: its own cookies and storage) with the gallery's settings:
    /// the landscape viewport, the light colour scheme and the backend's address as the base of relative addresses.
    /// Options the caller sets win.
    /// </summary>
    /// <param name="options">Settings of the caller's own, or null.</param>
    /// <returns>The context.</returns>
    public Task<IBrowserContext> NewContextAsync(BrowserNewContextOptions options)
    {
        var settings = options == null ? new BrowserNewContextOptions() : new BrowserNewContextOptions(options);
        settings.ViewportSize ??= Landscape;
        settings.ColorScheme ??= ColorScheme.Light;
        settings.BaseURL ??= BaseUrl;
        return Browser.NewContextAsync(settings);
    }
```

**Watch for.**
- Three names differ from the familiar API because they carry the other
  library's product name: the entry point `PlayTest` (`PlayTest.CreateAsync()`),
  its interface `IPlayTest`, and the base exception `PlayTestException`. The
  assertion exception is `PlayTestAssertionException`; timeouts are
  `System.TimeoutException` in both.
- Keep PlayTest-only features out of shared files: `[PlayTestFact]`,
  `[PlayTestBrowser]`, `[PlayTestOrientation]`, Stable screenshots, `PixelStats`,
  `app.WebGpu`, `app.Audio`. The gallery keeps them in `PlayTestOnly/`.
- The default viewport differs: PlayTest gives 1920x1080 where the other library
  gives 1280x720; the fixture above sets 1920x1080 itself.
- Selector strings are CSS only in PlayTest (no `text=`, `xpath=`, `>>`,
  `:has-text`); regular expressions are .NET's; the backend runs in Production
  by default. AGENT-README.txt lists every difference a moved suite may notice.
- Shared tests use plain `[Fact]` / `[Theory]`: they run once, on the project's
  default browser (Chrome unless `--browser` says otherwise).
