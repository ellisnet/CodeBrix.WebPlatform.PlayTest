# CodeBrix.WebPlatform.PlayTest Blueprints: PlayTest pages, locators, assertions and actions

These recipes cover the core of every browser test written with PlayTest:
opening an address of the application and checking the response, title and
address; following links and the browser's history; waiting for a page that
redirects or fills in late; finding elements the way a user and an assistive
technology do - by role and accessible name, text, label, placeholder,
alternative text, title or test id - and narrowing, filtering, chaining and
picking among several matches; telling hidden elements from missing ones and
reading values from an element. They then cover the retrying assertions on
text, attributes, classes, computed styles, roles, state, the page's title and
address, and the time limits behind them, and finally the basic actions -
click, double-click, right-click, hover, focus - with the readiness checks every
action waits for and the click options for counts, trial clicks, positions and
modifier keys.

Reach for this file when you write the body of a test, when a locator matches
too much or too little, when an assertion fails on a page that looks right, or
when you are tempted to add a fixed delay: the recipes show what the library
already waits for.

This file is one of the CodeBrix.WebPlatform.PlayTest blueprints. The [index](BLUEPRINTS-Index.md)
lists every recipe across all of the blueprint files and explains the
conventions the code blocks follow.

## Recipes in this file

- [Open a page and check the response, title and address](#open-a-page-and-check-the-response-title-and-address)
- [Follow links, go back and forward, and reload](#follow-links-go-back-and-forward-and-reload)
- [Wait for a page that moves on or loads late by itself](#wait-for-a-page-that-moves-on-or-loads-late-by-itself)
- [Run one test over every page of the application](#run-one-test-over-every-page-of-the-application)
- [Check the page-not-found route](#check-the-page-not-found-route)
- [Find elements by role and accessible name](#find-elements-by-role-and-accessible-name)
- [Find elements by their visible text](#find-elements-by-their-visible-text)
- [Find form fields by their label, placeholder, alternative text or title](#find-form-fields-by-their-label-placeholder-alternative-text-or-title)
- [Find elements by test id or CSS selector](#find-elements-by-test-id-or-css-selector)
- [Handle several matches: strict mode, First, Last and Nth](#handle-several-matches-strict-mode-first-last-and-nth)
- [Narrow a list with Filter](#narrow-a-list-with-filter)
- [Combine and chain locators](#combine-and-chain-locators)
- [Find headings, list items and table cells](#find-headings-list-items-and-table-cells)
- [Reach into an open shadow root](#reach-into-an-open-shadow-root)
- [Tell hidden elements from missing ones](#tell-hidden-elements-from-missing-ones)
- [Check disabled and read-only controls](#check-disabled-and-read-only-controls)
- [Read text, attributes and markup from an element](#read-text-attributes-and-markup-from-an-element)
- [Assert text with strings, regular expressions, lists and options](#assert-text-with-strings-regular-expressions-lists-and-options)
- [Assert attributes, classes, ids and computed styles](#assert-attributes-classes-ids-and-computed-styles)
- [Assert role, accessible name and state with options and Not](#assert-role-accessible-name-and-state-with-options-and-not)
- [Assert the page's title and address](#assert-the-pages-title-and-address)
- [Wait for an element to appear, go hidden or leave the page](#wait-for-an-element-to-appear-go-hidden-or-leave-the-page)
- [Give a locator a description for failure messages](#give-a-locator-a-description-for-failure-messages)
- [Control time limits and expect a timeout](#control-time-limits-and-expect-a-timeout)
- [Click, double-click and right-click a control](#click-double-click-and-right-click-a-control)
- [Hover to show a tooltip](#hover-to-show-a-tooltip)
- [Move the focus with FocusAsync and Tab](#move-the-focus-with-focusasync-and-tab)
- [Let actions wait for a control that is not ready yet](#let-actions-wait-for-a-control-that-is-not-ready-yet)
- [Use click options: a click count, a trial click, a position and modifier keys](#use-click-options-a-click-count-a-trial-click-a-position-and-modifier-keys)
- [Scroll an element into view, in the page or in a scrolling box](#scroll-an-element-into-view-in-the-page-or-in-a-scrolling-box)

## Related blueprints

- [BLUEPRINTS-PlayTest-SetupAndFixtures.md](BLUEPRINTS-PlayTest-SetupAndFixtures.md) - the fixture and base class that hand every test its page and the `Id` and `Expect` helpers used here
- [BLUEPRINTS-PlayTest-FormsKeyboardAndPointer.md](BLUEPRINTS-PlayTest-FormsKeyboardAndPointer.md) - form controls, typed keys, held keys, pointer positions and drags
- [BLUEPRINTS-PlayTest-MakingPagesTestable.md](BLUEPRINTS-PlayTest-MakingPagesTestable.md) - the names, roles, test ids and status lines on the page that these locators and assertions rely on
- [BLUEPRINTS-PlayTest-NetworkAndRealTime.md](BLUEPRINTS-PlayTest-NetworkAndRealTime.md) - waiting for backend calls rather than for elements
- [BLUEPRINTS-NotYetCovered.md](BLUEPRINTS-NotYetCovered.md) - the locator and assertion options no test here uses, and what PlayTest does not reach at all

---

## Opening pages and moving between them

### Open a page and check the response, title and address

**When you want this.** The first thing most tests do: open an address of the
application and make sure the right page is there.

**The shape.** `Page.GotoAsync(path)` resolves the path against the context's
base address (the application's), waits for the load event and returns the
main document's `IResponse`. Assertions on the page (`ToHaveTitleAsync`,
`ToHaveURLAsync`) and on elements then RETRY until the frontend has rendered.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/NavigationTests.cs
    [Fact]
    public async Task GotoAsync_answers_the_home_page_with_status_200()
    {
        var response = await Page.GotoAsync("/");

        response.Status.Should().Be(200);
        response.Ok.Should().BeTrue();
        (await response.HeaderValueAsync("content-security-policy")).Should().Contain("script-src 'self' 'wasm-unsafe-eval'");
        await Expect(Page).ToHaveTitleAsync("Home - Control Gallery");
        await Expect(Page).ToHaveURLAsync(BaseUrl + "/");
        await Expect(Id("site-name")).ToHaveTextAsync("Control Gallery");
    }

    [Fact]
    public async Task GotoAsync_waits_for_the_load_state_it_is_asked_for()
    {
        var response = await Page.GotoAsync("/locators", new() { WaitUntil = WaitUntilState.DOMContentLoaded });
        response.Status.Should().Be(200);

        await Page.WaitForLoadStateAsync(LoadState.Load);
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Locators");

        var markup = await Page.ContentAsync();
        markup.Should().Contain("<div id=\"main\"").And.Contain("data-testid=\"page-heading\"");
        Page.IsClosed.Should().BeFalse();
    }
```

**Watch for.**
- A WebPlatform frontend renders AFTER the load event (WebAssembly). Wait for what
  the user sees - the retrying assertions and the auto-waiting locators - not for
  load states. `WaitUntil` (`Load`, `DOMContentLoaded`, `NetworkIdle`, `Commit`)
  and `WaitForLoadStateAsync` are there when you need them.
- An HTTP error status (404, 500) is a COMPLETED navigation: the response is
  returned, nothing is thrown. Only an address that cannot be reached throws.
- `ToHaveURLAsync(string)` expects the exact address (a relative one is resolved
  against the base address); pass a `Regex` for a pattern.
- The response's headers are the real ones: the first test checks the backend's
  Content-Security-Policy, which holds because the backend runs in Production.
- `ContentAsync()` returns the page's current markup; `IsClosed` says whether the
  page was closed.

### Follow links, go back and forward, and reload

**When you want this.** You test the application's routing as a user moves
through it: navigation links, the browser's back and forward buttons, and a
reload that starts the page again.

**The shape.** Click links found by role inside the named navigation landmark,
then assert the address with a regular expression. `GoBackAsync`,
`GoForwardAsync` and `ReloadAsync` drive the browser's history.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/NavigationTests.cs
    [Fact]
    public async Task Navigation_link_changes_the_address_and_back_and_forward_follow_it()
    {
        await Page.GotoAsync("/");
        var navigation = Page.GetByRole(AriaRole.Navigation, new() { Name = "Main" });

        await navigation.GetByRole(AriaRole.Link, new() { Name = "Forms" }).ClickAsync();
        await Expect(Page).ToHaveURLAsync(new Regex("/forms$"));
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Forms");

        await navigation.GetByRole(AriaRole.Link, new() { Name = "Clipboard" }).ClickAsync();
        await Expect(Page).ToHaveURLAsync(new Regex("/clipboard$"));

        await Page.GoBackAsync();
        await Expect(Page).ToHaveURLAsync(new Regex("/forms$"));
        await Expect(Page).ToHaveTitleAsync("Forms - Control Gallery");

        await Page.GoForwardAsync();
        await Expect(Page).ToHaveURLAsync(new Regex("/clipboard$"));
        Page.Url.Should().Be(BaseUrl + "/clipboard");
    }

    [Fact]
    public async Task ReloadAsync_loads_the_same_page_again()
    {
        await Page.GotoAsync("/actions");
        await Id("increment").ClickAsync();
        await Expect(Id("counter-value")).ToHaveTextAsync("Count: 1");

        var response = await Page.ReloadAsync();

        response.Status.Should().Be(200);
        await Expect(Page).ToHaveURLAsync(BaseUrl + "/actions");
        await Expect(Id("counter-value")).ToHaveTextAsync("Count: 0");
    }
```

**Watch for.**
- `GoBackAsync`, `GoForwardAsync` and `ReloadAsync` return the response, or null
  when there is no such history entry or the move stayed in the document (a
  router's in-page move): assert the address and the page, not the response.
- A reload starts the frontend from scratch: the counter is back to 0. Use this
  to prove what is (and is not) kept across a reload (see "Check that a
  preference survives a reload" in BLUEPRINTS-PlayTest-StateAndEnvironment.md).
- `Page.Url` is the current address, read without waiting; prefer
  `Expect(Page).ToHaveURLAsync` where the address may still change.

### Wait for a page that moves on or loads late by itself

**When you want this.** A page redirects after a moment, or fills in once a
slow backend call answers, and the test must wait for that rather than guess
a delay.

**The shape.** `WaitForURLAsync` takes a glob (or a regular expression or a
predicate) and returns when the address matches. For a slow page, wait for a
marker element the page shows when everything has arrived, with a longer time
limit on that one assertion.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/NavigationTests.cs
    [Fact]
    public async Task Redirecting_page_moves_on_by_itself()
    {
        await Page.GotoAsync("/redirect");

        await Page.WaitForURLAsync("**/redirected");
        await Expect(Id("redirected-message")).ToHaveTextAsync("You were sent here by the redirecting page.");
        await Expect(Page).ToHaveTitleAsync("Redirected - Control Gallery");
    }

    [Fact]
    public async Task Slow_page_is_complete_once_the_backend_has_answered()
    {
        await Page.GotoAsync("/slow");

        await Expect(Id("slow-done")).ToBeVisibleAsync(new() { Timeout = 15000 });
        await Expect(Id("slow-data")).ToHaveTextAsync("Data: loaded after 1500 ms");
        await Expect(Id("slow-picture-state")).ToHaveTextAsync("Picture: loaded");
        await Expect(Page.GetByAltText("A picture the backend answers late")).ToBeVisibleAsync();
    }
```

**Watch for.**
- Glob rules: `*` matches anything but `/`, `**` anything, `{a,b}` either; `?`
  is a literal; relative globs use the base address.
- Pass `new() { Timeout = 15000 }` to the ONE assertion that may take longer,
  rather than raising every time limit. Assertions wait 5 s by default, actions
  and navigation 30 s.
- A page that publishes "done" (here `slow-done`) once ALL its data has arrived
  gives the test one thing to wait for; asserting each piece afterwards needs no
  more waiting.

**See also.** "Show a page's loading as text and say when everything is in" in
BLUEPRINTS-PlayTest-MakingPagesTestable.md (the slow page itself).

### Run one test over every page of the application

**When you want this.** Every page shares conventions (a title, one level-1
heading, a description, a highlighted navigation link) and one test should
check them all.

**The shape.** A plain xUnit `[Theory]` with one `[InlineData]` row per path and
title. Shared PlayTest code works the same in a theory; each row gets its own
fresh page from the base class.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/NavigationTests.cs
    [Theory]
    [InlineData("/locators", "Locators")]
    [InlineData("/actions", "Actions")]
    [InlineData("/forms", "Forms")]
    [InlineData("/input", "Keyboard and pointer")]
    [InlineData("/dialogs", "Dialogs and menus")]
    [InlineData("/files", "Files")]
    [InlineData("/clipboard", "Clipboard")]
    [InlineData("/network", "Network")]
    [InlineData("/state", "Sign-in and storage")]
    [InlineData("/environment", "Environment")]
    [InlineData("/popups", "Popups")]
    [InlineData("/canvas", "Canvas")]
    [InlineData("/audio", "Audio")]
    public async Task Every_page_has_its_title_heading_and_description(string path, string title)
    {
        await Page.GotoAsync(path);

        await Expect(Page).ToHaveTitleAsync(title + " - Control Gallery");
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync(title);
        await Expect(Id("page-description")).Not.ToBeEmptyAsync();
        await Expect(Page.GetByRole(AriaRole.Navigation, new() { Name = "Main" }).GetByRole(AriaRole.Link, new() { Name = title, Exact = true }))
            .ToContainClassAsync("font-semibold");
    }
```

The same idea checks the home page's list of links (count, first, last, nth):

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/NavigationTests.cs
    [Fact]
    public async Task Home_page_links_to_every_other_page()
    {
        await Page.GotoAsync("/");

        var pages = Page.GetByRole(AriaRole.List, new() { Name = "Pages" }).GetByRole(AriaRole.Link);
        await Expect(pages).ToHaveCountAsync(15);
        await Expect(pages.First).ToHaveTextAsync("Locators");
        await Expect(pages.Last).ToHaveTextAsync("Redirect");
        await Expect(pages.Nth(3)).ToHaveAttributeAsync("href", "/input");
    }
```

**Watch for.**
- `Exact = true` on the link's name keeps "Actions" from matching any other
  link whose name contains it.
- The navigation is found by its landmark role and accessible name
  (`AriaRole.Navigation`, "Main"): give each landmark a name in the page.
- To run a theory once per browser, use `[PlayTestTheory]` (see "Run one test on
  several browsers" in BLUEPRINTS-PlayTest-SetupAndFixtures.md).

**See also.** "Frame every page with its browser title, one level-1 heading and
a description" and "Drive the navigation, its test ids and the home page from
one table" in BLUEPRINTS-PlayTest-MakingPagesTestable.md (what the page gives
this test).

### Check the page-not-found route

**When you want this.** An address the router does not know must show the
application's own not-found page with a way back.

**The shape.** The backend serves the frontend for any address (status 200);
the frontend's catch-all route shows the not-found page. The test asserts the
page, not the status.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/NavigationTests.cs
    [Fact]
    public async Task Unknown_address_shows_the_page_not_found()
    {
        var response = await Page.GotoAsync("/no-such-page");

        response.Status.Should().Be(200);
        await Expect(Id("not-found-path")).ToHaveTextAsync("There is no page at /no-such-page.");
        await Page.GetByRole(AriaRole.Link, new() { Name = "Go to the home page" }).ClickAsync();
        await Expect(Page).ToHaveURLAsync(BaseUrl + "/");
    }
```

**Watch for.** The 200 status is the single-page application's: the backend
does not know the frontend's routes. A real 404 comes only from the API
addresses (see "Treat an HTTP error status as a response" in
BLUEPRINTS-PlayTest-NetworkAndRealTime.md).

## Finding elements

### Find elements by role and accessible name

**When you want this.** The most robust way to find a control: the way an
assistive technology announces it - its ROLE (button, link, checkbox, heading,
...) and its accessible NAME.

**The shape.** `GetByRole(AriaRole.X, new() { Name = ... })`. The name matches a
case-insensitive SUBSTRING with white space collapsed, unless `Exact = true`;
`NameRegex` takes a .NET regular expression. The name comes from the text, an
`aria-label` or a label, as the BROWSER computes it. Role options such as
`Pressed`, `Checked`, `Disabled`, `Expanded`, `Selected` and `Level` narrow the
match by state.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/LocatorTests.cs
    [Fact]
    public async Task GetByRole_name_matches_a_case_insensitive_substring_unless_exact()
    {
        await Page.GotoAsync("/locators");

        await Expect(Page.GetByRole(AriaRole.Button, new() { Name = "Save" })).ToHaveCountAsync(3);
        await Expect(Page.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true })).ToHaveAttributeAsync("data-testid", "save-exact");
        await Expect(Page.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^save$", RegexOptions.IgnoreCase) })).ToHaveCountAsync(2);

        await Page.GetByRole(AriaRole.Button, new() { Name = "Save as" }).ClickAsync();
        await Expect(Status).ToHaveTextAsync("Clicked: Save as");
    }

    [Fact]
    public async Task GetByRole_uses_the_accessible_name_with_white_space_collapsed_and_aria_label()
    {
        await Page.GotoAsync("/locators");

        var spaced = Page.GetByRole(AriaRole.Button, new() { Name = "Extra spaces", Exact = true });
        await Expect(spaced).ToHaveAccessibleNameAsync("Extra spaces");
        await Expect(spaced).ToHaveTextAsync("Extra spaces");

        var icon = Page.GetByRole(AriaRole.Button, new() { Name = "Close panel" });
        await Expect(icon).ToHaveTextAsync("X");
        await icon.ClickAsync();
        await Expect(Status).ToHaveTextAsync("Clicked: Close panel");
    }

    [Fact]
    public async Task GetByRole_pressed_finds_a_toggle_button_by_its_state()
    {
        await Page.GotoAsync("/locators");
        var bold = Page.GetByRole(AriaRole.Button, new() { Name = "Bold" });
        await Expect(bold).ToHaveAttributeAsync("aria-pressed", "false");

        await bold.ClickAsync();

        await Expect(Page.GetByRole(AriaRole.Button, new() { Name = "Bold", Pressed = true })).ToBeVisibleAsync();
        await Expect(Page.GetByRole(AriaRole.Button, new() { Name = "Bold", Pressed = false })).ToHaveCountAsync(0);
        await Expect(Status).ToHaveTextAsync("Bold: true");
    }
```

What the page gives the icon button - text "X", name "Close panel":

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/locators.rs
                    button { class: BUTTON, "data-testid": "icon-button", "aria-label": "Close panel", onclick: click("Close panel"), "X" }
```

**Watch for.**
- "Save" matches "Save", "Save as" and "save" (three buttons); `Exact = true`
  matches only the whole name with its case. Choose `Exact` whenever a name is
  the start of another.
- Role queries leave hidden elements out (see "Tell hidden elements from missing
  ones").
- On Firefox a substring, any-case or regular-expression name is matched in two
  steps; an element whose name the library and the browser compute differently
  is then not found - use `Exact = true` there (AGENT-README.txt, WHAT FIREFOX
  CANNOT DO).

### Find elements by their visible text

**When you want this.** Non-interactive content - a message, a paragraph, a
label-less piece of text - that has no role worth naming.

**The shape.** `GetByText(text)` matches a case-insensitive substring with white
space collapsed; `Exact = true` asks for the whole text with its case; a
`Regex` matches a pattern. Text split across nested elements still matches.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/LocatorTests.cs
    [Fact]
    public async Task GetByText_matches_substrings_exact_text_and_regular_expressions()
    {
        await Page.GotoAsync("/locators");

        await Expect(Page.GetByText("Hello, gallery")).ToBeVisibleAsync();
        await Expect(Page.GetByText("hello, GALLERY")).ToBeVisibleAsync();
        await Expect(Page.GetByText("hello, GALLERY", new() { Exact = true })).ToHaveCountAsync(0);
        await Expect(Page.GetByText(new Regex(@"Unique text \d+"))).ToHaveTextAsync("Unique text 42");
        await Expect(Page.GetByText("Nested bold text")).ToHaveAttributeAsync("data-testid", "text-nested");
    }
```

**Watch for.** Prefer `GetByRole` for controls: text changes with wording and
translations, roles and names are part of the page's accessibility contract.

### Find form fields by their label, placeholder, alternative text or title

**When you want this.** Input fields, pictures and titled elements, found the
way a user finds them: by the words next to them.

**The shape.** `GetByLabel` matches a `<label for>`, a wrapping `<label>`,
`aria-label` and `aria-labelledby`. `GetByPlaceholder`, `GetByAltText` and
`GetByTitle` match the `placeholder`, `alt` and `title` attributes (substring,
case-insensitive, unless `Exact`).

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/LocatorTests.cs
    [Fact]
    public async Task GetByLabel_finds_inputs_labelled_four_ways()
    {
        await Page.GotoAsync("/locators");

        await Page.GetByLabel("First name").FillAsync("Ada");
        await Page.GetByLabel("Last name").FillAsync("Lovelace");
        await Page.GetByLabel("Search query").FillAsync("engines");
        await Page.GetByLabel("City").FillAsync("London");

        await Expect(Id("label-for")).ToHaveValueAsync("Ada");
        await Expect(Id("label-wrapping")).ToHaveValueAsync("Lovelace");
        await Expect(Page.GetByRole(AriaRole.Searchbox, new() { Name = "Search query" })).ToHaveValueAsync("engines");
        await Expect(Id("label-labelledby")).ToHaveValueAsync("London");
    }

    [Fact]
    public async Task GetByPlaceholder_GetByAltText_and_GetByTitle_find_their_elements()
    {
        await Page.GotoAsync("/locators");

        await Page.GetByPlaceholder("Type a nickname").FillAsync("Countess");
        await Expect(Id("placeholder-input")).ToHaveValueAsync("Countess");

        var picture = Page.GetByAltText("Gallery picture: a blue square");
        await Expect(picture).ToHaveAttributeAsync("width", "64");
        await Expect(Page.GetByRole(AriaRole.Img, new() { Name = "Gallery picture: a blue square with an orange circle" })).ToBeVisibleAsync();

        await Expect(Page.GetByTitle("A title attribute")).ToHaveTextAsync("Text with a title");
    }
```

The four kinds of label on the page:

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/locators.rs
            Section { title: "Labels", id: "labels-section",
                div { class: "flex flex-col gap-2",
                    div {
                        label { r#for: "first-name", class: "mr-2", "First name" }
                        input { id: "first-name", class: INPUT, "data-testid": "label-for", r#type: "text" }
                    }
                    label { class: "flex items-center gap-2",
                        "Last name"
                        input { class: INPUT, "data-testid": "label-wrapping", r#type: "text" }
                    }
                    input { class: INPUT, "data-testid": "label-aria", "aria-label": "Search query", r#type: "search" }
                    div {
                        span { id: "city-label", class: "mr-2", "City" }
                        input { class: INPUT, "data-testid": "label-labelledby", "aria-labelledby": "city-label", r#type: "text" }
                    }
                }
```

**Watch for.** A field with only a placeholder has no label: `GetByLabel` will
not find it. Give every field a real label; tests and screen readers both
benefit.

### Find elements by test id or CSS selector

**When you want this.** An element has no useful role or text (a read-out line,
a canvas, a container), or you want a locator that survives wording changes.

**The shape.** `GetByTestId("x")` finds `data-testid="x"` exactly (or by a
`Regex`). `Page.Locator("css")` takes a CSS selector (a `css=` prefix is
accepted).

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/LocatorTests.cs
    [Fact]
    public async Task GetByTestId_and_css_locators_find_their_elements()
    {
        await Page.GotoAsync("/locators");

        await Expect(Page.GetByTestId("by-test-id")).ToHaveTextAsync("Found by test id");
        await Expect(Page.GetByTestId(new Regex("^by-test"))).ToHaveCountAsync(1);
        await Expect(Page.Locator("#css-target-id")).ToHaveTextAsync("Found by CSS");
        await Expect(Page.Locator(".css-target")).ToHaveIdAsync("css-target-id");
        await Expect(Page.Locator("css=div.css-target")).ToHaveClassAsync("css-target");
        await Expect(Page.Locator("[data-testid='names-section'] button")).ToHaveCountAsync(6);
    }
```

**Watch for.**
- SELECTOR STRINGS ARE CSS ONLY: `text=`, `xpath=`, `>>` and CSS extensions such
  as `:has-text()` or `:visible` fail with a message. Use the `GetBy...`
  locators, `Filter` and chaining instead.
- The test id attribute is `data-testid` unless
  `playTest.Selectors.SetTestIdAttribute("data-test")` changes it (for locators
  made afterwards).
- A CSS selector is matched in the document and in each open shadow root, but
  its parts must lie in one tree: it never spans a shadow boundary (see "Reach
  into an open shadow root").

### Handle several matches: strict mode, First, Last and Nth

**When you want this.** A locator matches more than one element (three
"Duplicate" buttons) and you need to act on one, or count them all.

**The shape.** Locators are STRICT: an action or a single-element read fails AT
ONCE - not after the time limit - when several elements match, with "strict
mode violation" and the matches listed. `First`, `Last` and `Nth(i)` pick one;
`CountAsync`, `AllAsync` and the `All...` reads work on all of them.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/LocatorTests.cs
    [Fact]
    public async Task Several_matches_break_strict_mode_until_first_last_or_nth_picks_one()
    {
        await Page.GotoAsync("/locators");
        var duplicates = Page.GetByRole(AriaRole.Button, new() { Name = "Duplicate" });
        await Expect(duplicates).ToHaveCountAsync(3);
        (await duplicates.CountAsync()).Should().Be(3);

        Func<Task> click = () => duplicates.ClickAsync();
        await click.Should().ThrowAsync<PlayTestException>().WithMessage("*strict mode violation*");

        await duplicates.First.ClickAsync();
        await Expect(Status).ToHaveTextAsync("Clicked: Duplicate 1");
        await duplicates.Last.ClickAsync();
        await Expect(Status).ToHaveTextAsync("Clicked: Duplicate 3");
        await duplicates.Nth(1).ClickAsync();
        await Expect(Status).ToHaveTextAsync("Clicked: Duplicate 2");
    }
```

**Watch for.**
- `Nth` counts from 0; a negative index counts from the end.
- Strictness is a feature: a test that silently clicked the first of several
  buttons would pass for the wrong reason. Narrow the locator (by name, by
  filter, by chaining from a container) before reaching for `First`.
- The page's selector shortcuts (`Page.ClickAsync("css")` and friends) take the
  FIRST match instead (see "Use the page's selector shortcuts" in
  BLUEPRINTS-PlayTest-FormsKeyboardAndPointer.md).

### Narrow a list with Filter

**When you want this.** A list of similar items (product cards, rows) and the
test wants the one with certain text or a certain child.

**The shape.** `locator.Filter(new() { ... })` keeps the matches that have
(`HasText`, `HasTextRegex`, `Has`) or do not have (`HasNotText`, `HasNot`) the
text or the inner element; `Visible = true` keeps visible ones. The result is a
locator, so it chains on.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/LocatorTests.cs
    [Fact]
    public async Task Filter_by_text_and_by_child_picks_one_card()
    {
        await Page.GotoAsync("/locators");
        var cards = Page.GetByRole(AriaRole.List, new() { Name = "Products" }).GetByRole(AriaRole.Listitem);
        await Expect(cards).ToHaveCountAsync(3);

        await cards.Filter(new() { HasText = "Banana" }).GetByRole(AriaRole.Button, new() { Name = "Add to cart" }).ClickAsync();
        await Expect(Status).ToHaveTextAsync("Clicked: Add to cart (Banana)");

        await cards.Filter(new() { Has = Page.GetByRole(AriaRole.Heading, new() { Name = "Cherry" }) }).GetByRole(AriaRole.Button).ClickAsync();
        await Expect(Status).ToHaveTextAsync("Clicked: Add to cart (Cherry)");

        await Expect(cards.Filter(new() { HasTextRegex = new Regex(@"Price [13]\.00") })).ToHaveCountAsync(2);
        await Expect(cards.Filter(new() { HasNotText = "Apple" })).ToHaveCountAsync(2);
        await Expect(cards.Filter(new() { HasNot = Page.GetByText("Price 0.50") })).ToHaveCountAsync(2);
        await Expect(Page.GetByTestId("product-card").Filter(new() { HasText = "Apple" }).GetByRole(AriaRole.Heading)).ToHaveTextAsync("Apple");
    }
```

The cards the page renders:

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/locators.rs
                ul { class: "grid grid-cols-3 gap-2", "aria-label": "Products",
                    for (name, price) in [("Apple", "1.00"), ("Banana", "0.50"), ("Cherry", "3.00")] {
                        li { key: "{name}", class: "rounded border border-slate-300 p-2 dark:border-slate-700", "data-testid": "product-card",
                            h3 { class: "font-semibold", "{name}" }
                            p { "Price {price}" }
                            button {
                                class: BUTTON,
                                "data-testid": "add-to-cart-{name}",
                                onclick: move |_| note(log, format!("Clicked: Add to cart ({name})")),
                                "Add to cart"
                            }
                        }
                    }
                }
```

**Watch for.** `Has` and `HasNot` take a locator that is matched INSIDE each
candidate: `Page.GetByRole(AriaRole.Heading, ...)` here means "a card that holds
this heading", not a heading anywhere on the page.

### Combine and chain locators

**When you want this.** One condition is not enough (a button AND that test id),
either of two elements may be there, or an element is to be looked for only
inside a container.

**The shape.** `a.And(b)` matches elements both match; `a.Or(b)` matches
either; `container.Locator(other)` and `container.GetBy...` look inside the
container.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/LocatorTests.cs
    [Fact]
    public async Task And_Or_and_chained_locators_combine()
    {
        await Page.GotoAsync("/locators");

        await Expect(Page.GetByRole(AriaRole.Button).And(Page.GetByTestId("save-as"))).ToHaveTextAsync("Save as");
        await Expect(Page.GetByTestId("no-such-element").Or(Page.GetByTestId("save-exact"))).ToHaveTextAsync("Save");
        await Expect(Id("css-section").Locator(Page.GetByText("Found by CSS"))).ToBeVisibleAsync();
        await Expect(Id("css-section").GetByTestId("by-test-id")).ToHaveTextAsync("Found by test id");
        await Expect(Id("names-section").GetByRole(AriaRole.Button)).ToHaveCountAsync(6);
    }
```

**Watch for.** `Or` is the way to wait for "one of two outcomes" - for example a
drawn canvas or its fallback message (see "Test a canvas page through the
state it publishes" in BLUEPRINTS-PlayTest-CanvasAudioAndEvidence.md). If both can be present at once, the strict rule applies.

### Find headings, list items and table cells

**When you want this.** Structured content: the page's headings, a list's
entries, a table's rows, columns and cells.

**The shape.** `GetByRole(AriaRole.Heading, new() { Level = n })` per level;
`AriaRole.List` + `AriaRole.Listitem` for lists; `AriaRole.Table`, `Row`,
`Columnheader`, `Cell` for tables. A list assertion (`ToHaveTextAsync(new[] {...})`)
checks every match in order.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/LocatorTests.cs
    [Fact]
    public async Task GetByRole_level_finds_headings_of_each_level()
    {
        await Page.GotoAsync("/locators");

        await Expect(Page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Locators");
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Level = 2, Name = "Level two heading" })).ToHaveAttributeAsync("data-testid", "heading-2");
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Level = 3, Name = "Level three heading" })).ToBeVisibleAsync();
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Level = 4 })).ToHaveTextAsync("Level four heading");
        await Expect(Id("heading-3")).ToHaveRoleAsync(AriaRole.Heading);
    }

    [Fact]
    public async Task List_items_read_as_a_list_of_texts()
    {
        await Page.GotoAsync("/locators");
        var fruits = Page.GetByRole(AriaRole.List, new() { Name = "Fruits" }).GetByRole(AriaRole.Listitem);

        await Expect(fruits).ToHaveTextAsync(new[] { "Apple", "Banana", "Cherry" });
        await Expect(fruits).ToContainTextAsync(new[] { "Ban", "Che" });
        (await fruits.AllTextContentsAsync()).Should().Equal("Apple", "Banana", "Cherry");
        (await fruits.AllInnerTextsAsync()).Should().Equal("Apple", "Banana", "Cherry");
        (await fruits.AllAsync()).Should().HaveCount(3);
    }

    [Fact]
    public async Task Table_rows_cells_and_column_headers_are_found_by_role()
    {
        await Page.GotoAsync("/locators");
        var table = Page.GetByRole(AriaRole.Table, new() { Name = "Scores" });

        await Expect(table.GetByRole(AriaRole.Row)).ToHaveCountAsync(4);
        await Expect(table.GetByRole(AriaRole.Columnheader)).ToHaveTextAsync(new[] { "Name", "Score" });
        await Expect(table.GetByRole(AriaRole.Row).Filter(new() { HasText = "Grace" }).GetByRole(AriaRole.Cell).Nth(1)).ToHaveTextAsync("9");
        await Expect(table.GetByRole(AriaRole.Cell, new() { Name = "Linus" })).ToBeVisibleAsync();
    }
```

**Watch for.**
- `ToHaveTextAsync(string[])` expects exactly those texts in that order;
  `ToContainTextAsync(string[])` expects an ordered subsequence.
- Name lists and tables (`aria-label`) so a page with several of them stays
  addressable by role.

### Reach into an open shadow root

**When you want this.** Part of the page lives in a shadow root (a web
component, or one made from Rust through web-sys as here).

**The shape.** The `GetBy...` locators find elements inside OPEN shadow roots
without anything extra. A CSS selector is matched in the document and in each
open shadow root, so `[data-testid='shadow-text']` finds an element inside
one; `page.Locator("#host").Locator("button")` reaches into a host's root.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/LocatorTests.cs
    [Fact]
    public async Task Locators_reach_into_an_open_shadow_root()
    {
        await Page.GotoAsync("/locators");

        await Page.GetByRole(AriaRole.Button, new() { Name = "Shadow button" }).ClickAsync();
        await Expect(Status).ToHaveTextAsync("Clicked: Shadow button");
        await Expect(Page.Locator("[data-testid='shadow-text']")).ToContainTextAsync("Text inside the shadow root");
        await Expect(Page.GetByTestId("shadow-button")).ToHaveTextAsync("Shadow button");
    }
```

**Watch for.** One CSS selector cannot span the shadow boundary: its parts
must all lie in one tree, so `#shadow-host span` matches nothing. Chain from the host
(`page.Locator("#host").Locator("button")`) or use the `GetBy...` locators.
Only open shadow roots are reached.

### Tell hidden elements from missing ones

**When you want this.** A test must prove something is NOT shown - hidden by
`display`, by `visibility`, or not in the page at all - and that hidden
controls are left out of what a user can reach.

**The shape.** `ToBeHiddenAsync` / `Not.ToBeVisibleAsync` hold for hidden and
for missing elements; `ToBeAttachedAsync` tells "in the page" from "not in the
page". Role queries leave hidden elements out unless `IncludeHidden = true`;
`Filter(new() { Visible = true })` does the same for any locator.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/LocatorTests.cs
    [Fact]
    public async Task Hidden_elements_are_hidden_and_left_out_of_role_queries_unless_asked_for()
    {
        await Page.GotoAsync("/locators");

        await Expect(Id("hidden-display")).ToBeHiddenAsync();
        await Expect(Id("hidden-display")).ToBeAttachedAsync();
        await Expect(Id("hidden-visibility")).Not.ToBeVisibleAsync();
        (await Id("hidden-visibility").IsHiddenAsync()).Should().BeTrue();
        await Expect(Page.GetByRole(AriaRole.Button, new() { Name = "Hidden by display" })).ToHaveCountAsync(0);
        await Expect(Page.GetByRole(AriaRole.Button, new() { Name = "Hidden by display", IncludeHidden = true })).ToHaveCountAsync(1);
        await Expect(Page.Locator("button").Filter(new() { HasText = "Hidden by" })).ToHaveCountAsync(2);
        await Expect(Page.Locator("button").Filter(new() { HasText = "Hidden by", Visible = true })).ToHaveCountAsync(0);
        await Expect(Page.GetByText("Hidden from assistive technology")).ToBeVisibleAsync();
        await Expect(Page.GetByTestId("no-such-element")).Not.ToBeAttachedAsync();
    }
```

**Watch for.**
- A missing element fails most assertions, also with `Not`; the presence and
  visibility assertions (`ToBeHiddenAsync`, `Not.ToBeVisibleAsync`,
  `ToBeAttachedAsync(new() { Attached = false })`, `Not.ToBeInViewportAsync`)
  decide by themselves.
- `IncludeHidden = true` fails on Firefox with "Finding elements by role
  including hidden ones is not supported on Firefox; this test cannot pass on
  Firefox." (this shared test is one of those that fail there by design).
- `aria-hidden` content is still VISIBLE to the eye: `GetByText` finds it and
  `ToBeVisibleAsync` holds.

### Check disabled and read-only controls

**When you want this.** A control must be present but unusable - a disabled
button, a read-only field.

**The shape.** `ToBeDisabledAsync` / `ToBeEnabledAsync` and
`ToBeEditableAsync` (with `Not`) assert the state with retries; `IsEnabledAsync`,
`IsDisabledAsync` and `IsEditableAsync` read it once. The role option
`Disabled = true` finds a control only in that state.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/LocatorTests.cs
    [Fact]
    public async Task Disabled_and_read_only_controls_report_their_state()
    {
        await Page.GotoAsync("/locators");

        var disabled = Page.GetByRole(AriaRole.Button, new() { Name = "Disabled action", Disabled = true });
        await Expect(disabled).ToBeDisabledAsync();
        (await disabled.IsEnabledAsync()).Should().BeFalse();
        (await disabled.IsDisabledAsync()).Should().BeTrue();

        var readOnly = Page.GetByRole(AriaRole.Textbox, new() { Name = "Read only field" });
        await Expect(readOnly).ToBeEnabledAsync();
        await Expect(readOnly).Not.ToBeEditableAsync();
        (await readOnly.IsEditableAsync()).Should().BeFalse();
        await Expect(readOnly).ToHaveValueAsync("Read only value");
        (await readOnly.InputValueAsync()).Should().Be("Read only value");
    }
```

**Watch for.** A read-only field is ENABLED but not editable: assert both when
both matter.

### Read text, attributes and markup from an element

**When you want this.** A value to compute with (parse a number, compare with a
hash) rather than a state to wait for.

**The shape.** `TextContentAsync`, `InnerTextAsync`, `InnerHTMLAsync`,
`GetAttributeAsync` (null when the attribute is absent), `InputValueAsync`,
`IsVisibleAsync` and the other `Is...` reads return the value at that moment;
assert it with the value-assertion library.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/LocatorTests.cs
    [Fact]
    public async Task Read_methods_return_text_attributes_and_markup()
    {
        await Page.GotoAsync("/locators");
        var nested = Id("text-nested");

        (await nested.TextContentAsync()).Should().Be("Nested bold text");
        (await nested.InnerTextAsync()).Should().Be("Nested bold text");
        (await nested.InnerHTMLAsync()).Should().Contain("<strong>bold</strong>");
        (await Id("gallery-picture").GetAttributeAsync("alt")).Should().Be("Gallery picture: a blue square with an orange circle");
        (await Id("gallery-picture").GetAttributeAsync("no-such-attribute")).Should().BeNull();
        (await nested.IsVisibleAsync()).Should().BeTrue();
        (await Id("hidden-display").IsVisibleAsync()).Should().BeFalse();
    }
```

**Watch for.** A read does not retry: use it after a retrying assertion has
established the state, or use the retrying assertion itself
(`ToHaveTextAsync`, `ToHaveAttributeAsync`) when the value may still change.

## Asserting what the page shows

### Assert text with strings, regular expressions, lists and options

**When you want this.** Every check of what an element says.

**The shape.** `ToHaveTextAsync` (the whole text) and `ToContainTextAsync` (a
part) take a string, a .NET `Regex`, or an array for a list of elements, and
options `IgnoreCase` and `UseInnerText` (rendered text). Text is compared with
white space collapsed. Every assertion RETRIES until it holds or its time limit
runs out.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/AssertionTests.cs
/// <summary>
/// The retrying assertions in their less common forms - regular expressions, lists, options and Not - and waiting for
/// an element's state with WaitForAsync, on the Locators and Actions pages.
/// </summary>
[Collection(GalleryCollection.Name)]
public sealed class AssertionTests(GalleryFixture fixture) : ApplicationTests(fixture)
{
    [Fact]
    public async Task Text_assertions_take_strings_regular_expressions_lists_and_options()
    {
        await Page.GotoAsync("/locators");
        var hello = Id("text-hello");

        await Expect(hello).ToHaveTextAsync(new Regex("^Hello, \\w+$"));
        await Expect(hello).ToHaveTextAsync("HELLO, GALLERY", new() { IgnoreCase = true });
        await Expect(hello).ToContainTextAsync("gallery");
        await Expect(hello).ToContainTextAsync(new Regex("gal+ery"));
        await Expect(hello).ToContainTextAsync("Hello", new() { UseInnerText = true });
        await Expect(hello).Not.ToHaveTextAsync("Hello");
        await Expect(hello).Not.ToContainTextAsync("Goodbye");
        await Expect(Page.GetByRole(AriaRole.List, new() { Name = "Fruits" }).GetByRole(AriaRole.Listitem))
            .ToHaveTextAsync(new[] { new Regex("^A"), new Regex("^B"), new Regex("^C") });
        await Expect(Page.GetByRole(AriaRole.List, new() { Name = "Fruits" }).GetByRole(AriaRole.Listitem))
            .ToContainTextAsync(new[] { new Regex("pp"), new Regex("err") });
    }
```

**Watch for.**
- `ToHaveTextAsync("Hello")` fails for "Hello, gallery": a string means the whole
  text. Use `ToContainTextAsync` for a part.
- A list form checks every match: exact count and order for `ToHaveTextAsync`,
  an ordered subsequence for `ToContainTextAsync`.
- Assert VALUES (a number you computed, a JSON property) with the value-assertion
  library (`Should()`); assert UI STATE with the retrying `Expect`.

### Assert attributes, classes, ids and computed styles

**When you want this.** A check of an element's markup or look that is not its
text: an attribute value, a CSS class, the id, a computed style.

**The shape.** `ToHaveAttributeAsync`, `ToHaveClassAsync` (the whole class
attribute), `ToContainClassAsync` (some classes, any order), `ToHaveIdAsync`
and `ToHaveCSSAsync` (the COMPUTED value) take strings or regular expressions;
the class assertions take a list, one entry per matched element.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/AssertionTests.cs
    [Fact]
    public async Task Attribute_class_id_and_css_assertions_take_regular_expressions_and_lists()
    {
        await Page.GotoAsync("/locators");
        var target = Page.Locator(".css-target");
        var save = Id("save-exact");

        await Expect(target).ToHaveIdAsync(new Regex("^css-target"));
        await Expect(target).ToHaveClassAsync(new Regex("css-"));
        await Expect(Page.Locator("#css-target-id, [data-testid='by-test-id']")).ToHaveClassAsync(new[] { "", "css-target" });
        await Expect(save).ToContainClassAsync("rounded-md");
        await Expect(save).ToContainClassAsync("text-sm rounded-md");
        await Expect(Page.Locator("[data-testid='save-exact'], [data-testid='save-as']")).ToContainClassAsync(new[] { "rounded-md", "bg-sky-700" });
        await Expect(save).Not.ToContainClassAsync("hidden");
        await Expect(save).ToHaveAttributeAsync("data-testid", new Regex("^save-"));
        await Expect(save).Not.ToHaveAttributeAsync("data-testid", "save-as");
        await Expect(save).ToHaveCSSAsync("cursor", new Regex("^(default|pointer)$"));
        await Expect(Id("hidden-display")).ToHaveCSSAsync("display", "none");
    }
```

**Watch for.**
- Computed styles come back in the browser's form: colours as `rgb(...)`, sizes
  in `px` (see the colour-scheme tests).
- Asserting Tailwind classes ties a test to styling; prefer assertions on what
  the user sees, and keep class checks for state that is only expressed by a
  class (here the highlighted navigation link, `font-semibold`).

### Assert role, accessible name and state with options and Not

**When you want this.** Accessibility and state checks: the role and name an
element announces, whether it is enabled, editable, visible, attached, empty or
fully in the viewport - and their negations.

**The shape.** `ToHaveRoleAsync`, `ToHaveAccessibleNameAsync`, and the state
assertions with their option forms (`Enabled = false`, `Editable = false`,
`Visible = false`, `Attached = false`, `Ratio = 1`) or `Not`.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/AssertionTests.cs
    [Fact]
    public async Task Role_name_count_and_state_assertions_take_options_and_Not()
    {
        await Page.GotoAsync("/locators");

        await Expect(Id("icon-button")).ToHaveRoleAsync(AriaRole.Button);
        await Expect(Id("icon-button")).ToHaveAccessibleNameAsync(new Regex("close", RegexOptions.IgnoreCase));
        await Expect(Id("icon-button")).ToHaveAccessibleNameAsync("CLOSE PANEL", new() { IgnoreCase = true });
        await Expect(Page.GetByRole(AriaRole.Button, new() { Name = "Duplicate" })).Not.ToHaveCountAsync(2);
        await Expect(Id("disabled-button")).Not.ToBeEnabledAsync();
        await Expect(Id("disabled-button")).ToBeEnabledAsync(new() { Enabled = false });
        await Expect(Id("readonly-input")).ToBeEditableAsync(new() { Editable = false });
        await Expect(Id("hidden-display")).ToBeVisibleAsync(new() { Visible = false });
        await Expect(Id("no-such-element")).ToBeAttachedAsync(new() { Attached = false });
        await Expect(Id("label-for")).ToBeEmptyAsync();
        await Expect(Id("text-hello")).Not.ToBeEmptyAsync();
        await Expect(Id("text-hello")).ToBeInViewportAsync(new() { Ratio = 1 });
    }
```

**Watch for.**
- An option form and `Not` say the same thing: `Not.ToBeEnabledAsync()` and
  `ToBeEnabledAsync(new() { Enabled = false })`.
- `ToHaveAccessibleNameAsync` with a regular expression or `IgnoreCase` fails on
  Firefox with the capability message; an exact name works there.

### Assert the page's title and address

**When you want this.** A check of where the browser is and what the tab says.

**The shape.** `Expect(Page).ToHaveTitleAsync` and `ToHaveURLAsync` take a
string or a `Regex`, options such as `IgnoreCase`, and `Not`. `TitleAsync()`
reads the title once.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/AssertionTests.cs
    [Fact]
    public async Task Page_assertions_take_regular_expressions_options_and_Not()
    {
        await Page.GotoAsync("/locators");

        await Expect(Page).ToHaveTitleAsync(new Regex("^Locators - "));
        await Expect(Page).Not.ToHaveTitleAsync("Home - Control Gallery");
        await Expect(Page).ToHaveURLAsync(new Regex("/locators$"));
        await Expect(Page).ToHaveURLAsync((BaseUrl + "/LOCATORS").ToUpperInvariant(), new() { IgnoreCase = true });
        await Expect(Page).Not.ToHaveURLAsync(new Regex("/forms$"));
        (await Page.TitleAsync()).Should().Be("Locators - Control Gallery");
    }
```

**Watch for.** Each page of the gallery sets its title to
"<Page> - Control Gallery" through the platform's `set_title` (a script-free
call the Content-Security-Policy allows), so the title is a reliable "this page
has rendered" signal.

### Wait for an element to appear, go hidden or leave the page

**When you want this.** A step must wait for an element's state without
asserting on its content - for an overlay to be removed before a screenshot,
say.

**The shape.** `locator.WaitForAsync()` waits for the element to be visible;
`State = WaitForSelectorState.Attached / Detached / Hidden` waits for the other
states.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/AssertionTests.cs
    [Fact]
    public async Task WaitForAsync_waits_for_an_element_to_appear_and_to_go()
    {
        await Page.GotoAsync("/actions");

        await Id("appears-later").WaitForAsync();
        (await Id("appears-later").IsVisibleAsync()).Should().BeTrue();

        await Id("overlay").WaitForAsync(new() { State = WaitForSelectorState.Detached });
        await Id("hidden-display-nowhere").WaitForAsync(new() { State = WaitForSelectorState.Hidden });
        await Id("far-button").WaitForAsync(new() { State = WaitForSelectorState.Attached });
        await Expect(Id("overlay")).Not.ToBeAttachedAsync();
    }
```

**Watch for.** In most tests a retrying assertion (`ToBeVisibleAsync`,
`Not.ToBeAttachedAsync`) does the same and reads better; `WaitForAsync` fits
helper code that must not assert.

### Give a locator a description for failure messages

**When you want this.** A failing test should say "the Save button", not repeat
a long locator.

**The shape.** `locator.Describe("what it is")` returns a locator whose
`Description` is shown in messages; it behaves like the original otherwise.
`Expect(locator, "message")` adds the author's own message to an assertion.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/AssertionTests.cs
    [Fact]
    public async Task A_described_locator_keeps_its_description()
    {
        await Page.GotoAsync("/locators");

        var save = Page.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).Describe("the Save button");

        save.Description.Should().Be("the Save button");
        await save.ClickAsync();
        await Expect(Id("locators-status")).ToHaveTextAsync("Clicked: Save");
        await Expect(Id("locators-section-that-is-not-there").Or(save)).ToBeVisibleAsync();
    }
```

**Watch for.** A failed assertion throws `PlayTestAssertionException` with the
author's message, what was expected, the locator, what was last seen, the time
limit and the call log: a description makes that readable.

### Control time limits and expect a timeout

**When you want this.** A test that checks something does NOT happen, a suite
that wants shorter waits, or a failure that should come quickly.

**The shape.** Actions and navigation wait 30 s by default, assertions 5 s. A
call's `Timeout` option changes one wait; `Page.SetDefaultTimeout` (and
`SetDefaultNavigationTimeout`, on the page or the context) changes every action
of that page. An action that runs out throws `System.TimeoutException`; an
assertion throws `PlayTestAssertionException` (a `PlayTestException`).

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/ActionTests.cs
    [Fact]
    public async Task An_action_on_an_element_that_never_appears_times_out()
    {
        await Page.GotoAsync("/actions");

        Func<Task> click = () => Id("no-such-element").ClickAsync(new() { Timeout = 500 });

        await click.Should().ThrowAsync<TimeoutException>();
    }

    [Fact]
    public async Task An_assertion_that_never_comes_true_fails_after_its_timeout()
    {
        await Page.GotoAsync("/actions");

        Func<Task> expect = () => Expect(Id("no-such-element")).ToBeVisibleAsync(new() { Timeout = 500 });

        await expect.Should().ThrowAsync<PlayTestException>();
    }

    [Fact]
    public async Task SetDefaultTimeout_shortens_the_wait_of_every_action()
    {
        await Page.GotoAsync("/actions");
        Page.SetDefaultTimeout(300);

        Func<Task> click = () => Id("no-such-element").ClickAsync();

        await click.Should().ThrowAsync<TimeoutException>();
    }
```

**Watch for.**
- `0` means no limit.
- `Assertions.SetDefaultExpectTimeout` changes the assertions' default.
- Never raise every limit to cure a slow page; give the one slow wait its own
  `Timeout` (see "Wait for a page that moves on or loads late by itself").

## Acting on controls

### Click, double-click and right-click a control

**When you want this.** The basic pointer actions on a button or link.

**The shape.** `ClickAsync`, `DblClickAsync` and `ClickAsync(new() { Button =
MouseButton.Right })` on a locator. Each action waits for its element to be
ready (see "Let actions wait for a control that is not ready yet"), scrolls it
into view and sends REAL input through the browser's input pipeline. The page
writes what happened into its status line; the test asserts that.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/ActionTests.cs
[Collection(GalleryCollection.Name)]
public sealed class ActionTests(GalleryFixture fixture) : ApplicationTests(fixture)
{
    private ILocator Status => Id("actions-status");

    private ILocator Log => Id("actions-log");

    [Fact]
    public async Task ClickAsync_DblClickAsync_and_a_right_click_reach_their_buttons()
    {
        await Page.GotoAsync("/actions");

        await Page.GetByRole(AriaRole.Button, new() { Name = "Click me", Exact = true }).ClickAsync();
        await Expect(Status).ToHaveTextAsync("Clicked: Click me");

        await Page.GetByRole(AriaRole.Button, new() { Name = "Double-click me" }).DblClickAsync();
        await Expect(Status).ToHaveTextAsync("Double-clicked");

        await Page.GetByRole(AriaRole.Button, new() { Name = "Right-click me" }).ClickAsync(new() { Button = MouseButton.Right });
        await Expect(Status).ToHaveTextAsync("Right-clicked");
    }
```

The same double-click from raw mouse input at the element's centre:

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/ActionTests.cs
    [Fact]
    public async Task Mouse_ClickAsync_with_a_click_count_double_clicks()
    {
        await Page.GotoAsync("/actions");
        var box = await Id("double-click-button").BoundingBoxAsync();

        await Page.Mouse.ClickAsync(box.X + box.Width / 2, box.Y + box.Height / 2, new() { ClickCount = 2 });

        await Expect(Status).ToHaveTextAsync("Double-clicked");
    }
```

**Watch for.**
- `BoundingBoxAsync` right after `GotoAsync` gives the laid-out box: before any
  locator looks at a page, the library waits for the first paint and for the
  page's stylesheets (AGENT-README.txt, ACTIONS AND AUTO-WAITING). A raw mouse
  click at its centre lands.
- The page handles the right click with `oncontextmenu` and `prevent_default`,
  so no browser menu appears.

### Hover to show a tooltip

**When you want this.** Something appears only while the pointer is over a
control - a tooltip, a hover card.

**The shape.** `HoverAsync` moves the pointer onto the element (after the same
readiness checks as a click); moving the mouse elsewhere ends the hover. The
tooltip has role `tooltip`, and the button points at it with
`aria-describedby`, so it is also the button's accessible description.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/ActionTests.cs
    [Fact]
    public async Task HoverAsync_shows_the_tooltip_that_describes_the_button()
    {
        await Page.GotoAsync("/actions");
        var hover = Page.GetByRole(AriaRole.Button, new() { Name = "Hover me" });

        await hover.HoverAsync();

        await Expect(Status).ToHaveTextAsync("Hovered");
        await Expect(Page.GetByRole(AriaRole.Tooltip)).ToHaveTextAsync("Tooltip text");
        await Expect(hover).ToHaveAccessibleDescriptionAsync("Tooltip text");

        await Page.Mouse.MoveAsync(5, 5);
        await Expect(Status).ToHaveTextAsync("Unhovered");
        await Expect(Page.GetByRole(AriaRole.Tooltip)).ToHaveCountAsync(0);
    }
```

**Watch for.** `ToHaveAccessibleDescriptionAsync` fails on Firefox with
"Reading an element's accessible name, description or role is not supported on
Firefox; this test cannot pass on Firefox." The PlayTest-only version of this
test names Chrome and Edge (see "Leave out a browser that cannot do what a test
needs" in BLUEPRINTS-PlayTest-SetupAndFixtures.md).

### Move the focus with FocusAsync and Tab

**When you want this.** Focus behaviour: a field reacts to focus and blur, or
the keyboard order matters.

**The shape.** `FocusAsync` focuses the element; `Page.Keyboard.PressAsync("Tab")`
moves the focus on as a user would. `ToBeFocusedAsync` (and `Not`) asserts it.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/ActionTests.cs
    [Fact]
    public async Task FocusAsync_focuses_the_field_and_Tab_moves_the_focus_on()
    {
        await Page.GotoAsync("/actions");
        var field = Page.GetByLabel("Focus field");

        await field.FocusAsync();
        await Expect(field).ToBeFocusedAsync();
        await Expect(Status).ToHaveTextAsync("Focused: Focus field");

        await Page.Keyboard.PressAsync("Tab");
        await Expect(field).Not.ToBeFocusedAsync();
        await Expect(Status).ToHaveTextAsync("Blurred: Focus field");
    }
```

**Watch for.** On Firefox, with tests running in parallel, another test's new
window can take the window focus; the focused ELEMENT stays focused
(`ToBeFocusedAsync` holds), but a focus ring may be missing from a screenshot.

### Let actions wait for a control that is not ready yet

**When you want this.** Real pages are rarely ready at once: a button is enabled
after data arrives, appears after a moment, slides into place, or is briefly
covered by an overlay. The test should simply act and let the library wait.

**The shape.** Every action waits (up to the action time limit) until its
element is attached, visible, enabled where it matters, STABLE (not moving) and
actually receives the hit test at the action point (nothing covers it). The
gallery's Actions page makes each case happen for one second after it is shown:

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/actions.rs
//! Actions: click, double-click, right-click, hover, focus and blur, each written to the log; controls that are
//! ready only after a moment - a button enabled after a second, one that appears after a second, one that slides for
//! a second, one covered by an overlay for a second - a counter, and buttons far down the page and far down a
//! scrolling box. The timers start when the page is shown.

use dioxus::prelude::*;

use crate::ui::{note, Log, Page, Section, StatusLog, BUTTON, INPUT, READOUT};
use crate::web;

/// How long the waiting cases wait, in milliseconds.
pub const WAIT_MS: u32 = 1000;

/// The actions page.
#[component]
pub fn Actions() -> Element {
    let log: Log = use_signal(Vec::new);
    let mut tooltip = use_signal(|| false);
    let mut enabled = use_signal(|| false);
    let mut appeared = use_signal(|| false);
    let mut covered = use_signal(|| true);
    let mut count = use_signal(|| 0u32);
    use_hook(move || {
        spawn(async move {
            web::sleep(WAIT_MS).await;
            enabled.set(true);
            appeared.set(true);
            covered.set(false);
            note(log, "Timers done");
        });
```

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/ActionTests.cs
    [Fact]
    public async Task ClickAsync_waits_for_a_button_that_is_enabled_later()
    {
        await Page.GotoAsync("/actions");
        var later = Page.GetByRole(AriaRole.Button, new() { Name = "Enabled later" });
        await Expect(later).ToBeDisabledAsync();

        await later.ClickAsync();

        await Expect(later).ToBeEnabledAsync();
        await Expect(Status).ToHaveTextAsync("Clicked: Enabled later");
    }

    [Fact]
    public async Task ClickAsync_waits_for_a_button_that_appears_later()
    {
        await Page.GotoAsync("/actions");

        await Page.GetByRole(AriaRole.Button, new() { Name = "Appeared later" }).ClickAsync();

        await Expect(Status).ToHaveTextAsync("Clicked: Appeared later");
    }

    [Fact]
    public async Task ClickAsync_waits_for_a_moving_button_to_stop()
    {
        await Page.GotoAsync("/actions");

        await Page.GetByRole(AriaRole.Button, new() { Name = "Moving target" }).ClickAsync();

        await Expect(Status).ToHaveTextAsync("Clicked: Moving target");
    }

    [Fact]
    public async Task ClickAsync_waits_until_nothing_covers_the_button()
    {
        await Page.GotoAsync("/actions");

        await Page.GetByRole(AriaRole.Button, new() { Name = "Covered button" }).ClickAsync();

        await Expect(Status).ToHaveTextAsync("Clicked: Covered button");
        await Expect(Log).Not.ToContainTextAsync("Clicked: Overlay");
        await Expect(Id("overlay")).ToHaveCountAsync(0);
    }
```

**Watch for.**
- Nothing in these tests waits by hand: no `WaitForTimeoutAsync`, no polling.
  Fixed delays make tests slow and still flaky.
- When an action does time out, the `System.TimeoutException` carries a call log
  saying why it waited ("element is not enabled", "<div ...> intercepts pointer
  events", "element is outside of the viewport").
- `Force = true` skips the checks; use it only when a test means to click
  through something.

**See also.** "Build controls that are ready only after a moment, to exercise
waiting" in BLUEPRINTS-PlayTest-MakingPagesTestable.md (the page's side).

### Use click options: a click count, a trial click, a position and modifier keys

**When you want this.** A click with something extra: several clicks in one
call, a check that a click WOULD land without clicking, a click at a point
inside the element, a click with Shift held.

**The shape.** `ClickAsync(new() { ... })` takes `ClickCount`, `Trial`,
`Position` (relative to the element's box), `Modifiers`, `Button` and `Delay`.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/ActionTests.cs
    [Fact]
    public async Task ClickAsync_with_a_click_count_clicks_several_times()
    {
        await Page.GotoAsync("/actions");
        var increment = Page.GetByRole(AriaRole.Button, new() { Name = "Increment" });

        await increment.ClickAsync();
        await increment.ClickAsync(new() { ClickCount = 3 });

        await Expect(Id("counter-value")).ToHaveTextAsync("Count: 4");
        (await Id("counter-value").TextContentAsync()).Should().Be("Count: 4");
    }

    [Fact]
    public async Task ClickAsync_trial_checks_the_button_without_clicking_it()
    {
        await Page.GotoAsync("/actions");
        await Expect(Log).ToContainTextAsync("Timers done");

        await Page.GetByRole(AriaRole.Button, new() { Name = "Click me", Exact = true }).ClickAsync(new() { Trial = true });

        await Expect(Log).Not.ToContainTextAsync("Clicked: Click me");
        await Expect(Status).ToHaveTextAsync("Timers done");
    }
```

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/KeyboardAndPointerTests.cs
    [Fact]
    public async Task ClickAsync_with_a_position_and_modifiers_clicks_there_with_the_keys_held()
    {
        await Page.GotoAsync("/input");
        var area = Id("pointer-area");

        await area.ClickAsync(new() { Position = new Position { X = 5, Y = 6 } });
        await Expect(Status).ToHaveTextAsync("click 5,6 button=0 detail=1");

        await area.ClickAsync(new() { Position = new Position { X = 50, Y = 60 }, Modifiers = new[] { KeyboardModifier.Shift } });
        await Expect(Status).ToHaveTextAsync("click 50,60 button=0 detail=1 +Shift");
    }
```

**Watch for.**
- `Trial = true` performs every readiness check and then does nothing - useful to
  assert a control is clickable without changing state. The test first waits for
  the page's timers to finish ("Timers done"), so the status line holds its last
  entry; that it still says "Timers done" afterwards shows nothing was clicked.
- `ClickCount = 3` on top of a single click gives 4 increments: each click of
  the count is a click event.

### Scroll an element into view, in the page or in a scrolling box

**When you want this.** A control is below the fold or inside a scrolling
container, and the test needs it on screen (to click it, to see it, to
screenshot it).

**The shape.** Actions scroll their element into view by themselves, also
inside scrolling boxes. `ScrollIntoViewIfNeededAsync` does it without acting;
`ToBeInViewportAsync` asserts the result.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/ActionTests.cs
    [Fact]
    public async Task ScrollIntoViewIfNeededAsync_brings_a_far_button_into_the_viewport()
    {
        await Page.GotoAsync("/actions");
        var far = Page.GetByRole(AriaRole.Button, new() { Name = "Far down button" });
        await Expect(far).ToBeVisibleAsync();
        await Expect(far).Not.ToBeInViewportAsync();

        await far.ScrollIntoViewIfNeededAsync();

        await Expect(far).ToBeInViewportAsync();
        var box = await far.BoundingBoxAsync();
        box.Should().NotBeNull();
        box.Width.Should().BeGreaterThan(0);
        (box.Y + box.Height).Should().BeLessThanOrEqualTo(1080);
    }

    [Fact]
    public async Task ClickAsync_scrolls_inside_a_scrolling_box_to_reach_its_button()
    {
        await Page.GotoAsync("/actions");
        var inner = Page.GetByRole(AriaRole.Region, new() { Name = "Scrolling box" }).GetByRole(AriaRole.Button, new() { Name = "Inner far button" });
        await Expect(inner).Not.ToBeInViewportAsync();

        await inner.ClickAsync();

        await Expect(Status).ToHaveTextAsync("Clicked: Inner far button");
        await Expect(inner).ToBeInViewportAsync();
    }
```

**Watch for.**
- Visible and in the viewport are different things: the far button is
  `ToBeVisibleAsync` (it is rendered) and `Not.ToBeInViewportAsync` (it is off
  screen) at the same time.
- Raw mouse moves never scroll the page; locator actions do.
- `ToBeInViewportAsync(new() { Ratio = 1 })` asks for the WHOLE element on
  screen (see "Assert role, accessible name and state with options and
  Not").
