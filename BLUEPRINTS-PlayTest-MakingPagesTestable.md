# CodeBrix.WebPlatform.PlayTest Blueprints: Making pages testable

These recipes are the other side of browser testing: what the frontend and the
backend do so that tests are short and never flaky. Every control gets a native
role, an accessible name and a test id; every page sets its title, one level-1
heading and a description; one table drives the navigation, its test ids and
the home page. Pages write what happened into a status line and an event log of
fixed height, count pointer moves in a read-out rather than flooding the log,
and publish the state a test waits for as text or attributes - who is signed
in, when a slow page is complete, who opened a new tab, a canvas's frames and
surface, a missing feature's fallback, an audio context's state.

Some pages and endpoints exist to exercise the tests on purpose: controls that
are ready only after a moment, backend answers that are slow, fail or carry
known headers, and answers that echo what the backend received. The backend
keeps everything it remembers in one singleton a test can read and clear,
exposes the same state over HTTP for a test that does not host it, and offers
fixed demonstration users. Reach for this file when you write pages that tests
will drive, or when a test is hard to write because the page gives it nothing
to wait for.

This file is one of the CodeBrix.WebPlatform.PlayTest blueprints. The [index](BLUEPRINTS-Index.md)
lists every recipe across all of the blueprint files and explains the
conventions the code blocks follow.

## Recipes in this file

