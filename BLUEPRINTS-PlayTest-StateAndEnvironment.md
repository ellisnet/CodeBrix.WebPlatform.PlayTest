# CodeBrix.WebPlatform.PlayTest Blueprints: PlayTest sign-in, browser storage and the environment

These recipes cover what the browser keeps and what the page sees of the
browser. The first group signs in through the page and checks a refused
sign-in, proves that a preference kept in localStorage survives a reload, reads,
adds and clears cookies including the HttpOnly session cookie, and saves a
signed-in state once so new contexts can start from it. The second group checks
the fixed viewport, device scale and light colour scheme every test starts
with, switches a page to the dark scheme, gives a context its own language,
time zone and permissions, and evaluates an expression in the page for the
values no element shows.

Reach for this file when a test depends on who is signed in or on what the
browser has stored, or when the result depends on the screen, the scheme, the
locale or a permission and must come out the same on every machine.

This file is one of the CodeBrix.WebPlatform.PlayTest blueprints. The [index](BLUEPRINTS-Index.md)
lists every recipe across all of the blueprint files and explains the
conventions the code blocks follow.

## Recipes in this file

- [Sign in through the page and check a refused sign-in](#sign-in-through-the-page-and-check-a-refused-sign-in)
- [Check that a preference survives a reload](#check-that-a-preference-survives-a-reload)
- [Read, add and clear cookies](#read-add-and-clear-cookies)
- [Start a new context from a saved sign-in state](#start-a-new-context-from-a-saved-sign-in-state)
- [Check the fixed viewport, scale and colour scheme](#check-the-fixed-viewport-scale-and-colour-scheme)
- [Switch the page to the dark colour scheme](#switch-the-page-to-the-dark-colour-scheme)
- [Give a context its own language, time zone and permissions](#give-a-context-its-own-language-time-zone-and-permissions)
- [Evaluate an expression in the page](#evaluate-an-expression-in-the-page)

## Related blueprints

- [BLUEPRINTS-PlayTest-SetupAndFixtures.md](BLUEPRINTS-PlayTest-SetupAndFixtures.md) - the sign-in step every class reuses, the second context, and portrait tests
- [BLUEPRINTS-PlayTest-NetworkAndRealTime.md](BLUEPRINTS-PlayTest-NetworkAndRealTime.md) - two signed-in users in a live chat
- [BLUEPRINTS-PlayTest-MakingPagesTestable.md](BLUEPRINTS-PlayTest-MakingPagesTestable.md) - the header line that says who is signed in, and the fixed demonstration users
- [BLUEPRINTS-ControlsAndBrowserBehaviours.md](BLUEPRINTS-ControlsAndBrowserBehaviours.md) - how the gallery's environment page reads what the browser reports

---

## Sign-in and what the browser keeps

### Sign in through the page and check a refused sign-in

**When you want this.** Authentication from the user's side: a wrong password is
refused with a message, a right one signs in, sign-out signs out.

**The shape.** Fill the sign-in form by label, click "Sign in", assert the alert
or the signed-in read-out; confirm with the backend's state.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/StateTests.cs
/// <summary>
/// The Sign-in and storage page: a refused and an accepted sign-in, signing out, a preference in localStorage, the
/// cookies the context holds (the HttpOnly session cookie included), adding and clearing cookies, and a saved sign-in
/// state that a new context starts from, as a string and as a file.
/// </summary>
[Collection(GalleryCollection.Name)]
public sealed class StateTests(GalleryFixture fixture) : ApplicationTests(fixture)
{
    [Fact]
    public async Task A_wrong_password_is_refused_with_a_message()
    {
        await Page.GotoAsync("/state");
        await Page.GetByLabel("User name").FillAsync("alice");
        await Page.GetByLabel("Password").FillAsync("not-her-password");

        await Page.GetByRole(AriaRole.Button, new() { Name = "Sign in" }).ClickAsync();

        await Expect(Page.GetByRole(AriaRole.Alert)).ToHaveTextAsync("The user name or password is wrong.");
        await Expect(Id("signed-in-as")).ToHaveTextAsync("Not signed in");
        (await BackendStateAsync()).GetProperty("signIns").GetArrayLength().Should().Be(0);
    }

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

**Watch for.** A reload keeps the user signed in: the session is a cookie, and
the page asks the backend who is signed in when it starts.

### Check that a preference survives a reload

**When you want this.** A setting the page keeps in the browser (localStorage)
must survive a reload and be clearable.

**The shape.** Change the setting through the UI, read the stored value with
`EvaluateAsync<string>("localStorage.getItem('...')")`, reload, assert the UI
shows it again.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/StateTests.cs
    [Fact]
    public async Task A_preference_is_kept_in_local_storage_across_a_reload()
    {
        await Page.GotoAsync("/state");
        await Expect(Id("preference-value")).ToHaveTextAsync("Preference: (none)");

        await Page.GetByRole(AriaRole.Group, new() { Name = "Favourite colour" }).GetByLabel("green").CheckAsync();
        await Expect(Id("preference-value")).ToHaveTextAsync("Preference: green");
        (await Page.EvaluateAsync<string>("localStorage.getItem('gallery.preference')")).Should().Be("green");

        await Page.ReloadAsync();
        await Expect(Id("preference-value")).ToHaveTextAsync("Preference: green");
        await Expect(Page.GetByRole(AriaRole.Radio, new() { Name = "green" })).ToBeCheckedAsync();

        await Page.GetByRole(AriaRole.Button, new() { Name = "Clear the preference" }).ClickAsync();
        await Expect(Id("preference-value")).ToHaveTextAsync("Preference: (none)");
    }
```

**Watch for.** Each test has a fresh context, so its localStorage starts empty;
no clean-up between tests is needed.

### Read, add and clear cookies

**When you want this.** Assertions on the cookies an application sets
(HttpOnly, path, SameSite), or a test that starts with a cookie or removes them.

**The shape.** `Context.CookiesAsync()` (or for given addresses) returns every
cookie, HttpOnly included; `AddCookiesAsync` adds cookies (each with `Url`, or
`Domain` and `Path`); `ClearCookiesAsync()` removes them (with optional filters).

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/StateTests.cs
    [Fact]
    public async Task CookiesAsync_shows_the_session_cookie_and_the_page_cookie()
    {
        await GallerySteps.SignInAsync(Page, GallerySteps.Alice);

        await Page.GetByRole(AriaRole.Button, new() { Name = "Set the page cookie" }).ClickAsync();

        await Expect(Id("page-cookies")).ToHaveTextAsync("Cookies visible to the page: gallery_page_cookie");
        var cookies = await Context.CookiesAsync();
        var session = cookies.Single(c => c.Name == "gallery_session");
        session.HttpOnly.Should().BeTrue();
        session.Path.Should().Be("/api");
        session.SameSite.Should().Be(SameSiteAttribute.Strict);
        var page = cookies.Single(c => c.Name == "gallery_page_cookie");
        page.Value.Should().Be("yes");
        page.HttpOnly.Should().BeFalse();
        (await Context.CookiesAsync(BaseUrl + "/api/auth/session")).Select(c => c.Name).Should().Contain("gallery_session");
    }

    [Fact]
    public async Task AddCookiesAsync_and_ClearCookiesAsync_change_what_the_page_sees()
    {
        await Context.AddCookiesAsync(new[] { new Cookie { Name = "added_by_test", Value = "1", Url = BaseUrl } });
        await Page.GotoAsync("/state");
        await Expect(Id("page-cookies")).ToHaveTextAsync("Cookies visible to the page: added_by_test");

        await GallerySteps.SignInAsync(Page, GallerySteps.Bob);
        await Context.ClearCookiesAsync();
        await Page.ReloadAsync();

        await Expect(Id("signed-in-as")).ToHaveTextAsync("Not signed in");
        await Expect(Id("page-cookies")).ToHaveTextAsync("Cookies visible to the page: (none)");
        (await Context.CookiesAsync()).Should().BeEmpty();
    }
```

**Watch for.**
- A cookie set without SameSite reads back as Lax on Chrome and Edge and as None
  on Firefox (each browser's default). The gallery's session cookie sets Strict
  itself.
- `CookiesAsync(url)` gives the cookies a request to that address would carry -
  the session cookie's path is `/api`.

### Start a new context from a saved sign-in state

**When you want this.** Many tests need a signed-in user; signing in through the
UI each time is slow. Save the state once and start new contexts from it.

**The shape.** `Context.StorageStateAsync()` returns (and with `Path` also
writes) the cookies and each origin's localStorage as JSON. A new context made
with `StorageState = json` or `StorageStatePath = path` has them in place before
its first page opens.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/StateTests.cs
    [Fact]
    public async Task A_new_context_starts_from_a_saved_sign_in_state()
    {
        await GallerySteps.SignInAsync(Page, GallerySteps.Alice);
        await Page.GetByLabel("blue").CheckAsync();
        await Expect(Id("preference-value")).ToHaveTextAsync("Preference: blue");

        var saved = await Context.StorageStateAsync();
        saved.Should().Contain("gallery_session").And.Contain("gallery.preference");

        var restored = await NewContextAsync(new() { StorageState = saved });
        var page = await restored.NewPageAsync();
        await page.GotoAsync("/state");

        await Expect(page.GetByTestId("signed-in-as")).ToHaveTextAsync("Signed in as alice");
        await Expect(page.GetByTestId("preference-value")).ToHaveTextAsync("Preference: blue");
    }

    [Fact]
    public async Task A_saved_sign_in_state_can_go_through_a_file()
    {
        var folder = Directory.CreateTempSubdirectory("control-gallery-");
        try
        {
            var path = Path.Combine(folder.FullName, "state.json");
            await GallerySteps.SignInAsync(Page, GallerySteps.Bob);
            await Context.StorageStateAsync(new() { Path = path });
            File.Exists(path).Should().BeTrue();

            var restored = await NewContextAsync(new() { StorageStatePath = path });
            var page = await restored.NewPageAsync();
            await page.GotoAsync("/network");

            await Expect(page.GetByTestId("header-user")).ToHaveTextAsync("Signed in as Bob Example");
            await Expect(page.GetByTestId("chat-as")).ToHaveTextAsync("Sending as bob");
        }
        finally
        {
            folder.Delete(true);
        }
    }
```

**Watch for.**
- `context.SetStorageStateAsync(path)` replaces an existing context's cookies and
  localStorage.
- The saved state holds a live session cookie: keep such files out of source
  control.

## What the page sees of the browser

### Check the fixed viewport, scale and colour scheme

**When you want this.** A test depends on the screen: layout breakpoints,
pixel sizes, the light or dark scheme. It must give the same answer on every
machine.

**The shape.** Every page PlayTest's application makes has a FIXED viewport at
device scale 1: 1920x1080 landscape (1080x1920 portrait), in the run's simulated
theme (light unless the run asks for dark). The gallery's Environment page shows
what the browser reports.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/EnvironmentTests.cs
/// <summary>
/// The Environment page and the emulation a test controls: the fixed landscape viewport, a change to portrait during
/// a test, the light and dark colour schemes (by emulation and from the start of a context), the language and time
/// zone of a context, granted permissions, and evaluating expressions in the page.
/// </summary>
[Collection(GalleryCollection.Name)]
public sealed class EnvironmentTests(GalleryFixture fixture) : ApplicationTests(fixture)
{
    [Fact]
    public async Task Every_test_starts_landscape_at_scale_1_in_the_light_scheme()
    {
        await Page.GotoAsync("/environment");

        await Expect(Id("viewport-size")).ToHaveTextAsync("Viewport: 1920x1080");
        await Expect(Id("orientation")).ToHaveTextAsync("Orientation: landscape");
        await Expect(Id("pixel-ratio")).ToHaveTextAsync("Device pixel ratio: 1");
        await Expect(Id("color-scheme")).ToHaveTextAsync("Colour scheme: light");
        await Expect(Id("scheme-swatch")).ToHaveCSSAsync("background-color", "rgb(255, 255, 255)");
        Page.ViewportSize.Width.Should().Be(1920);
        Page.ViewportSize.Height.Should().Be(1080);
    }

    [Fact]
    public async Task SetViewportSizeAsync_turns_the_page_to_portrait()
    {
        await Page.GotoAsync("/environment");
        await Expect(Id("orientation")).ToHaveTextAsync("Orientation: landscape");

        await Page.SetViewportSizeAsync(1080, 1920);

        await Expect(Id("viewport-size")).ToHaveTextAsync("Viewport: 1080x1920");
        await Expect(Id("orientation")).ToHaveTextAsync("Orientation: portrait");
        await Expect(Id("environment-changes")).Not.ToHaveTextAsync("Changes seen: 0");
    }
```

**Watch for.**
- The scheme a page sees never follows the desktop's own theme.
- `SetViewportSizeAsync(1080, 1920)` turns one page to portrait during a test;
  `[PlayTestOrientation]` makes a whole test portrait (see "Run a test in
  portrait" in BLUEPRINTS-PlayTest-SetupAndFixtures.md).

### Switch the page to the dark colour scheme

**When you want this.** The site follows `prefers-color-scheme`, and the dark
variant needs testing.

**The shape.** `Page.EmulateMediaAsync(new() { ColorScheme = ColorScheme.Dark })`
switches one page (and back with `Light`, or `ColorScheme.Null` for the
context's); a context made with `ColorScheme = ColorScheme.Dark` starts dark.
`ToHaveCSSAsync` checks the computed colour.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/EnvironmentTests.cs
    [Fact]
    public async Task EmulateMediaAsync_switches_the_whole_site_to_the_dark_scheme_and_back()
    {
        await Page.GotoAsync("/environment");
        await Expect(Id("color-scheme")).ToHaveTextAsync("Colour scheme: light");

        await Page.EmulateMediaAsync(new() { ColorScheme = ColorScheme.Dark });

        await Expect(Id("color-scheme")).ToHaveTextAsync("Colour scheme: dark");
        await Expect(Id("scheme-swatch")).ToHaveCSSAsync("background-color", "rgb(0, 0, 0)");
        (await Page.EvaluateAsync<bool>("matchMedia('(prefers-color-scheme: dark)').matches")).Should().BeTrue();

        await Page.EmulateMediaAsync(new() { ColorScheme = ColorScheme.Light });
        await Expect(Id("color-scheme")).ToHaveTextAsync("Colour scheme: light");
    }

    [Fact]
    public async Task A_context_can_start_in_the_dark_scheme()
    {
        var dark = await NewContextAsync(new() { ColorScheme = ColorScheme.Dark });
        var page = await dark.NewPageAsync();

        await page.GotoAsync("/environment");

        await Expect(page.GetByTestId("color-scheme")).ToHaveTextAsync("Colour scheme: dark");
        await Expect(page.GetByTestId("viewport-size")).ToHaveTextAsync("Viewport: 1920x1080");
    }
```

**Watch for.** `ColorScheme.NoPreference` works on Chrome and Edge; on Firefox it
fails with the capability message. The run-wide theme switch is `--theme dark`.

### Give a context its own language, time zone and permissions

**When you want this.** Localized formatting, time-zone-dependent display, or
features behind a browser permission (geolocation, notifications, the
clipboard).

**The shape.** Context options `Locale` ("de-DE": `navigator.language`, Intl
formatting, Accept-Language) and `TimezoneId` ("Europe/Berlin");
`Context.GrantPermissionsAsync(names)` and `ClearPermissionsAsync()`.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/EnvironmentTests.cs
    [Fact]
    public async Task A_context_can_have_its_own_language_and_time_zone()
    {
        var german = await NewContextAsync(new() { Locale = "de-DE", TimezoneId = "Europe/Berlin" });
        var page = await german.NewPageAsync();

        await page.GotoAsync("/environment");

        await Expect(page.GetByTestId("language")).ToHaveTextAsync("Language: de-DE");
        await Expect(page.GetByTestId("time-zone")).ToHaveTextAsync("Time zone: Europe/Berlin");
        await Expect(page.GetByTestId("fixed-date")).ToContainTextAsync("15. März 2026");
        await Expect(page.GetByTestId("fixed-date")).ToContainTextAsync("13:00:00");
    }

    [Fact]
    public async Task GrantPermissionsAsync_grants_a_permission_the_page_can_read()
    {
        await Context.GrantPermissionsAsync(new[] { "geolocation" });

        await Page.GotoAsync("/environment");

        await Expect(Id("permission-geolocation")).ToHaveTextAsync("geolocation: granted");

        await Context.ClearPermissionsAsync();
        await Page.ReloadAsync();
        await Expect(Id("permission-geolocation")).Not.ToHaveTextAsync("geolocation: granted");
    }
```

**Watch for.**
- An unknown time zone fails at `NewContextAsync`: "Invalid timezone ID: <id>".
  An unknown permission fails: "Unknown permission: <name>".
- After `ClearPermissionsAsync` the page sees "prompt" again only after a
  reload.
- Firefox applies a grant per origin and has no clipboard permissions (it needs
  none).

### Evaluate an expression in the page

**When you want this.** A value only the page knows - a browser property, a
storage entry, a media query - with no element showing it.

**The shape.** `Page.EvaluateAsync<T>(expression)`, or with a function text and
one argument; `locator.EvaluateAsync` gets the element, `EvaluateAllAsync` all
matches. Results convert to `T` through System.Text.Json; the untyped form
returns a `JsonElement?`.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/EnvironmentTests.cs
    [Fact]
    public async Task EvaluateAsync_runs_expressions_and_functions_in_the_page()
    {
        await Page.GotoAsync("/environment");
        await Expect(Id("viewport-size")).ToBeVisibleAsync();

        (await Page.EvaluateAsync<int>("1 + 2")).Should().Be(3);
        (await Page.EvaluateAsync<int>("window.innerWidth")).Should().Be(1920);
        (await Page.EvaluateAsync<string>("document.title")).Should().Be("Environment - Control Gallery");
        (await Page.EvaluateAsync<int>("value => value * 2", 21)).Should().Be(42);
        (await Page.EvaluateAsync("({ answer: 42 })")).Value.GetProperty("answer").GetInt32().Should().Be(42);
        (await Id("viewport-size").EvaluateAsync<string>("element => element.tagName")).Should().Be("P");
        var permissions = Page.Locator("[data-testid^='permission-']");
        await Expect(permissions).ToHaveCountAsync(4);
        (await permissions.EvaluateAllAsync<int>("elements => elements.length")).Should().Be(4);
    }
```

**Watch for.**
- It works under the application's strict Content-Security-Policy.
- Use arrow functions: a non-arrow `function () { return this; }` sees a
  different `this` on Chrome and Edge than on Firefox.
- A thrown error or rejected promise surfaces as `PlayTestException` with the
  page's message.
- Do not reach for it to read the frontend's model: the WebAssembly's state is
  not reachable from script. Let the page publish state as text or attributes
  instead (see "Test a canvas page through the state it publishes" in
  BLUEPRINTS-PlayTest-CanvasAudioAndEvidence.md).
