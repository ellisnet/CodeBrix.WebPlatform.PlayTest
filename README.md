# CodeBrix.WebPlatform.PlayTest

User-level tests, written in C#, for CodeBrix.WebPlatform web applications: a test drives a real installed browser - Google Chrome, Microsoft Edge or Mozilla Firefox - the way a user would, pressing buttons, typing text, moving between pages, and asserts on what the user would see. One call starts the application's backend inside the test process and hands out pages for it; lazy, strict locators, auto-waiting actions and retrying assertions do the rest. The browser is driven directly from .NET over its own automation protocol, with no Node.js, no driver program and nothing to download. CodeBrix.WebPlatform.PlayTest is provided as a .NET 10 library and associated `CodeBrix.WebPlatform.PlayTest.ApacheLicenseForever` NuGet package.

This project is inspired by, and designed to offer a similar experience to, Microsoft Playwright.

CodeBrix.WebPlatform.PlayTest supports applications and assemblies that target Microsoft .NET version 10.0 and later.
Microsoft .NET version 10.0 is a Long-Term Supported (LTS) version of .NET, and was released on Nov 11, 2025; and will be actively supported by Microsoft until Nov 14, 2028.
Please update your C#/.NET code and projects to the latest LTS version of Microsoft .NET.

## Installation

```
dotnet add package CodeBrix.WebPlatform.PlayTest.ApacheLicenseForever
```

(Add it to a TEST project - an xUnit v3 project on the Microsoft.Testing.Platform runner - never to an application, backend or build program.)

Note that the NuGet package ID and the namespace are different - there is no package named plain `CodeBrix.WebPlatform.PlayTest`:

* NuGet package ID: `CodeBrix.WebPlatform.PlayTest.ApacheLicenseForever`
* Assembly and primary namespace: `CodeBrix.WebPlatform.PlayTest` - i.e. `using CodeBrix.WebPlatform.PlayTest;`

XML documentation (IntelliSense) ships alongside the assembly.