- [Give every control a native role, an accessible name and a test id](#give-every-control-a-native-role-an-accessible-name-and-a-test-id)
- [Frame every page with its browser title, one level-1 heading and a description](#frame-every-page-with-its-browser-title-one-level-1-heading-and-a-description)
- [Drive the navigation, its test ids and the home page from one table](#drive-the-navigation-its-test-ids-and-the-home-page-from-one-table)
- [Write what happened on a page into a status line and an event log](#write-what-happened-on-a-page-into-a-status-line-and-an-event-log)
- [Count pointer moves in a read-out instead of the log](#count-pointer-moves-in-a-read-out-instead-of-the-log)
- [Show who is signed in where every test can read it](#show-who-is-signed-in-where-every-test-can-read-it)
- [Show a page's loading as text and say when everything is in](#show-a-pages-loading-as-text-and-say-when-everything-is-in)
- [Say on a page opened in a new tab who opened it](#say-on-a-page-opened-in-a-new-tab-who-opened-it)
- [Publish a canvas's state as attributes on the canvas element](#publish-a-canvass-state-as-attributes-on-the-canvas-element)
- [Give a feature's fallback a test id and a data-state too](#give-a-features-fallback-a-test-id-and-a-data-state-too)
- [Show the state of a browser audio context as text](#show-the-state-of-a-browser-audio-context-as-text)
- [Build controls that are ready only after a moment, to exercise waiting](#build-controls-that-are-ready-only-after-a-moment-to-exercise-waiting)
- [Answer from the backend slowly, with a failure, or with known headers, on purpose](#answer-from-the-backend-slowly-with-a-failure-or-with-known-headers-on-purpose)
- [Echo what the backend received so a test can compare it field by field](#echo-what-the-backend-received-so-a-test-can-compare-it-field-by-field)
- [Keep everything the backend remembers in one singleton a test can read and clear](#keep-everything-the-backend-remembers-in-one-singleton-a-test-can-read-and-clear)
- [Expose state and reset endpoints for a test that runs the backend in another process](#expose-state-and-reset-endpoints-for-a-test-that-runs-the-backend-in-another-process)
- [Give the tests fixed demonstration users](#give-the-tests-fixed-demonstration-users)

## Related blueprints

- [BLUEPRINTS-PlayTest-LocatorsAndActions.md](BLUEPRINTS-PlayTest-LocatorsAndActions.md) - the locators and assertions that use these names, roles and test ids
- [BLUEPRINTS-PlayTest-SetupAndFixtures.md](BLUEPRINTS-PlayTest-SetupAndFixtures.md) - the fixture that reads and clears the backend's state
- [BLUEPRINTS-PlayTest-CanvasAudioAndEvidence.md](BLUEPRINTS-PlayTest-CanvasAudioAndEvidence.md) - the tests that read the canvas and audio state published here
- [BLUEPRINTS-ApplicationStructure.md](BLUEPRINTS-ApplicationStructure.md) - the gallery's routes, layout and pages as an application
- [BLUEPRINTS-ControlsAndBrowserBehaviours.md](BLUEPRINTS-ControlsAndBrowserBehaviours.md) - the controls and browser calls the pages are built from

---

## Names, roles and test ids

### Give every control a native role, an accessible name and a test id

**Also seen in.** every page under `CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages` (MAINTAINER-README.txt, THE PAGES)

**When you want this.** You are writing pages a browser test will drive. A
test that finds a button by its role and visible name reads like what a user
does and survives restyling; a `data-testid` is the fallback for what has no
useful name (a read-out line, a card, a log). Doing both on every control
from the start means no test ever has to reach for a CSS selector.

**The shape.** Use the native element (`button`, `input`, `select`,
`table`, `dialog`) so the browser gives it its role; give anything without
visible text an `aria-label`; give everything a `data-testid` attribute,
written in Dioxus as the quoted attribute name `"data-testid"`. A test then
finds the element with `GetByRole(..., Name = ...)`, `GetByLabel(...)` or
`GetByTestId(...)` (the PlayTest default test id attribute is
`data-testid`).

**Code.**

The names section of the locators page shows the cases a test meets: exact
and substring names, a name that differs only in case, a name full of white
space, an icon button named by `aria-label`, and a toggle whose state is
`aria-pressed`:

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/locators.rs
            Section { title: "Names: exact and substring", id: "names-section",
                div { class: "flex flex-wrap gap-2",
                    button { class: BUTTON, "data-testid": "save-exact", onclick: click("Save"), "Save" }
                    button { class: BUTTON, "data-testid": "save-as", onclick: click("Save as"), "Save as" }
                    button { class: BUTTON, "data-testid": "save-lower", onclick: click("save"), "save" }
                    button { class: BUTTON, "data-testid": "spaced-name", onclick: click("Extra spaces"), "   Extra    spaces   " }
                    button { class: BUTTON, "data-testid": "icon-button", "aria-label": "Close panel", onclick: click("Close panel"), "X" }
                    button {
                        class: if bold() { "rounded-md bg-sky-900 px-3 py-1 text-sm font-bold text-white" } else { BUTTON },
                        "data-testid": "bold-toggle",
                        "aria-pressed": if bold() { "true" } else { "false" },
                        onclick: move |_| {
                            let on = !bold();
                            bold.set(on);
                            note(log, format!("Bold: {on}"));
                        },
                        "Bold"
                    }
                }
            }
```

How a browser test drives it:

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/LocatorTests.cs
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

**Watch for.**
- PlayTest matches a name as a case-insensitive substring with white space
  collapsed unless the test asks for `Exact = true`, so "Save", "Save as"
  and "save" all match `Name = "Save"`. Give controls names that differ by
  more than case when a test should tell them apart without `Exact`.
- An element with an `aria-label` but no role is not announced; give such
  elements a role (see "Publish a canvas's state as attributes on the canvas
  element").
- `GetByTestId` is exact. Keep test ids stable and descriptive; they are a
  contract with the tests, like the visible text.
- Names and roles serve tests and assistive technology alike; test ids serve
  the elements that have neither.

**See also.** "Find elements by role and accessible name" and "Find elements by
test id or CSS selector" in BLUEPRINTS-PlayTest-LocatorsAndActions.md;
AGENT-README.txt "LOCATORS".

### Frame every page with its browser title, one level-1 heading and a description

**Also seen in.** CodeBrix.WebPlatform AGENT-README "THE PAGE TITLE"

**When you want this.** Tests (and screen-reader users) need to know which
page they are on. A predictable title "<Page> - <Site>", a single `h1` and a
one-sentence description make "the page opened" a one-line assertion.

**The shape.** One `Page` component in `ui.rs` takes the title, the
description and the children. It sets `document.title` through
`codebrix_webplatform::browser::set_title` (never Dioxus's
`document::Title`, which runs a script the platform's Content-Security-Policy
refuses), renders the `h1` with test id `page-heading` and the description
with test id `page-description`.

**Code.**

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/ui.rs
/// The site's name, the end of every page's title.
pub const SITE_NAME: &str = "Control Gallery";

/// Adds an entry to a page's log (and so to its status line).
pub fn note(log: Log, text: impl Into<String>) {
    let mut log = log;
    let mut entries = log.write();
    entries.push(text.into());
    let excess = entries.len().saturating_sub(LOG_LIMIT);
    entries.drain(..excess);
}

/// A page: sets the browser's title to "<title> - Control Gallery", shows the title as the page's heading and the
/// description under it, then the page's content.
#[component]
pub fn Page(title: String, description: String, children: Element) -> Element {
    // CSP-safe: document.title through the platform's binding, never Dioxus's document::Title (a script).
    codebrix_webplatform::browser::set_title(&format!("{title} - {SITE_NAME}"));
    rsx! {
        h1 { class: "text-2xl font-semibold", "data-testid": "page-heading", "{title}" }
        p { class: "mt-1 max-w-3xl text-sm text-slate-600 dark:text-slate-400", "data-testid": "page-description", "{description}" }
        div { class: "mt-4 space-y-4", {children} }
    }
}

/// A titled group of controls.
#[component]
pub fn Section(title: String, #[props(default)] id: String, children: Element) -> Element {
    rsx! {
        section { class: "rounded-lg border border-slate-300 p-4 dark:border-slate-700", "data-testid": "{id}",
            h2 { class: "text-base font-semibold", "{title}" }
            div { class: "mt-2 space-y-2", {children} }
        }
    }
}
```

A page uses it as its outer element:

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/popups.rs
/// The popups page.
#[component]
pub fn Popups() -> Element {
    let log: Log = use_signal(Vec::new);
    rsx! {
        Page {
            title: "Popups",
            description: "A link and a button that each open the target page in a new tab; the target page says which one opened it.",
            StatusLog { name: "popups", log }
            Section { title: "New tabs", id: "popup-section",
```

One theory checks every page the same way:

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

**Watch for.**
- `set_title` only writes when the title changes, so calling it on every
  render is cheap.
- Keep exactly one `h1` per page: `GetByRole(Heading, Level = 1)` is strict
  and fails at once when two match.

**See also.** "Run one test over every page of the application" in
BLUEPRINTS-PlayTest-LocatorsAndActions.md; CodeBrix.WebPlatform
AGENT-README.txt `codebrix_webplatform::browser` ("THE PAGE TITLE").

### Drive the navigation, its test ids and the home page from one table

**When you want this.** The site has many pages, a navigation that links to
each and a home page that lists them. Keeping the route, label, test id and
summary in one table means the navigation, the home page and the page
titles never disagree, and every link has a predictable test id.

**The shape.** `routes.rs` holds `NavEntry { route, label, id, summary }`
and `pages()`, plus `navigation()` that projects the first three. The layout
renders the navigation as a `nav` named "Main" with a `Link` per entry
carrying its test id and an `active_class` that bolds the current page; the
home page lists the same entries with the test id prefixed `home-`.

**Code.**

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/routes.rs
/// One entry of the navigation: the page, its label (also the page's title) and the link's test id, and a sentence on
/// what the page shows (the home page lists them).
pub struct NavEntry {
    /// The page.
    pub route: Route,
    /// The link's label, which is also the page's title.
    pub label: &'static str,
    /// The link's test id.
    pub id: &'static str,
    /// What the page shows.
    pub summary: &'static str,
}

/// The navigation: every page a visitor opens from the layout, with its label and test id.
pub fn navigation() -> Vec<(Route, &'static str, &'static str)> {
    pages().into_iter().map(|p| (p.route, p.label, p.id)).collect()
}

/// Every page of the navigation with its summary.
pub fn pages() -> Vec<NavEntry> {
    let entry = |route, label, id, summary| NavEntry { route, label, id, summary };
    vec![
        entry(Route::Home {}, "Home", "nav-home", "What the gallery is, and a link to every page."),
        entry(Route::Locators {}, "Locators", "nav-locators", "Buttons, text, labels, pictures, lists and a table: every way of finding an element."),
        entry(Route::Actions {}, "Actions", "nav-actions", "Click, double-click, right-click, hover and focus, and controls that are ready only after a moment."),
        entry(Route::Forms {}, "Forms", "nav-forms", "Every kind of form control, a form that posts to the backend, and an events field."),
        entry(Route::InputPage {}, "Keyboard and pointer", "nav-input", "Key chords, pointer positions, the wheel, scrolling and two kinds of drag and drop."),
        entry(Route::Dialogs {}, "Dialogs and menus", "nav-dialogs", "The browser's own dialogs, a modal dialog, a menu and tabs."),
        entry(Route::Files {}, "Files", "nav-files", "Choosing and uploading files, a file chooser opened from code, and downloads."),
        entry(Route::Clipboard {}, "Clipboard", "nav-clipboard", "Copy and paste through the clipboard and with the keyboard."),
        entry(Route::Network {}, "Network", "nav-network", "Calls to the backend that succeed, fail or take a while, a WebSocket, a live chat and the console."),
        entry(Route::StatePage {}, "Sign-in and storage", "nav-state", "Signing in and out, a preference kept in the browser, and cookies."),
        entry(Route::Environment {}, "Environment", "nav-environment", "What the page sees of the browser: size, orientation, colour scheme, language, time zone, permissions."),
        entry(Route::Popups {}, "Popups", "nav-popups", "A link and a button that open another page in a new tab."),
        entry(Route::Canvas {}, "Canvas", "nav-canvas", "A picture drawn with WebGPU, and the same picture on a 2D canvas."),
        entry(Route::Audio {}, "Audio", "nav-audio", "A tone played with the browser's own audio."),
        entry(Route::SlowPage {}, "Slow page", "nav-slow", "A page that waits for the backend before it is complete."),
        entry(Route::Redirect {}, "Redirect", "nav-redirect", "A page that sends the browser on to another address by itself."),
    ]
}
```

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/layout.rs
            div { class: "mx-auto max-w-7xl px-4 py-4 landscape:grid landscape:grid-cols-[12rem_1fr] landscape:gap-8",
                nav { class: "portrait:mb-4 portrait:border-b portrait:border-slate-300 portrait:pb-3 dark:portrait:border-slate-700", "aria-label": "Main", "data-testid": "main-nav",
                    ul { class: "flex flex-wrap gap-x-4 gap-y-1 text-sm landscape:flex-col landscape:flex-nowrap",
                        for (route, label, id) in navigation() {
                            li { key: "{id}",
                                Link {
                                    to: route,
                                    class: "text-slate-700 underline-offset-2 hover:underline dark:text-slate-300",
                                    active_class: "font-semibold text-sky-800 dark:text-sky-300",
                                    "data-testid": id,
                                    "{label}"
                                }
                            }
                        }
                    }
                }
                main { class: "min-w-0", "data-testid": "page-content", Outlet::<Route> {} }
```

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/home.rs
            ul { "data-testid": "home-pages", "aria-label": "Pages", class: "space-y-1",
                for page in pages().into_iter().skip(1) {
                    li { key: "{page.id}",
                        Link { to: page.route, class: LINK, "data-testid": "home-{page.id}", "{page.label}" }
                        span { class: "text-sm text-slate-600 dark:text-slate-400", " - {page.summary}" }
                    }
                }
            }
```

**Watch for.**
- The label is also the page's title in this sample, so a test can find
  the link by the same name it then expects in the `h1`
  (`Every_page_has_its_title_heading_and_description` checks that the
  current link carries `font-semibold` from `active_class`).
- `aria-label: "Main"` on the `nav` gives tests
  `GetByRole(AriaRole.Navigation, new() { Name = "Main" })`, which scopes
  link lookups away from same-named links in the page.

## Writing down what happened

### Write what happened on a page into a status line and an event log

**Also seen in.** every page with actions under `CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages`

**When you want this.** Many actions leave nothing else on the page a test
could assert: a double-click, a focus, a key held, a dialog that closed. A
status line showing the newest event and a log of every event let a person
watch the page and let a test assert with the retrying `Expect` instead of
peeking into the WebAssembly.

**The shape.** Each page owns a `Log` signal (`Signal<Vec<String>>`), calls
`note(log, "...")` from its handlers, and renders `StatusLog { name, log }`.
The status line is a `role="status"` live region with test id
`<name>-status`; the log is an `ol` named "Event log" with test id
`<name>-log` and items `<name>-log-entry`. Both have fixed heights, so
writing to them never moves the controls below (a moving control would make
a test's click land somewhere else).

**Code.**

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/ui.rs
/// What a page has seen, newest last; the status line shows the newest entry.
pub type Log = Signal<Vec<String>>;

/// The most entries a log keeps (the oldest go first).
const LOG_LIMIT: usize = 300;

/// The site's name, the end of every page's title.
pub const SITE_NAME: &str = "Control Gallery";

/// Adds an entry to a page's log (and so to its status line).
pub fn note(log: Log, text: impl Into<String>) {
    let mut log = log;
    let mut entries = log.write();
    entries.push(text.into());
    let excess = entries.len().saturating_sub(LOG_LIMIT);
    entries.drain(..excess);
}
```

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/ui.rs
/// A page's status line (`role="status"`, test id `<name>-status`, the newest entry) and its log (a list named
/// "Event log", test id `<name>-log`, every entry oldest first, each item with test id `<name>-log-entry`). Both have
/// FIXED heights (the log scrolls), so that writing to them never moves the controls below.
#[component]
pub fn StatusLog(name: String, log: Log) -> Element {
    let entries = log();
    let last = entries.last().cloned().unwrap_or_default();
    rsx! {
        div { class: "rounded-lg bg-slate-100 p-3 text-sm dark:bg-slate-900",
            p { role: "status", "data-testid": "{name}-status", "aria-live": "polite", class: "h-6 truncate font-mono", "{last}" }
            ol { "data-testid": "{name}-log", "aria-label": "Event log", class: "mt-2 h-32 overflow-y-auto font-mono text-xs",
                for (index, entry) in entries.iter().enumerate() {
                    li { key: "{index}", "data-testid": "{name}-log-entry", "{entry}" }
                }
            }
        }
    }
}
```

A page wires it up with one signal and one element:

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/actions.rs
/// The actions page.
#[component]
pub fn Actions() -> Element {
    let log: Log = use_signal(Vec::new);
    let mut tooltip = use_signal(|| false);
```

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/actions.rs
    rsx! {
        Page {
            title: "Actions",
            description: "Mouse actions and focus, controls that become ready after a moment, a counter, and buttons that must be scrolled to.",
            StatusLog { name: "actions", log }

            Section { title: "Mouse actions", id: "mouse-section",
                div { class: "flex flex-wrap items-center gap-2",
                    button { class: BUTTON, "data-testid": "click-button", onclick: move |_| note(log, "Clicked: Click me"), "Click me" }
```

A test reads the status line through the test id (from the sample's test
base class and the actions tests):

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/ActionTests.cs
    private ILocator Status => Id("actions-status");

    private ILocator Log => Id("actions-log");
```

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/ActionTests.cs
    public async Task ClickAsync_waits_for_a_button_that_is_enabled_later()
    {
        await Page.GotoAsync("/actions");
        var later = Page.GetByRole(AriaRole.Button, new() { Name = "Enabled later" });
        await Expect(later).ToBeDisabledAsync();

        await later.ClickAsync();

        await Expect(later).ToBeEnabledAsync();
        await Expect(Status).ToHaveTextAsync("Clicked: Enabled later");
    }
```

**Watch for.**
- The log keeps the newest 300 entries; a page that logs every pointer move
  would flood it. The keyboard and pointer page counts moves in a separate
  read-out instead (see "Count pointer moves in a read-out instead of the
  log").
- Write one fixed, readable sentence per event ("Clicked: Save", "Confirm
  result: true"). Tests assert the exact text, so changing a sentence
  changes the tests.
- The status line gives every action one thing to assert
  (`Expect(Status).ToHaveTextAsync("Clicked: Save as")`); the log keeps the
  history for `ToContainTextAsync`.
- Fixed heights matter: an action waits for its element to be STABLE, and a
  layout that shifts as messages arrive makes the next click wait or land on
  the wrong control.

**See also.** "Let actions wait for a control that is not ready yet" in
BLUEPRINTS-PlayTest-LocatorsAndActions.md.

### Count pointer moves in a read-out instead of the log

**When you want this.** Continuous pointer movement fires dozens of events.
Logging each would flood the log and push out the events a test cares
about; a counter and the last position are enough to prove that movement
arrived and where it ended.

**The shape.** One closure factory builds the handler for each pointer
event kind. `pointermove` increments a `moves` signal and sets `last_move`;
every other kind writes a log line with the offset position, the buttons
and the pointer type.

**Code.**

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/input.rs
    let pointer = move |kind: &'static str| {
        move |e: PointerEvent| {
            if let Some(event) = e.data().downcast::<web_sys::PointerEvent>() {
                let line = format!("{kind} {},{} button={} buttons={} type={}", event.offset_x(), event.offset_y(), event.button(), event.buttons(), event.pointer_type());
                if kind == "pointermove" {
                    let (mut moves, mut last_move) = (moves, last_move);
                    moves += 1;
                    last_move.set(format!("{},{} buttons={}", event.offset_x(), event.offset_y(), event.buttons()));
                } else {
                    note(log, line);
                }
            }
        }
    };
```

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/input.rs
            Section { title: "Pointer", id: "pointer-section",
                div {
                    role: "img",
                    "aria-label": "Pointer area",
                    "data-testid": "pointer-area",
                    class: "h-48 w-full touch-none select-none rounded bg-sky-100 dark:bg-sky-950",
                    onpointerdown: pointer("pointerdown"),
                    onpointerup: pointer("pointerup"),
                    onpointermove: pointer("pointermove"),
                    onclick: move |e| {
                        if let Some(event) = e.data().downcast::<web_sys::MouseEvent>() {
                            note(log, format!("click {},{} button={} detail={}{}", event.offset_x(), event.offset_y(), event.button(), event.detail(), modifiers(event)));
                        }
                    },
                    ondoubleclick: move |_| note(log, "dblclick"),
                    oncontextmenu: move |e| {
                        e.prevent_default();
                        note(log, "contextmenu");
                    },
                }
                p { class: READOUT, "data-testid": "pointer-moves", "Moves: {moves}" }
                p { class: READOUT, "data-testid": "pointer-last-move", "Last move: {last_move}" }
            }
```

**Watch for.**
- `offset_x` / `offset_y` are relative to the target element, so a test that
  clicks at a position inside the area can assert the same numbers.
- `touch-none select-none` stop the browser from scrolling or selecting text
  while the pointer is dragged.

**See also.** "Move the mouse continuously and turn the wheel" and "Press,
release and click the mouse at exact positions" in
BLUEPRINTS-PlayTest-FormsKeyboardAndPointer.md.

## Publishing state a test can wait for

### Show who is signed in where every test can read it

**Also seen in.** `CodeBrix.WebPlatform/samples/WorkSite/frontend/src/state/session.rs` (a session signal the layouts read)

**When you want this.** Sign-in is a precondition for many tests. A header
line that always says who is signed in gives every test a single assertion
for "the sign-in took effect", on any page.

**The shape.** A global signal `SIGNED_IN: GlobalSignal<Option<SignedInUser>>`
in `main.rs`; the layout's header renders "Signed in as <display name>" or
"Not signed in" in an element with test id `header-user`. The state page
shows the user name in `signed-in-as`. A test step signs in through the form
and waits for that text.

**Code.**

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/main.rs
/// The signed-in user as the pages know it (None: nobody, or not known yet).
pub static SIGNED_IN: GlobalSignal<Option<SignedInUser>> = Signal::global(|| None);
```

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/layout.rs
pub fn SiteLayout() -> Element {
    let user = SIGNED_IN();
    rsx! {
        div { class: "min-h-dvh",
            header { class: "border-b border-slate-300 bg-slate-100 dark:border-slate-700 dark:bg-slate-900",
                div { class: "mx-auto flex max-w-7xl items-center justify-between px-4 py-3",
                    span { class: "text-lg font-semibold text-sky-800 dark:text-sky-300", "data-testid": "site-name", "{SITE_NAME}" }
                    span { class: "text-sm", "data-testid": "header-user",
                        match user {
                            Some(user) => rsx! { "Signed in as {user.display_name}" },
                            None => rsx! { "Not signed in" },
                        }
                    }
                }
            }
```

The test step every class reuses:

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/GallerySteps.cs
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

**Watch for.**
- The step finishes on a visible change, not on the request: the retrying
  `Expect` waits for the page to show the user, which is what the next step
  depends on.

**See also.** "Write a step several test classes share" in
BLUEPRINTS-PlayTest-SetupAndFixtures.md; "Sign in through the page and check a
refused sign-in" in BLUEPRINTS-PlayTest-StateAndEnvironment.md.

### Show a page's loading as text and say when everything is in

**When you want this.** A page loads data and a resource from the backend.
A browser test must not assert half-way, and should not wait on load states
(a platform page renders after `load`). A read-out for each part and a
final "done" element give it one thing to wait for.

**The shape.** The slow page starts the data request in `use_hook`, shows
"loading" / "loaded after N ms" in `slow-data`, tracks the picture with the
image's `onload` / `onerror` in `slow-picture-state`, and renders
`slow-done` only when both are in. The picture's address comes from the
generated `[WireFile]` URL function with its query parameter.

**Code.**

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/navigation.rs
/// The slow page.
#[component]
pub fn SlowPage() -> Element {
    let log: Log = use_signal(Vec::new);
    let mut data = use_signal(|| "loading".to_string());
    let mut picture = use_signal(|| "loading".to_string());
    use_hook(move || {
        spawn(async move {
            match network::slow(Some(SLOW_MS)).await {
                Ok(answer) => {
                    data.set(format!("loaded after {} ms", answer.delay_ms));
                    note(log, "Slow data loaded");
                }
                Err(error) => data.set(format!("error: {}", error.message())),
            }
        });
    });
    let both = data().starts_with("loaded") && picture() == "loaded";
    rsx! {
        Page {
            title: "Slow page",
            description: "Data and a picture the backend answers only after a moment and a half; the page says when both are in.",
            StatusLog { name: "slow", log }
            p { class: READOUT, "data-testid": "slow-data", "Data: {data}" }
            img {
                src: network::slow_picture_url(Some(SLOW_MS)),
                alt: "A picture the backend answers late",
                width: "64",
                height: "64",
                "data-testid": "slow-picture",
                onload: move |_| {
                    picture.set("loaded".to_string());
                    note(log, "Slow picture loaded");
                },
                onerror: move |_| picture.set("failed".to_string()),
            }
            p { class: READOUT, "data-testid": "slow-picture-state", "Picture: {picture}" }
            if both {
                p { class: "font-semibold", "data-testid": "slow-done", "Slow page loaded" }
            }
        }
    }
}
```

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/backend/ControlGallery.Api/Controllers/NetworkController.cs
    /// <summary>The gallery's picture (an SVG), answered after a delay: the resource the slow page waits for.</summary>
    /// <param name="ms">The delay in milliseconds (clamped to 0..<see cref="MaximumDelayMs"/>).</param>
    /// <param name="cancellationToken">Ends the wait when the browser gives up.</param>
    /// <returns>200 image/svg+xml, never stored.</returns>
    [HttpGet("slow-picture.svg")]
    [WireFile]
    public async Task<IActionResult> SlowPicture([FromQuery] int ms = 1500, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Math.Clamp(ms, 0, MaximumDelayMs), cancellationToken);
        Response.Headers.CacheControl = "no-store";
        return File(Encoding.UTF8.GetBytes(GalleryPicture.Svg), "image/svg+xml");
    }
```

The test waits for the one element:

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/NavigationTests.cs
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
- `onerror` sets "failed", so a broken resource ends the wait with a
  readable state instead of a time-out.

**See also.** "Wait for a page that moves on or loads late by itself" in
BLUEPRINTS-PlayTest-LocatorsAndActions.md.

### Say on a page opened in a new tab who opened it

**When you want this.** A test of a link with `target="_blank"` or a
`window.open` needs to know that the new page is the right one and how it
was opened. A target page that prints the query it was opened with and
whether it has an opener makes that a text assertion.

**The shape.** Both openers add `?from=...`. The target reads it with
`opened_query_value` (the router drops the query from the address; see "Keep
the query string a page was opened with" in
BLUEPRINTS-ApplicationStructure.md) and checks `window.opener()`.

**Code.**

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/popups.rs
            Section { title: "New tabs", id: "popup-section",
                div { class: "flex flex-wrap items-center gap-4",
                    a {
                        href: "/popup-target?from=link",
                        target: "_blank",
                        class: "text-sky-800 underline dark:text-sky-300",
                        "data-testid": "popup-link",
                        onclick: move |_| note(log, "Popup link followed"),
                        "Open the target in a new tab"
                    }
                    button {
                        class: BUTTON,
                        "data-testid": "popup-button",
                        onclick: move |_| {
                            let opened = web::window().open_with_url_and_target("/popup-target?from=window-open", "_blank");
                            note(log, match opened {
                                Ok(Some(_)) => "window.open: opened",
                                Ok(None) => "window.open: blocked",
                                Err(_) => "window.open: failed",
                            });
                        },
                        "Open with window.open"
                    }
                }
            }
        }
    }
}

/// The page the popups open: it says who opened it.
#[component]
pub fn PopupTarget() -> Element {
    let from = codebrix_webplatform::browser::opened_query_value("from").unwrap_or_else(|| "nobody".to_string());
    let has_opener = web::window().opener().map(|o| !o.is_null() && !o.is_undefined()).unwrap_or(false);
    rsx! {
        Page {
            title: "Popup target",
            description: "The page the popups page opens in a new tab.",
            p { "data-testid": "popup-target-marker", "This is the popup target page." }
            p { class: READOUT, "data-testid": "popup-opened-by", "Opened by: {from}" }
            p { class: READOUT, "data-testid": "popup-has-opener", "Has opener: {has_opener}" }
        }
    }
}
```

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/PopupTests.cs
    public async Task Window_open_opens_a_page_that_knows_its_opener()
    {
        await Page.GotoAsync("/popups");

        var popup = await Context.RunAndWaitForPageAsync(() => Page.GetByRole(AriaRole.Button, new() { Name = "Open with window.open" }).ClickAsync());

        await Expect(popup.GetByTestId("popup-opened-by")).ToHaveTextAsync("Opened by: window-open");
        await Expect(popup.GetByTestId("popup-has-opener")).ToHaveTextAsync("Has opener: true");
        (await popup.OpenerAsync()).Should().BeSameAs(Page);
        await Expect(Id("popups-status")).ToHaveTextAsync("window.open: opened");

        await popup.CloseAsync();
        popup.IsClosed.Should().BeTrue();
        Context.Pages.Should().HaveCount(1);
    }
```

**Watch for.**
- A link with `target="_blank"` gives the new page no opener in current
  browsers (the test asserts "Has opener: false"); `window.open` keeps it.
- The page logs "blocked" when `window.open` returns no window, so a popup
  blocker shows up in the status line.

**See also.** "Follow a popup or a new tab" in
BLUEPRINTS-PlayTest-DialogsFilesAndPopups.md.

### Publish a canvas's state as attributes on the canvas element

**Also seen in.** CodeBrix.WebPlatform.PlayTest AGENT-README "READING APPLICATION STATE"

**When you want this.** A WebGPU canvas, a game or a plot draws pixels a
test cannot read as text, and the state behind them lives in the
WebAssembly. Writing the few facts a test needs (ready, frames drawn,
surface size, adapter) as attributes on the canvas element lets the test
wait for them with the retrying `Expect`, and check the picture separately
with PixelStats.

**The shape.** The canvas renderer's `render` sets `data-frame-count` on
every frame and, on the first frame, `role="img"`, `data-state="ready"`,
`data-adapter` and `data-testid`; `data-surface` carries the drawing
surface's size in device pixels. The 2D canvas sets `data-state="ready"`
after drawing.

**Code.**

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/canvas.rs
        for error in graphics.take_errors() {
            web::console_error(&format!("canvas: {error}"));
        }
        self.frames += 1;
        // The state a test reads: on the canvas element itself (the application's attributes; the host sets none of
        // these). Every frame for the count; the rest does not change.
        if let Some(canvas) = web::element::<web_sys::Element>(WEBGPU_CANVAS_ID) {
            let _ = canvas.set_attribute("data-frame-count", &self.frames.to_string());
            if self.frames == 1 {
                // The canvas shows a picture: role img, so that its label is its accessible name (the canvas host
                // gives a decorative canvas its aria-label but no role, and a label on an element without a role is
                // not announced).
                let _ = canvas.set_attribute("role", "img");
                let _ = canvas.set_attribute("data-state", "ready");
                let _ = canvas.set_attribute("data-adapter", &self.adapter);
                let _ = canvas.set_attribute("data-testid", "webgpu-canvas");
            }
            let _ = canvas.set_attribute("data-surface", &format!("{width}x{height}"));
        }
    }
```

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/canvas.rs
    let _ = canvas.set_attribute("data-state", "ready");
}
```

The test waits for the ready canvas or the fallback, whichever the browser
gives:

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/MediaTests.cs
    public async Task The_WebGPU_canvas_is_drawn_or_says_WebGPU_is_unavailable()
    {
        await Page.GotoAsync("/canvas");
        var outcome = Page.Locator("#webgpu-canvas[data-state='ready']").Or(Page.GetByTestId("webgpu-fallback"));

        await Expect(outcome).ToBeVisibleAsync(new() { Timeout = 15000 });

        (await outcome.GetAttributeAsync("data-state")).Should().BeOneOf("ready", "unavailable");
        if (await Page.Locator("#webgpu-canvas[data-state='ready']").CountAsync() == 1)
        {
            await Expect(Page.GetByTestId("webgpu-canvas")).ToHaveAttributeAsync("data-surface", "320x180");
            await Expect(Page.GetByRole(AriaRole.Img, new() { Name = "The gallery picture drawn with WebGPU", Exact = false })).ToBeVisibleAsync();
        }
        else
        {
            await Expect(Page.GetByTestId("webgpu-fallback")).ToContainTextAsync("WebGPU is not available in this browser");
        }
    }
```

**Watch for.**
- The canvas host gives a decorative canvas an `aria-label` but no role; an
  element with a label and no role is not announced, so the page adds
  `role="img"` itself to make the label the accessible name.
- These are the application's own attributes: the canvas host sets none of
  them, so the names are yours to choose and document.
- Write the per-frame attribute cheaply (one `set_attribute`); the others
  only once.

**See also.** "Test a canvas page through the state it publishes" and "Measure
a canvas picture with PixelStats" in
BLUEPRINTS-PlayTest-CanvasAudioAndEvidence.md.

### Give a feature's fallback a test id and a data-state too

**Also seen in.** `CodeBrix.WebPlatform.WebGpu/samples/GraphicsDemo` (its `WebGpuBoundary` fallbacks)

**When you want this.** Whether a browser offers WebGPU depends on the
browser and the machine (Firefox has none here; Chrome can be started with
it off). A test that accepts either outcome needs both outcomes to be
findable, with the same attribute to tell them apart.

**The shape.** `WebGpuBoundary` renders its `fallback` when WebGPU is
unavailable. The fallback is a `role="status"` message with test id
`webgpu-fallback` and `data-state="unavailable"`, mirroring the canvas's
`data-state="ready"`, and it includes the library's advice text.

**Code.**

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/canvas.rs
            Section { title: "WebGPU", id: "webgpu-section",
                WebGpuBoundary {
                    fallback: |reason: GpuUnavailable| rsx! {
                        div {
                            role: "status",
                            "data-testid": "webgpu-fallback",
                            "data-state": "unavailable",
                            class: "rounded bg-amber-100 p-3 text-sm text-amber-900 dark:bg-amber-950 dark:text-amber-200",
                            "WebGPU is not available in this browser ({reason.advice()}), so the WebGPU picture is not drawn."
                        }
                    },
                    ShapesCanvas {}
                }
            }
```

**Watch for.**
- PlayTest can start Chrome and Edge with the GPU switched off
  (`PlayTestOptions.WebGpu = PlayTestWebGpu.Unavailable`) so a test can see
  the fallback on purpose; that holds for the application's whole life, so
  test the fallback with an application of its own (AGENT-README
  "WEBGPU").

**See also.** "Require a WebGPU adapter, or test the fallback" in
BLUEPRINTS-PlayTest-CanvasAudioAndEvidence.md.

### Show the state of a browser audio context as text

**Also seen in.** `CodeBrix.WebPlatform.Audio/samples/AudioDemo` (the audio add-in's demonstration)

**When you want this.** Sound cannot be asserted by a test, but whether an
audio context runs can. Showing the context's state as the browser reports
it, and whether the tone plays, gives a test (and a person checking a
muted machine) something to read.

**The shape.** The audio page keeps `state` and `playing` signals, updates
`state` from the context's `statechange` handler (run inside the Dioxus
runtime through `InApp`), and shows both in read-outs `audio-state` and
`tone-playing`. Opened as `/audio?autostart`, it starts the tone without a
click, to show what the browser's autoplay policy does.

**Code.**

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/audio.rs
#[component]
pub fn Audio() -> Element {
    let log: Log = use_signal(Vec::new);
    let state = use_signal(|| "none".to_string());
    let playing = use_signal(|| false);
    let tone = use_hook(|| Rc::new(RefCell::new(Tone::default())));
    let app = use_hook(web::InApp::capture);
    let autostart = use_hook(|| codebrix_webplatform::browser::opened_query_value("autostart").is_some());
    use_hook({
        let (tone, app) = (tone.clone(), app.clone());
        move || {
            if autostart {
                note(log, "Autostart requested");
                play(&tone, &app, log, state, playing);
            }
        }
    });
```

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/audio.rs
                p { class: READOUT, "data-testid": "audio-state", "Audio context: {state}" }
                p { class: READOUT, "data-testid": "tone-playing", "Tone playing: {playing}" }
```

The test drives it with and without a click:

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/MediaTests.cs
    [Fact]
    public async Task The_tone_runs_when_played_and_stops()
    {
        await Page.GotoAsync("/audio");

        await Page.GetByRole(AriaRole.Button, new() { Name = "Play tone" }).ClickAsync();

        await Expect(Id("audio-state")).ToHaveTextAsync("Audio context: running");
        await Expect(Id("tone-playing")).ToHaveTextAsync("Tone playing: true");

        await Page.GetByRole(AriaRole.Button, new() { Name = "Stop" }).ClickAsync();
        await Expect(Id("tone-playing")).ToHaveTextAsync("Tone playing: false");
        await Expect(Id("audio-status")).ToHaveTextAsync("Tone stopped");
    }

    [Fact]
    public async Task The_tone_starts_without_a_click_when_the_page_is_opened_to_start_it()
    {
        await Page.GotoAsync("/audio?autostart");

        await Expect(Id("audio-state")).ToHaveTextAsync("Audio context: running");
        await Expect(Id("tone-playing")).ToHaveTextAsync("Tone playing: true");
        await Expect(Id("audio-log")).ToContainTextAsync("Autostart requested");
    }
```

**Watch for.**
- A browser that requires a gesture leaves the context "suspended"; a test
  browser launched by PlayTest lets sound start without a gesture
  (`app.Audio.StartsWithoutUserGesture`).
- PlayTest's `app.Audio.WaitForRunningAsync(page)` observes the context from
  outside the page too (Chrome and Edge); assert state and an advancing
  clock, never an exact sample rate (AGENT-README "SOUND").

**See also.** "Test a page that plays sound" and "Observe a page's audio
context" in BLUEPRINTS-PlayTest-CanvasAudioAndEvidence.md; "Play a tone with
plain Web Audio and close it when the page goes" in
BLUEPRINTS-ControlsAndBrowserBehaviours.md.

## Pages and endpoints that exercise the tests on purpose

### Build controls that are ready only after a moment, to exercise waiting

**When you want this.** Real pages have buttons that enable after a load,
appear late, slide in, or sit under a spinner overlay. A gallery page with
each case on a known timer is how you prove (and show) that a browser
test's actions wait for an element to be actionable instead of failing or
clicking the wrong thing.

**The shape.** Signals for enabled / appeared / covered, flipped by one
task that sleeps a second when the page is shown (`use_hook` + `spawn`).
The moving button slides by a CSS keyframe rule (inline styles are refused
by the CSP). The covered button has an overlay that logs its own clicks, so
a test can prove the overlay was never clicked.

**Code.**

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/actions.rs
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
    });
```

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/actions.rs
            Section { title: "Ready after a moment", id: "waiting-section",
                div { class: "flex flex-wrap items-center gap-2",
                    button {
                        class: BUTTON,
                        disabled: !enabled(),
                        "data-testid": "enabled-later",
                        onclick: move |_| note(log, "Clicked: Enabled later"),
                        "Enabled later"
                    }
                    if appeared() {
                        button { class: BUTTON, "data-testid": "appears-later", onclick: move |_| note(log, "Clicked: Appeared later"), "Appeared later" }
                    }
                }
                div { class: "h-12",
                    button {
                        class: "{BUTTON} gallery-slide",
                        "data-testid": "moving-button",
                        onclick: move |_| note(log, "Clicked: Moving target"),
                        "Moving target"
                    }
                }
                div { class: "relative inline-block",
                    button { class: BUTTON, "data-testid": "covered-button", onclick: move |_| note(log, "Clicked: Covered button"), "Covered button" }
                    if covered() {
                        div {
                            class: "absolute -inset-2 flex items-center justify-center bg-amber-300 text-xs text-slate-900",
                            "data-testid": "overlay",
                            onclick: move |_| note(log, "Clicked: Overlay"),
                            "Overlay"
                        }
                    }
                }
            }
```

```css
/* From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/tailwind.css */
/* The actions page's moving button: slides right for one second, then stays where it stopped. */
@keyframes gallery-slide {
  from { transform: translateX(0); }
  to { transform: translateX(240px); }
}

.gallery-slide {
  animation: gallery-slide 1s ease-in-out forwards;
}
```

A test simply clicks; the action waits until the button is enabled,
present, still and uncovered:

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/ActionTests.cs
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
- Start the timers when the page is shown, not when the application
  starts, so the wait is the same however the test arrived.
- Give the overlay its own logged click handler: "the overlay was not
  clicked" is then an assertion on the log.

**See also.** "Let actions wait for a control that is not ready yet" in
BLUEPRINTS-PlayTest-LocatorsAndActions.md (every test of this page).

### Answer from the backend slowly, with a failure, or with known headers, on purpose

**When you want this.** Network behaviour is part of what a page does: the
"waiting..." state, the error message for a 500 and a 404, the headers a
response carries. Endpoints that do exactly one of these, every time, let a
test assert the page's handling with no route stubbing, and let a person
see it.

**The shape.** `NetworkController` has a fast JSON answer with a call
counter, an echo, a delay taken from the query string (clamped and
cancelled when the browser gives up), a 500 and a 404 with the platform's
problem body, and an answer with distinctive headers and a request id.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/backend/ControlGallery.Api/Controllers/NetworkController.cs
    /// <summary>The longest delay the delayed endpoints wait, in milliseconds.</summary>
    public const int MaximumDelayMs = 30000;

    /// <summary>The title of the 500 answer of <see cref="Fail"/>.</summary>
    public const string FailTitle = "The call failed on purpose.";

    /// <summary>The title of the 404 answer of <see cref="Missing"/>.</summary>
    public const string MissingTitle = "There is nothing at this address.";

    private readonly GalleryState state;

    /// <summary>Creates the controller.</summary>
    /// <param name="state">The backend's state.</param>
    public NetworkController(GalleryState state)
    {
        this.state = state;
    }

    /// <summary>A fast JSON answer.</summary>
    /// <returns>200 with the message "fast" and the call count.</returns>
    [HttpGet("fast")]
    [ProducesResponseType(typeof(FastAnswer), StatusCodes.Status200OK)]
    public IActionResult Fast()
    {
        Response.Headers.CacheControl = "no-store";
        return Ok(new FastAnswer { Message = "fast", Count = state.NextFast() });
    }

    /// <summary>Echoes the text it is sent.</summary>
    /// <param name="request">The text.</param>
    /// <returns>200 with the same text, its length and the echo count.</returns>
    [HttpPost("echo")]
    [ProducesResponseType(typeof(EchoAnswer), StatusCodes.Status200OK)]
    public IActionResult Echo([FromBody] EchoRequest request)
    {
        var text = request?.Text ?? "";
        var count = state.NoteEcho(text);
        return Ok(new EchoAnswer { Text = text, Length = text.Length, Count = count });
    }

    /// <summary>Answers after a delay.</summary>
    /// <param name="ms">The delay in milliseconds (clamped to 0..<see cref="MaximumDelayMs"/>).</param>
    /// <param name="cancellationToken">Ends the wait when the browser gives up.</param>
    /// <returns>200 with the delay used.</returns>
    [HttpGet("slow")]
    [ProducesResponseType(typeof(SlowAnswer), StatusCodes.Status200OK)]
    public async Task<IActionResult> Slow([FromQuery] int ms = 1000, CancellationToken cancellationToken = default)
    {
        var delay = Math.Clamp(ms, 0, MaximumDelayMs);
        await Task.Delay(delay, cancellationToken);
        return Ok(new SlowAnswer { DelayMs = delay });
    }

    /// <summary>Always fails with 500 and the standard problem body (code server_error).</summary>
    /// <remarks>
    /// The 204 declaration is never sent: the backend mapper needs every action to declare a success answer, and a
    /// 204 with no body gives the generated client a function that returns nothing on success.
    /// </remarks>
    /// <returns>500.</returns>
    [HttpGet("fail")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public IActionResult Fail()
        => new ApiProblemResult(new ApiProblem
        {
            Title = FailTitle,
            Status = StatusCodes.Status500InternalServerError,
            Code = ApiProblemCodes.ServerError,
        });

    /// <summary>Always answers 404 with the standard problem body (code not_found).</summary>
    /// <remarks>
    /// The 204 declaration is never sent: the backend mapper needs every action to declare a success answer (see
    /// <see cref="Fail"/>).
    /// </remarks>
    /// <returns>404.</returns>
    [HttpGet("missing")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public IActionResult Missing() => new ApiProblemResult(ApiProblems.NotFound(MissingTitle));

    /// <summary>
    /// An answer with distinctive headers: <c>X-Gallery-Demo: headers</c>, <c>X-Gallery-Request-Id: n</c>
    /// (the call count) and <c>Cache-Control: no-store</c>.
    /// </summary>
    /// <returns>200 with the header names and the request id.</returns>
    [HttpGet("headers")]
    [ProducesResponseType(typeof(HeadersAnswer), StatusCodes.Status200OK)]
    public IActionResult Headers()
    {
        var id = state.NextHeaders();
        Response.Headers["X-Gallery-Demo"] = "headers";
        Response.Headers["X-Gallery-Request-Id"] = id.ToString(CultureInfo.InvariantCulture);
        Response.Headers.CacheControl = "no-store";
        return Ok(new HeadersAnswer
        {
            HeaderNames = new List<string> { "X-Gallery-Demo", "X-Gallery-Request-Id", "Cache-Control" },
            RequestId = id,
        });
    }
```

The test observes the response and the page's message together:

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/NetworkTests.cs
    public async Task Failing_endpoints_answer_500_and_404_and_the_page_shows_why()
    {
        await Page.GotoAsync("/network");

        var failed = await Page.RunAndWaitForResponseAsync(
            () => Page.GetByRole(AriaRole.Button, new() { Name = "Call failing endpoint" }).ClickAsync(), "**/api/network/fail");
        failed.Status.Should().Be(500);
        failed.Ok.Should().BeFalse();
        (await failed.JsonAsync()).Value.GetProperty("code").GetString().Should().Be("server_error");
        await Expect(Id("result-fail")).ToHaveTextAsync("error 500 server_error: The call failed on purpose.");

        var missing = await Page.RunAndWaitForResponseAsync(
            () => Page.GetByRole(AriaRole.Button, new() { Name = "Call missing endpoint" }).ClickAsync(), "**/api/network/missing");
        missing.Status.Should().Be(404);
        await Expect(Id("result-missing")).ToHaveTextAsync("error 404 not_found: There is nothing at this address.");
    }
```

**Watch for.**
- Clamp a delay a caller can choose, and take the `CancellationToken` so a
  closed page does not keep the server waiting.
- An error status is a response, not a failed request: in PlayTest
  `RequestFailed` is only for network errors and aborts.
- `Cache-Control: no-store` on answers whose content changes per call keeps
  a counter honest across reloads.

**See also.** "Treat an HTTP error status as a response" and "Check a loading
state while a slow call is under way" in
BLUEPRINTS-PlayTest-NetworkAndRealTime.md.

### Echo what the backend received so a test can compare it field by field

**When you want this.** A form or an upload goes through serialisation on
the way to the backend. An answer that echoes what arrived (each field as
text, each file's size and hash) lets one assertion prove the whole path,
and shows a person what was sent.

**The shape.** `FormsController.Submit` keeps the post in the state service
and answers a `FormReceipt` with a summary and every field as text by its
camelCase name; the page sorts the fields and shows them in `form-result`.
`FilesController.Upload` answers name, size and lower-case SHA-256 per file,
which the page shows in `uploaded-*`.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/backend/ControlGallery.Api/Controllers/FormsController.cs
    /// <summary>Receives the form.</summary>
    /// <param name="submission">Every control of the form.</param>
    /// <returns>200 with the receipt; 400 validation_failed (field fullName) when the full name is blank.</returns>
    [HttpPost("submit")]
    [ProducesResponseType(typeof(FormReceipt), StatusCodes.Status200OK)]
    public IActionResult Submit([FromBody] FormSubmission submission)
    {
        if (submission == null || string.IsNullOrWhiteSpace(submission.FullName))
        {
            return new ApiProblemResult(ApiProblems.Validation("fullName", FullNameRequired));
        }

        var number = state.NoteFormPost(submission);
        var fields = new Dictionary<string, string>
        {
            ["fullName"] = submission.FullName ?? "",
            ["email"] = submission.Email ?? "",
            ["quantity"] = submission.Quantity ?? "",
            ["comments"] = submission.Comments ?? "",
            ["subscribe"] = submission.Subscribe ? "true" : "false",
            ["plan"] = submission.Plan ?? "",
            ["country"] = submission.Country ?? "",
            ["toppings"] = string.Join(",", submission.Toppings ?? new List<string>()),
            ["volume"] = submission.Volume.ToString(CultureInfo.InvariantCulture),
            ["date"] = submission.Date ?? "",
            ["time"] = submission.Time ?? "",
            ["colour"] = submission.Colour ?? "",
        };
        return Ok(new FormReceipt
        {
            Number = number,
            Summary = "Received #" + number.ToString(CultureInfo.InvariantCulture) + " from " + submission.FullName.Trim(),
            Fields = fields,
        });
    }
```

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/forms.rs
        spawn(async move {
            match forms::submit(&submission).await {
                Ok(receipt) => {
                    let mut fields: Vec<String> = receipt.fields.iter().map(|(k, v)| format!("{k}={v}")).collect();
                    fields.sort();
                    result.set(format!("{} | {}", receipt.summary, fields.join("; ")));
                    note(log, format!("submit: {}", receipt.summary));
                }
                Err(error) => {
                    result.set(format!("error: {}", error.message()));
                    note(log, format!("submit: error {}", error.message()));
                }
            }
        });
```

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/backend/ControlGallery.Api/Controllers/FilesController.cs
    /// <summary>Receives the files chosen in one input and answers what it saw of each.</summary>
    /// <param name="request">The files.</param>
    /// <returns>200 with name, size and SHA-256 per file; 400 when no file was sent.</returns>
    [HttpPost("upload")]
    [RequestSizeLimit(64 * 1024 * 1024)]
    [ProducesResponseType(typeof(UploadReceipt), StatusCodes.Status200OK)]
    public IActionResult Upload([FromBody] UploadRequest request)
    {
        if (request?.Files == null || request.Files.Count == 0)
        {
            return new ApiProblemResult(ApiProblems.Validation("files", "Choose at least one file."));
        }

        var received = new List<ReceivedFile>();
        foreach (var file in request.Files)
        {
            var bytes = file?.Content ?? Array.Empty<byte>();
            received.Add(new ReceivedFile
            {
                Name = file?.Name ?? "",
                Size = bytes.LongLength,
                Sha256 = Convert.ToHexStringLower(SHA256.HashData(bytes)),
            });
        }

        state.NoteUploads(received);
        return Ok(new UploadReceipt { Input = request.Input ?? "", Files = received });
    }
```

**Watch for.**
- Sort the echoed fields before showing them: a dictionary's order is not a
  contract, and the test asserts one exact line.
- Format numbers with the invariant culture on the backend so the echo does
  not depend on the server's locale.

**See also.** "Submit a form and check what the backend received" in
BLUEPRINTS-PlayTest-FormsKeyboardAndPointer.md; "Upload files from memory or
from disk" in BLUEPRINTS-PlayTest-DialogsFilesAndPopups.md.

## A backend a test can read and reset

### Keep everything the backend remembers in one singleton a test can read and clear

**Also seen in.** CodeBrix.WebPlatform.PlayTest AGENT-README "READING APPLICATION STATE"

**When you want this.** A browser test should check the backend's side too
(the form post arrived, the user is counted as signed in, the upload was
hashed) and must start every test from a clean backend. The frontend's
model lives in the browser and cannot be read from C#, but the backend's can.

**The shape.** One `GalleryState` class, registered with `AddSingleton`,
holds everything the controllers and the hub remember, behind one lock. It
has a `Reset()` that forgets everything and a `Snapshot()` copy for an HTTP
answer. Controllers and the hub take it by constructor injection. A test
that hosts the backend in-process (PlayTest's `PlayTestApplication`) reads
and clears it directly through `app.Services`.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/backend/ControlGallery.Api/State/GalleryState.cs
/// <summary>
/// Everything the backend remembers, in one singleton service, so that a test that runs the backend inside its own
/// process can read it (and prepare it) through the backend's services, and a test against a running backend can
/// read it with <c>GET /api/test/state</c> and clear it with <c>POST /api/test/reset</c>. Every member is safe to use
/// from several requests at once. Nothing here survives a restart.
/// </summary>
public sealed class GalleryState
{
    private readonly object gate = new object();
    private readonly List<string> signIns = new List<string>();
    private readonly HashSet<string> signedIn = new HashSet<string>();
    private readonly List<ReceivedFile> uploads = new List<ReceivedFile>();
    private readonly List<FormSubmission> formPosts = new List<FormSubmission>();
    private readonly List<ChatMessage> chatMessages = new List<ChatMessage>();
    private readonly List<string> echoTexts = new List<string>();
    private readonly List<string> webSocketMessages = new List<string>();
    private int fastCount;
    private int headersCount;

    /// <summary>The user names of every successful sign-in, oldest first (a name appears once per sign-in).</summary>
    public IReadOnlyList<string> SignIns
    {
        get { lock (gate) { return signIns.ToList(); } }
    }
```

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/backend/ControlGallery.Api/State/GalleryState.cs
    /// <summary>
    /// Forgets everything: sign-ins, uploads, form posts, chat and WebSocket messages, echo texts and the counters.
    /// A browser's session cookie stays valid (the cookie carries the session), but the user no longer appears in
    /// <see cref="SignedInUsers"/>.
    /// </summary>
    public void Reset()
    {
        lock (gate)
        {
            signIns.Clear();
            signedIn.Clear();
            uploads.Clear();
            formPosts.Clear();
            chatMessages.Clear();
            echoTexts.Clear();
            webSocketMessages.Clear();
            fastCount = 0;
            headersCount = 0;
        }
    }

    /// <summary>A copy of everything, for <c>GET /api/test/state</c>.</summary>
    /// <returns>The copy.</returns>
    public GalleryStateSnapshot Snapshot()
    {
        lock (gate)
        {
            return new GalleryStateSnapshot
            {
                SignIns = signIns.ToList(),
                SignedInUsers = signedIn.OrderBy(n => n, StringComparer.Ordinal).ToList(),
                Uploads = uploads.ToList(),
                FormPosts = formPosts.ToList(),
                ChatMessages = chatMessages.ToList(),
                EchoTexts = echoTexts.ToList(),
                WebSocketMessages = webSocketMessages.ToList(),
                FastCount = fastCount,
                HeadersCount = headersCount,
            };
        }
    }
}
```

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/backend/ControlGallery.Api/Program.cs
        // Everything the backend remembers, for the pages and for tests (one instance).
        builder.Services.AddSingleton<GalleryState>();
```

The in-process test fixture reads and clears it through the backend's
services (from the PlayTests project):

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

A test then asserts the page and the backend together:

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/FormTests.cs
    public async Task Submitting_without_a_name_shows_the_required_field_message()
    {
        await Page.GotoAsync("/forms");
        var fullName = Page.GetByLabel("Full name");

        await Page.GetByRole(AriaRole.Button, new() { Name = "Submit" }).ClickAsync();

        await Expect(Page.GetByRole(AriaRole.Alert)).ToHaveTextAsync("Enter your full name.");
        await Expect(fullName).ToHaveAttributeAsync("aria-invalid", "true");
        await Expect(fullName).ToHaveAccessibleErrorMessageAsync("Enter your full name.");
        await Expect(fullName).ToHaveAccessibleDescriptionAsync("Enter your full name.");
        await Expect(Id("form-result")).ToBeEmptyAsync();
        (await BackendStateAsync()).GetProperty("formPosts").GetArrayLength().Should().Be(0);
    }
```

**Watch for.**
- Every getter returns a copy taken under the lock; a test that reads while
  a request is still being handled never sees a list change under it.
- Nothing survives a restart, and `Reset` does not invalidate a browser's
  session cookie: the cookie carries the session, so a user cleared from
  `SignedInUsers` is still signed in for that browser.
- When the page's request may still be on its way, read with the
  application's `WaitForAsync` (AGENT-README "READING APPLICATION STATE")
  rather than once.

**See also.** "Read and reset the backend's state directly through its
services" in BLUEPRINTS-PlayTest-SetupAndFixtures.md (the fixture and base
class that call it before every test).

### Expose state and reset endpoints for a test that runs the backend in another process

**When you want this.** A test runs against a backend it does not host
(started with `PlayTestApplication.LaunchProcessAsync`, or reached with
`AttachAsync` at a running site), so `app.Services` is not available and it
cannot reach the backend's services. Two small HTTP hooks let it clear and
read the same state.

**The shape.** A controller under `/api/test` with `GET state` (the
snapshot, `Cache-Control: no-store`) and `POST reset` (204). It is marked
`[WireIgnore]`, so no frontend client function is generated for it and the
pages never call it; the POST still needs the request marker header like
every state-changing request.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/backend/ControlGallery.Api/Controllers/TestHooksController.cs
/// <summary>
/// The test hooks for a test that does not run the backend in its own process: read the backend's state, and clear
/// it between tests. Not part of the generated frontend code ([WireIgnore]): the pages never call it. The POST needs
/// the request marker like every state-changing request: <c>X-Requested-With: ControlGallery</c>.
/// </summary>
/// <remarks>
/// These hooks are open to anyone in every environment ([AllowAnonymous], no environment check) because this sample
/// is a test target and its state is test data only. A real application must gate such endpoints: map them only in
/// a test environment, or put them behind authorization, so that nobody can read or clear its real data.
/// </remarks>
[ApiController]
[AllowAnonymous]
[WireIgnore]
[Route("api/test")]
public sealed class TestHooksController : ControllerBase
{
    private readonly GalleryState state;

    /// <summary>Creates the controller.</summary>
    /// <param name="state">The backend's state.</param>
    public TestHooksController(GalleryState state)
    {
        this.state = state;
    }

    /// <summary>Everything the backend remembers.</summary>
    /// <returns>200 with a copy of <see cref="GalleryState"/>.</returns>
    [HttpGet("state")]
    [ProducesResponseType(typeof(GalleryStateSnapshot), StatusCodes.Status200OK)]
    public IActionResult GetState()
    {
        Response.Headers.CacheControl = "no-store";
        return Ok(state.Snapshot());
    }

    /// <summary>Forgets everything the backend remembers (<see cref="GalleryState.Reset"/>).</summary>
    /// <returns>204.</returns>
    [HttpPost("reset")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public IActionResult Reset()
    {
        state.Reset();
        return NoContent();
    }
}
```

The out-of-process fixture calls them with a plain `HttpClient`:

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/ControlGallery.Playwright.Tests/GalleryFixture.cs
    /// <summary>Clears what the backend remembers (POST /api/test/reset).</summary>
    /// <returns>The reset.</returns>
    public async Task ResetAsync()
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "api/test/reset");
        request.Headers.Add("X-Requested-With", "ControlGallery");
        using var response = await http.SendAsync(request);
        response.EnsureSuccessStatusCode();
    }

    /// <summary>What the backend remembers (GET /api/test/state), as JSON.</summary>
    /// <returns>The state.</returns>
    public async Task<JsonElement> BackendStateAsync()
    {
        var text = await http.GetStringAsync("api/test/state");
        using var document = JsonDocument.Parse(text);
        return document.RootElement.Clone();
    }
```

**Watch for.**
- The sample serves these hooks to anyone (`[AllowAnonymous]`, in every
  environment), which suits a demonstration backend whose state is test
  data. In an application with real data, keep such hooks out of production
  (register them only in a test environment, or require authorization).
- `X-Requested-With: ControlGallery` is the value of the backend's
  `[assembly: WireRequestMarker]`; without it the POST is refused before it
  reaches the controller.
- PlayTest itself has no HTTP-only API client: a plain `HttpClient` serves for
  calling a backend directly (AGENT-README.txt, WHAT THIS PACKAGE DOES NOT DO).
- Give the GET `Cache-Control: no-store`, so no cache answers with an old
  state.

**See also.** "Read and reset the backend's state directly through its
services" in BLUEPRINTS-PlayTest-SetupAndFixtures.md (the in-process
alternative); CodeBrix.WebPlatform AGENT-README.txt "[WireIgnore]".

### Give the tests fixed demonstration users

**When you want this.** Tests sign in as named users, and two users are
needed to test what one sees of the other (a live chat). Fixed users with
documented passwords make every test reproducible with no set-up call.

**The shape.** A static class holds the user names, passwords and display
names, with `Check` for the sign-in action and `Find` for the session
answers. The passwords are documented in the MAINTAINER-README; they are
test data, not secrets.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/backend/ControlGallery.Api/State/GalleryUsers.cs
/// <summary>
/// The fixed test users of the site. They are not secrets: the passwords are documented in MAINTAINER-README.txt
/// so that tests can sign in.
/// </summary>
public static class GalleryUsers
{
    /// <summary>The first test user's name.</summary>
    public const string Alice = "alice";

    /// <summary>The first test user's password.</summary>
    public const string AlicePassword = "alice-password";

    /// <summary>The second test user's name.</summary>
    public const string Bob = "bob";

    /// <summary>The second test user's password.</summary>
    public const string BobPassword = "bob-password";

    private static readonly Dictionary<string, (string Password, string DisplayName)> Users =
        new Dictionary<string, (string Password, string DisplayName)>(StringComparer.Ordinal)
        {
            [Alice] = (AlicePassword, "Alice Example"),
            [Bob] = (BobPassword, "Bob Example"),
        };

    /// <summary>Checks a user name and password (both exact, case-sensitive).</summary>
    /// <param name="userName">The user name.</param>
    /// <param name="password">The password.</param>
    /// <returns>The user when both match; otherwise null.</returns>
    public static SignedInUser Check(string userName, string password)
    {
        if (userName == null || password == null || !Users.TryGetValue(userName, out var user) || user.Password != password)
        {
            return null;
        }

        return new SignedInUser { UserName = userName, DisplayName = user.DisplayName };
    }

    /// <summary>The user of a known name.</summary>
    /// <param name="userName">The user name.</param>
    /// <returns>The user, or null when there is no such test user.</returns>
    public static SignedInUser Find(string userName)
    {
        if (userName == null || !Users.TryGetValue(userName, out var user))
        {
            return null;
        }

        return new SignedInUser { UserName = userName, DisplayName = user.DisplayName };
    }
```

**Watch for.**
- Use such a class only for a sample or test backend; a real application
  checks credentials against its own store.

**See also.** "Write a step several test classes share" in
BLUEPRINTS-PlayTest-SetupAndFixtures.md (the test side's constants for the
same two users).