CodeBrix.WebPlatform.PlayTest depends on `Microsoft.AspNetCore.Mvc.Testing` (to host the application's backend inside the test process) and `CodeBrix.Imaging.ApacheLicenseForever` (to decode screenshots for pixel statistics).

A test run needs at least one supported browser installed on the machine: Google Chrome (the default), Microsoft Edge or Mozilla Firefox, on Windows, Linux or macOS. No browser is shipped with the package or downloaded by it.

## CodeBrix.WebPlatform.PlayTest supports:

* The browser-driving API in a familiar shape - `IPage`, `ILocator`, `IBrowserContext`, `IBrowser`, `Assertions.Expect`, `AriaRole` and the option classes - so an existing C# test file of that shape compiles after changing its `using` line
* Starting the application under test in one call: its backend hosted inside the test process on a real loopback port (with its services available to the test, and a hook to replace them), started as a program of its own, or a site already running; a fresh browser context per test, with the application's address, viewport and theme
* Locators by role, text, label, placeholder, alt text, title, test id and CSS, with filtering, chaining, `First` / `Last` / `Nth`, `And` / `Or`, and strict mode
* Actions that wait until their element is visible, enabled, stable and not covered, then send real input: click, double-click, hover, fill, press, type, check, select, drag and drop, scroll, focus, tap, file upload
* Keyboard, mouse and touch input, with held keys, chords and continuous pointer movement for game-style input
* Retrying assertions on locators and pages, with `Not`, the author's message and a call log of what happened
* Several contexts and pages in one test (two signed-in users, live updates), popups, saved sign-in state, dialogs, file choosers, downloads, cookies, permissions, locale and time zone
* Network observation (requests, responses, bodies, WebSocket connections and frames, console messages, page errors) and interception (fulfil, abort, delay or change a request by URL pattern)
* Page and element screenshots, a `Stable` option that waits for a settled picture, and pixel statistics for checking rendered canvases - WebGPU included - by colour shares, bounds and differences
* WebGPU launch control with adapter information, and observation of the page's audio contexts
* A check of a site's prerendered pages: `PrerenderCheck` opens every one and fails the test, with the application's own reason, when the application drew a page afresh, stopped or never attached to it
* Runner support for xUnit v3: `[PlayTestFact]` / `[PlayTestTheory]` with `[PlayTestBrowser]` for one result row per browser and a choice of failing or skipping when a browser is missing, `[PlayTestOrientation]` for landscape (1920x1080) or portrait (1080x1920) pages, command-line switches, environment variables and project properties for the run's preferences, headed mode with SlowMo, automatic failure screenshots and reports, and screenshot recording
* Chrome, Edge and Firefox on Windows, Linux and macOS; a call that needs something Firefox's protocol cannot do fails with a message that says so
* No Node.js: nothing here uses, needs or talks to it

## Sample Code

### Start the application once, and test a page

```csharp
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest;
using Xunit;
using static CodeBrix.WebPlatform.PlayTest.Assertions;

public sealed class AppFixture : IAsyncLifetime
{
    public PlayTestApplication Application { get; private set; }

    public async ValueTask InitializeAsync()
        => Application = await PlayTestApplication.LaunchAsync<MyApp.Api.Program>();

    public async ValueTask DisposeAsync() => await Application.DisposeAsync();
}

public sealed class SignInTests(AppFixture fixture) : IClassFixture<AppFixture>
{
    [PlayTestFact]
    [PlayTestBrowser(Browser.Chrome, Browser.Edge, Browser.Firefox)]
    public async Task Signing_in_shows_the_user_name()
    {
        var page = await fixture.Application.NewPageAsync();
        await page.GotoAsync("/sign-in");

        await page.GetByLabel("User name").FillAsync("alice");
        await page.GetByLabel("Password").FillAsync("alice-password");
        await page.GetByRole(AriaRole.Button, new() { Name = "Sign in" }).ClickAsync();

        await Expect(page.GetByTestId("user-name")).ToHaveTextAsync("Alice Example");
        await page.Context.CloseAsync();
    }
}
```

### Check a canvas statistically

```csharp
var canvas = page.GetByTestId("scene-canvas");
var picture = PixelStats.FromPng(await canvas.ScreenshotAsync(new() { Stable = true }));

picture.IsUniform.Should().BeFalse(picture.ToString());
picture.Coverage(PixelColor.Parse("#1E3A8A"), tolerance: 16).Should().BeGreaterThan(0.3);
```

### Stub a backend call

```csharp
await page.RouteAsync("**/api/items", route => route.FulfillAsync(new()
{
    Json = new[] { new { id = 1, name = "Stubbed" } },
}));
```

### Run the tests on another browser, headed and slowed down

```
dotnet test --project MyApp.PlayTests --browser firefox
CODEBRIX_PLAYTEST_SLOWMO=400 dotnet test --project MyApp.PlayTests --headed
```

## Documentation

The NuGet package includes `AGENT-README.txt`, a complete API reference and usage guide written for AI coding agents - point your agent at that file when it is writing code against this library.

A complete application with every kind of control and interaction, and its tests, is in the `samples/ControlGallery` folder:
https://github.com/ellisnet/CodeBrix.WebPlatform.PlayTest/tree/main/samples/ControlGallery

Additional sample code and usage examples are available in the `CodeBrix.WebPlatform.PlayTest.Tests` project:
https://github.com/ellisnet/CodeBrix.WebPlatform.PlayTest/tree/main/tests/CodeBrix.WebPlatform.PlayTest.Tests

Blueprints - how-to recipes drawn from the ControlGallery sample application and its tests, one file per topic, each with the code and the file it came from - start at `BLUEPRINTS-Index.md` in the repository:
https://github.com/ellisnet/CodeBrix.WebPlatform.PlayTest/blob/main/BLUEPRINTS-Index.md

## License

CodeBrix.WebPlatform.PlayTest is licensed under the Apache License 2.0 - see the
[LICENSE](https://github.com/ellisnet/CodeBrix.WebPlatform.PlayTest/blob/main/LICENSE) file.

For licensing and provenance information about the open source code included in
this package, see [THIRD-PARTY-NOTICES.txt](https://github.com/ellisnet/CodeBrix.WebPlatform.PlayTest/blob/main/THIRD-PARTY-NOTICES.txt).
