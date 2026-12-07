# CodeBrix.WebPlatform.PlayTest Blueprints: Application structure

These recipes cover the frontend of a CodeBrix.WebPlatform application as a
whole: `main` and the root component that make the one set-up call, ask
who is signed in, link the generated stylesheet and start the router; the
Dioxus.toml and index.html that dx fills; the web-sys features listed one
per type a page touches; and one small module of browser helpers that the
pages share. Then the pages themselves - one Route enum inside one layout
with a not-found page, a query string kept although the router rewrites the
address, and a page that moves on by itself - and the styling: the one
rule a class cannot express kept in tailwind.css, a value that changes at
run time set without a style attribute, and a site that follows the
visitor's light or dark setting and the screen's orientation with variants
alone.

Every recipe comes from the ControlGallery sample, a standard frontend with
no JavaScript of its own under the platform's strict Content-Security-Policy.
Reach for this file when you start a frontend, add a page or a route, or
style a page under that policy.

This file is one of the CodeBrix.WebPlatform.PlayTest blueprints. The [index](BLUEPRINTS-Index.md)
lists every recipe across all of the blueprint files and explains the
conventions the code blocks follow.

## Recipes in this file

- [Set up the platform and ask who is signed in, in the root component](#set-up-the-platform-and-ask-who-is-signed-in-in-the-root-component)
- [Name the application and the page title for dx](#name-the-application-and-the-page-title-for-dx)
- [Load the generated stylesheet from the root component](#load-the-generated-stylesheet-from-the-root-component)
- [List exactly the web-sys features the pages use](#list-exactly-the-web-sys-features-the-pages-use)
- [Collect the application's browser helpers in one module](#collect-the-applications-browser-helpers-in-one-module)
- [Declare the pages in one Route enum with one layout and a not-found page](#declare-the-pages-in-one-route-enum-with-one-layout-and-a-not-found-page)
- [Keep the query string a page was opened with](#keep-the-query-string-a-page-was-opened-with)
- [Send the browser on to another page by itself](#send-the-browser-on-to-another-page-by-itself)
- [Put a rule that no utility class can express in tailwind.css](#put-a-rule-that-no-utility-class-can-express-in-tailwindcss)
- [Change one value at run time without a style attribute](#change-one-value-at-run-time-without-a-style-attribute)
- [Follow the visitor's light or dark setting with dark: variants](#follow-the-visitors-light-or-dark-setting-with-dark-variants)
- [Lay out for screen size and orientation with variants alone](#lay-out-for-screen-size-and-orientation-with-variants-alone)

## Related blueprints

- [BLUEPRINTS-ControlsAndBrowserBehaviours.md](BLUEPRINTS-ControlsAndBrowserBehaviours.md) - the controls and browser calls the pages are built from
- [BLUEPRINTS-BackendAndBuild.md](BLUEPRINTS-BackendAndBuild.md) - the build program that materializes this frontend, and the backend it talks to
- [BLUEPRINTS-PlayTest-MakingPagesTestable.md](BLUEPRINTS-PlayTest-MakingPagesTestable.md) - the page frame, navigation table, status line and signed-in header every page shares
- [BLUEPRINTS-PlayTest-StateAndEnvironment.md](BLUEPRINTS-PlayTest-StateAndEnvironment.md) - testing the colour scheme and orientation these layouts follow

---

## Starting the frontend

### Set up the platform and ask who is signed in, in the root component

**Also seen in.** CodeBrix.WebPlatform WorkSite main.rs

**When you want this.** Every platform frontend: the REST and SignalR
clients must know the backend's request marker and session refresh before
the first request, and the page must learn who is signed in.

**The shape.** `main` sets the panic hook, captures the opened query and
launches `App`. `App`'s first `use_hook` calls the generated
`configure_platform` with two closures that write the `SIGNED_IN` global
signal (a renewed session gives the user again; an ended one signs the page
out) and spawns one `auth::session()` question. The markup is the generated
stylesheet and the router. Nothing waits for the answer: the header shows
"Not signed in" until it arrives.

**Code.**

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/main.rs
//! The Control Gallery, served at the site root: a CodeBrix.WebPlatform application with one page per kind of control
//! and interaction - buttons and text, forms, keyboard and pointer, dialogs and menus, files, the clipboard, calls to
//! the backend and live updates, sign-in, the browser's environment, popups, a WebGPU canvas and plain browser audio.
//!
//! It is a standard CodeBrix.WebPlatform frontend: Rust and Dioxus compiled to WebAssembly, the generated client code,
//! the platform's strict Content-Security-Policy, no JavaScript of its own. Every control has a role, an accessible
//! name and a `data-testid`, and every page shows what happened in a status line (`role="status"`) and a log, so a
//! person can watch it and a test can read it.
//!
//! The pages are listed in `routes.rs`.

mod generated;
mod layout;
mod pages;
mod routes;
mod ui;
mod web;

use dioxus::prelude::*;

use crate::generated::api::auth;
use crate::generated::models::SignedInUser;
use crate::routes::Route;

/// The stylesheet the platform generates with Tailwind (build output, in assets/generated/).
const TAILWIND_CSS: Asset = asset!("/assets/generated/tailwind.css");

/// The gallery's picture (made for this sample). Served without a hash suffix, at the fixed address index.html names
/// as the site icon, so the browser never asks for a missing /favicon.ico.
pub const GALLERY_PICTURE: Asset = asset!("/assets/gallery-picture.svg", AssetOptions::builder().with_hash_suffix(false));

/// The signed-in user as the pages know it (None: nobody, or not known yet).
pub static SIGNED_IN: GlobalSignal<Option<SignedInUser>> = Signal::global(|| None);

fn main() {
    // A panic's message goes to the console as an error line, where a developer (or a test) can read it.
    std::panic::set_hook(Box::new(|info| web::console_error(&format!("panicked: {info}"))));
    // The router replaces the address with the route's own form, which drops a query string: keep it first.
    codebrix_webplatform::browser::capture_opened_query();
    dioxus::launch(App);
}

#[component]
fn App() -> Element {
    // The platform's REST and SignalR clients, set up for this backend on the first render: a renewed session gives
    // the user again, an ended one signs the page out. Then ask once who is signed in (the session cookie decides;
    // the answer is 200 either way).
    use_hook(|| {
        generated::configure_platform(
            |user: SignedInUser| *SIGNED_IN.write() = Some(user),
            || *SIGNED_IN.write() = None,
        );
        spawn(async move {
            if let Ok(session) = auth::session().await {
                *SIGNED_IN.write() = session.user;
            }
        });
    });
    rsx! {
        document::Stylesheet { href: TAILWIND_CSS }
        Router::<Route> {}
    }
}
```

**Watch for.**
- The stylesheet is build output (`assets/generated/tailwind.css`) written
  by the FrontendBuilder; `cargo` fails on a fresh clone until the build
  program has materialized the frontend once.

**See also.** "Make the one set-up call the backend's declarations generate" in
BLUEPRINTS-BackendAndBuild.md for what `configure_platform` is; "Keep the query
string a page was opened with", and "Send a panic's message to the console" in
BLUEPRINTS-ControlsAndBrowserBehaviours.md, for the two lines before
`dioxus::launch`; "Show who is signed in where every test can read it" in
BLUEPRINTS-PlayTest-MakingPagesTestable.md for the header that reads
`SIGNED_IN`. CodeBrix.WebPlatform AGENT-README.txt "THE ONE SET-UP CALL".

### Name the application and the page title for dx

**Also seen in.** every platform sample's Dioxus.toml

**When you want this.** Every platform frontend has a `Dioxus.toml` and an
`index.html`; keep them minimal.

**The shape.** `Dioxus.toml` gives the name and the title that fills
`{app_title}` in `index.html`; every page then sets its own title through
`set_title`. `index.html` links the icon at a fixed address and holds the
`#main` element.

**Code.**

```toml
# From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/Dioxus.toml
# Settings for `dx` (the Dioxus build tool). Only the application's name and the page title of index.html (it fills
# `{app_title}`; every page then sets its own title through codebrix_webplatform::browser::set_title).
[application]
name = "controlgallery"

[web.app]
title = "Control Gallery"
```

`index.html` is the page dx fills: the title from Dioxus.toml, the icon at
its fixed address, the light and dark page colours on `<body>`, and the
`#main` element the application mounts into:

```html
<!-- From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/index.html -->
<!DOCTYPE html>
<html lang="en">
    <head>
        <title>{app_title}</title>
        <meta content="text/html;charset=utf-8" http-equiv="Content-Type">
        <meta name="viewport" content="width=device-width, initial-scale=1">
        <meta charset="UTF-8">
        <link rel="icon" type="image/svg+xml" href="/assets/gallery-picture.svg">
    </head>
    <body class="min-h-dvh bg-white text-slate-900 antialiased dark:bg-slate-950 dark:text-slate-100">
        <div id="main"></div>
    </body>
</html>
```

**Watch for.**
- The icon `/assets/gallery-picture.svg` exists at that address because the
  asset is declared with `with_hash_suffix(false)` in `main.rs`; that also
  stops the browser asking for a missing `/favicon.ico`.
- No script, no inline style and no stylesheet link in index.html: the
  generated stylesheet is linked from the root component (see "Load the
  generated stylesheet from the root component").

### Load the generated stylesheet from the root component

**Also seen in.** the main.rs of every sample frontend

**When you want this.** Every frontend: the page has to link the generated stylesheet, and
its file name carries dx's content hash, which index.html cannot know.

**The shape.** A `const` Asset names the generated file with `asset!()`; the root component
renders `document::Stylesheet` with it before the router. dx copies the file into the site
under its hashed name and the link points at it. An asset that index.html names (here the
SVG picture used as the site icon) is declared with `with_hash_suffix(false)` instead, so
it keeps a fixed address.

**Code.**

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/main.rs
/// The stylesheet the platform generates with Tailwind (build output, in assets/generated/).
const TAILWIND_CSS: Asset = asset!("/assets/generated/tailwind.css");
```

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/main.rs
    rsx! {
        document::Stylesheet { href: TAILWIND_CSS }
        Router::<Route> {}
    }
```

**Watch for.**
- Put the base colours on `<body>` in index.html too (see "Follow the visitor's light or
  dark setting with dark: variants"), so the page has its colours before the application
  starts.
- Use `document::Stylesheet`, which adds a `<link>`; nothing inline. Dioxus's
  `document::Title` is refused by the policy (it runs a script); set the title with
  `codebrix_webplatform::browser::set_title`.

**See also.** "Set up the platform and ask who is signed in, in the root
component" for the whole root component; "Name the application and the page
title for dx" for index.html.

### List exactly the web-sys features the pages use

**Also seen in.** every platform sample's Cargo.toml

**When you want this.** A frontend that calls browser APIs through web-sys.
Each web-sys type is behind a cargo feature; turning on only the ones used
keeps compile time and size down, and a comment saying what they are for
keeps the list honest.

**The shape.** The shared crate by path (written by the build program), the
dioxus features, the WebGpu crates for one page, one web-sys feature per
type a page touches, js-sys / wasm-bindgen / wasm-bindgen-futures, and a
`devtools` feature for `dx serve`. The project file is the source of truth
for the versions.

**Code.**

```toml
# Adapted from CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/Cargo.toml
[dependencies]
# The platform's shared crate (the one set-up call, the REST and SignalR clients, the browser helpers), written into
# `platform/` by the build program; the generated client code (src/generated) uses it.
codebrix-webplatform = { path = "platform/codebrix-webplatform" }
dioxus = { version = "...", default-features = false, features = ["minimal", "web", "router", "document", "mounted", "asset"] }
serde = { version = "...", features = ["derive"] }
serde_json = "..."
# The canvas page only: the WebGPU context and canvas host (the CodeBrix.WebPlatform.WebGpu package's crate bundle)
# and the graphics library's SpriteBatch of shapes (the CodeBrix.WebPlatform.WebGpu.Graphics package's bundle).
codebrix-webgpu = "..."
codebrix-webgpu-graphics = "..."
# The browser, through its bindings, at the versions the platform's crate set carries. Every feature below is one
# a page uses: dialogs, the clipboard, storage, media queries, permissions, a WebSocket, a 2D canvas, plain Web Audio,
# a shadow root, files and drag data.
web-sys = { version = "...", features = [
    "AudioContext",
    # ...
    "BeforeUnloadEvent",
    "BinaryType",
    "CanvasRenderingContext2d",
    "Clipboard",
    # ...
    "WebSocket",
    "WheelEvent",
    "Window",
    "console",
] }
js-sys = "..."
wasm-bindgen = "..."
wasm-bindgen-futures = "..."

[features]
# Hot reload for `dx serve`; never enabled for a build that ships.
devtools = ["dioxus/devtools"]
```

**Watch for.**
- The `mounted` dioxus feature is what gives `onmounted` and
  `MountedEvent::set_focus` (the menu and the canvases use them).
- The web-sys and wasm-bindgen versions must be the ones the platform's
  crate set carries (the comment says so); the frontend builds offline from
  the vendored crates.
- Each web-sys recipe in BLUEPRINTS-ControlsAndBrowserBehaviours.md names
  the features it needs; add them here as a page starts to use a type.

**See also.** "Set the frontend's release profile and leave strip out" in
BLUEPRINTS-BackendAndBuild.md for the rest of this Cargo.toml; "Know what the
FrontendBuilder writes into .cargo" there for where the crates come from.

### Collect the application's browser helpers in one module

**Also seen in.** CodeBrix.WebPlatform WorkSite platform.rs

**When you want this.** Many pages need the window, the document, an
element by id as a typed element, a sleep, and a JavaScript value's text.
One small module keeps those `expect`s and casts in one place.

**The shape.** `web::window()`, `web::document()`, `web::element::<T>(id)`
(None when missing or of another type), `web::sleep(ms)` over the platform's
`browser::sleep_ms`, and `web::js_text` for an error's message.

**Code.**

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/web.rs
//! Small helpers on the browser (Rust only, through web-sys and js-sys; no JavaScript of the site's own): the window
//! and document, elements by id, the console, timers, key chords, base64, and running a browser callback inside the
//! application's Dioxus runtime.

use std::rc::{Rc, Weak};

use dioxus::dioxus_core::{Runtime, ScopeId};
use wasm_bindgen::{JsCast, JsValue};

/// The page's window.
pub fn window() -> web_sys::Window {
    web_sys::window().expect("the frontend runs in a page")
}

/// The page's document.
pub fn document() -> web_sys::Document {
    window().document().expect("the page has a document")
}

/// The element of an id, as the type asked for (None when there is none, or it is another kind of element).
pub fn element<T: JsCast>(id: &str) -> Option<T> {
    document().get_element_by_id(id).and_then(|e| e.dyn_into::<T>().ok())
}
```

**Watch for.**
- `element::<T>` uses `dyn_into`, so asking for the wrong element type gives
  `None` instead of a panic.

**See also.** "Run a browser callback inside the application's Dioxus runtime"
and "Write to the browser console at each level" in
BLUEPRINTS-ControlsAndBrowserBehaviours.md for the rest of the module.

## Pages and navigation

### Declare the pages in one Route enum with one layout and a not-found page

**Also seen in.** every platform sample's routes.rs

**When you want this.** Every page with a real address (open directly,
back, forward, reload all work), one layout around all of them, and a page
for any other address.

**The shape.** A `Routable` enum with `#[layout(SiteLayout)]`, one
`#[route]` per page, and a catch-all `#[route("/:..segments")]` whose
component takes the segments. The module allows `unreachable_code` for the
derive's catch-all code. The not-found page shows the path and a link home;
the backend answers every unknown non-API address with the application's
page, so the router decides.

**Code.**

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/routes.rs
//! The pages, inside the one layout (`SiteLayout`), in the order of the navigation. Each has a real address, so it can
//! be opened directly, and back, forward and reload work.
//!
//! The router macro's code for the catch-all route (`/:..segments`) has a call the compiler reports as unreachable
//! (with the Dioxus Routable derive that the frontend's Cargo.toml pins); the lint is allowed here, in the module that
//! holds the Routable enum and nothing else of the application's logic.
#![allow(unreachable_code)]

use dioxus::prelude::*;

use crate::layout::SiteLayout;
use crate::pages::actions::Actions;
use crate::pages::audio::Audio;
use crate::pages::canvas::Canvas;
use crate::pages::clipboard::Clipboard;
use crate::pages::dialogs::Dialogs;
use crate::pages::environment::Environment;
use crate::pages::files::Files;
use crate::pages::forms::Forms;
use crate::pages::home::Home;
use crate::pages::input::InputPage;
use crate::pages::locators::Locators;
use crate::pages::navigation::{NotFound, Redirect, Redirected, SlowPage};
use crate::pages::network::Network;
use crate::pages::popups::{PopupTarget, Popups};
use crate::pages::state::StatePage;

/// The pages.
#[derive(Clone, Debug, PartialEq, Routable)]
#[rustfmt::skip]
pub enum Route {
    #[layout(SiteLayout)]
        #[route("/")]
        Home {},
        #[route("/locators")]
        Locators {},
        #[route("/actions")]
        Actions {},
        #[route("/forms")]
        Forms {},
        #[route("/input")]
        InputPage {},
        #[route("/dialogs")]
        Dialogs {},
        #[route("/files")]
        Files {},
        #[route("/clipboard")]
        Clipboard {},
        #[route("/network")]
        Network {},
        #[route("/state")]
        StatePage {},
        #[route("/environment")]
        Environment {},
        #[route("/popups")]
        Popups {},
        #[route("/popup-target")]
        PopupTarget {},
        #[route("/canvas")]
        Canvas {},
        #[route("/audio")]
        Audio {},
        #[route("/slow")]
        SlowPage {},
        #[route("/redirect")]
        Redirect {},
        #[route("/redirected")]
        Redirected {},
        #[route("/:..segments")]
        NotFound { segments: Vec<String> },
}
```

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/navigation.rs
/// An address the site does not have (the backend still answers the application's page; the router shows this).
#[component]
pub fn NotFound(segments: Vec<String>) -> Element {
    let path = format!("/{}", segments.join("/"));
    rsx! {
        Page {
            title: "Page not found",
            description: "The gallery has no page at this address.",
            p { "data-testid": "not-found-path", "There is no page at {path}." }
            Link { to: Route::Home {}, "data-testid": "not-found-home", "Go to the home page" }
        }
    }
}
```

**Watch for.**
- Keep the lint allowance in the module that holds only the enum, as the
  sample does, so it hides nothing else.
- A test sees status 200 for an unknown address (the backend served the
  application) and asserts the not-found text.

**See also.** "Check the page-not-found route" in
BLUEPRINTS-PlayTest-LocatorsAndActions.md; "Frame every page with its browser
title, one level-1 heading and a description" in
BLUEPRINTS-PlayTest-MakingPagesTestable.md for the `Page` component every page
uses.

### Keep the query string a page was opened with

**When you want this.** A page is opened as `/audio?autostart` or
`/popup-target?from=link`, but its route declares no query. The router
replaces the address with the route's own form when it starts, which drops
the query string.

**The shape.** `capture_opened_query()` as one of the first lines of
`main`, before `dioxus::launch`; pages read values with
`opened_query_value(name)` (`Some("")` for a name without a value).

**Code.**

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/main.rs
fn main() {
    // A panic's message goes to the console as an error line, where a developer (or a test) can read it.
    std::panic::set_hook(Box::new(|info| web::console_error(&format!("panicked: {info}"))));
    // The router replaces the address with the route's own form, which drops a query string: keep it first.
    codebrix_webplatform::browser::capture_opened_query();
    dioxus::launch(App);
}
```

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/audio.rs
    let autostart = use_hook(|| codebrix_webplatform::browser::opened_query_value("autostart").is_some());
```

**Watch for.**
- The address shows `/popup-target` afterwards; a test asserts the page's
  text, not the URL's query.

**See also.** "Say on a page opened in a new tab who opened it" in
BLUEPRINTS-PlayTest-MakingPagesTestable.md for a page that reads its opened
query; CodeBrix.WebPlatform AGENT-README.txt `codebrix_webplatform::browser`.

### Send the browser on to another page by itself

**When you want this.** A page that forwards after a moment (after an
action, a timeout, or an outdated address).

**The shape.** `use_navigator()` and a task from `use_hook` that sleeps and
then calls `navigator.replace(Route::Redirected {})`, so the redirecting
page does not stay in the history.

**Code.**

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/navigation.rs
/// How long the redirecting page waits before it moves on, in milliseconds.
pub const REDIRECT_MS: u32 = 500;
```

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/navigation.rs
/// The page that moves on by itself.
#[component]
pub fn Redirect() -> Element {
    let navigator = use_navigator();
    use_hook(move || {
        spawn(async move {
            web::sleep(REDIRECT_MS).await;
            navigator.replace(Route::Redirected {});
        });
    });
    rsx! {
        Page {
            title: "Redirecting",
            description: "This page moves on to another address by itself, half a second after it appears.",
            p { "data-testid": "redirect-message", "Moving on to the next page..." }
        }
    }
}
```

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/web.rs
/// Waits `milliseconds` (a browser timer).
pub async fn sleep(milliseconds: u32) {
    codebrix_webplatform::browser::sleep_ms(milliseconds as i32).await;
}
```

**Watch for.**
- `replace` rather than `push`: Back from the new page goes to the page
  before the redirecting one, not into the redirect again.

**See also.** "Wait for a page that moves on or loads late by itself" in
BLUEPRINTS-PlayTest-LocatorsAndActions.md for the test side.

## Styling under the platform's policy

### Put a rule that no utility class can express in tailwind.css

**When you want this.** You need CSS that utility classes cannot say - a keyframe animation
with its own path, say - and the Content-Security-Policy forbids `style` attributes and
inline `<style>` elements. The input stylesheet is a normal CSS file: rules written below the
two Tailwind lines go into the generated stylesheet as they are.

**The shape.** tailwind.css holds the `@keyframes` rule and one class that uses it. The Rust
markup adds that class beside the utility classes like any other class name.

**Code.**

```css
/* From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/tailwind.css */
@import "tailwindcss";
@source "./src/**/*.rs";

/*
  The Control Gallery's own rules (everything else is Tailwind classes in the Rust source). The site's
  Content-Security-Policy allows stylesheets from the site only and no inline style attributes, so a rule a class
  cannot express lives here.
*/

/* The actions page's moving button: slides right for one second, then stays where it stopped. */
@keyframes gallery-slide {
  from { transform: translateX(0); }
  to { transform: translateX(240px); }
}

.gallery-slide {
  animation: gallery-slide 1s ease-in-out forwards;
}
```

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/actions.rs
                div { class: "h-12",
                    button {
                        class: "{BUTTON} gallery-slide",
                        "data-testid": "moving-button",
                        onclick: move |_| note(log, "Clicked: Moving target"),
                        "Moving target"
                    }
```

**Watch for.**
- The comment in the file states the rule the samples follow: everything is Tailwind classes
  in the Rust source; only what a class cannot express lives in tailwind.css.
- `"{BUTTON} gallery-slide"` interpolates a constant into the class string. That is safe for
  the scanner because the constant's own definition is a complete literal elsewhere in the
  source (see "Make every class name visible to the scanner" in the
  CodeBrix.WebPlatform blueprints).
- `@source "./src/**/*.rs"` is what makes Tailwind see the classes in the
  Rust source; without it the generated stylesheet lacks them.

**See also.** "Change one value at run time without a style attribute" for a
value no class can follow; "Let actions wait for a control that is not ready
yet" in BLUEPRINTS-PlayTest-LocatorsAndActions.md for what the moving button is
there to test.

### Change one value at run time without a style attribute

**When you want this.** A value that changes continuously - a slider thumb's position - which
no fixed set of classes can follow, under a policy that refuses inline `style` attributes.

**The shape.** Dioxus's style properties written as attributes on an element (`left:
"{slider}%"`) are set through the element's style object rather than written into a `style`
attribute, which the policy allows (the sample's MAINTAINER-README: "placed through the
element's style object (CSSOM, allowed)"). Everything else about the element stays in its
class list. The other way is to snap the value to a fixed set of whole classes.

**Code.**

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/input.rs
                    div {
                        class: "pointer-events-none absolute top-0 h-8 w-2 -translate-x-1/2 rounded bg-sky-700",
                        "data-testid": "pointer-slider-thumb",
                        left: "{slider}%",
                    }
```

```text
# From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/MAINTAINER-README.txt
  - Inline style attributes are refused by the policy: the moving button's
    animation is a keyframe rule in frontend/tailwind.css; the slider's thumb
    is placed through the element's style object (CSSOM, allowed).
```

**Watch for.**
- Keep this for the one value that must move; the rest of the look stays in classes.
- The thumb is `pointer-events-none`, so the pointer events reach the track that holds the
  pointer capture.

**See also.** "Build a slider dragged with pointer events and stepped with the
keys" in BLUEPRINTS-ControlsAndBrowserBehaviours.md for the whole slider.

## Light, dark and the shape of the screen

### Follow the visitor's light or dark setting with dark: variants

**Also seen in.** every page of ControlGallery; CodeBrix.WebPlatform.WebGpu GraphicsDemo's backend
page at "/" does the same in plain CSS (`color-scheme: light dark` and a
`prefers-color-scheme: dark` media query in its wwwroot/site.css)

**When you want this.** The site should be light or dark as the visitor's system is, with no
switch of its own. It also lets browser tests emulate either scheme.

**The shape.** No configuration: Tailwind's `dark:` variant follows the browser's
`prefers-color-scheme` by default. index.html gives `<body>` both pairs of colours, and every
component writes its light classes followed by the `dark:` ones in the same complete
literal. Variants stack (`dark:portrait:border-slate-700`, `dark:hover:bg-sky-900`).

**Code.**

```html
<!-- From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/index.html -->
    <body class="min-h-dvh bg-white text-slate-900 antialiased dark:bg-slate-950 dark:text-slate-100">
```

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/layout.rs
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

A swatch that shows which scheme the page is in (white in light, black in dark):

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/environment.rs
            Section { title: "Colour scheme", id: "scheme-section",
                p { class: READOUT, "data-testid": "color-scheme", "Colour scheme: {s.scheme}" }
                div {
                    class: "h-16 w-full rounded bg-white ring-1 ring-slate-300 dark:bg-black dark:ring-slate-700",
                    "data-testid": "scheme-swatch",
                    role: "img",
                    "aria-label": "A swatch: white in the light scheme, black in the dark scheme",
                }
```

**Watch for.**
- Do not put `scheme-light` or `scheme-dark` on `<html>` in an application that follows the
  system: those classes fix the browser's own controls to one scheme. ControlGallery leaves
  `<html>` without a class.
- Every colour class needs its `dark:` partner; a forgotten one shows as a light panel in the
  dark scheme. Keeping the pairs in a few shared constants (`INPUT`, `LINK` in ui.rs) keeps
  them together.
- A browser test that emulates the dark scheme sees the change at once
  (`EmulateMediaAsync_switches_the_whole_site_to_the_dark_scheme_and_back` in the gallery's
  tests); the swatch gives a pixel check a colour it can tell apart in each scheme.

**See also.** "Read the viewport, orientation and colour scheme, and follow
their changes" in BLUEPRINTS-ControlsAndBrowserBehaviours.md for reading the
scheme in code; "Switch the page to the dark colour scheme" in
BLUEPRINTS-PlayTest-StateAndEnvironment.md.

### Lay out for screen size and orientation with variants alone

**Also seen in.** CodeBrix.WebPlatform WorkSite layouts/app_shell.rs (sidebar from `lg:`, top
bar and bottom tab bar below it, `pb-[env(safe-area-inset-bottom)]`); ApplicationSplitter
(wide tables kept inside their card on a narrow screen); CodeBrix.WebPlatform.WebGpu
GraphicsDemo graphics frontend (`sm:grid-cols-2`)

**When you want this.** The layout changes with the screen - a side column on a wide or
landscape screen, a row of links above the page on a narrow or portrait one - and you want
no resize listener, no signal and no Rust code for it.

**The shape.** Breakpoint variants (`sm:`, `md:`, `lg:`) switch at widths; Tailwind's
`landscape:` and `portrait:` variants switch on the viewport's orientation. ControlGallery's
layout uses the orientation variants only: a two-column grid in landscape, a bordered row in
portrait.

**Code.**

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/layout.rs
//! The one layout: the site's name and who is signed in, the navigation to every page (the router's links: real
//! addresses, no page load), and the page.
//!
//! The layout follows the screen's orientation with Tailwind's `landscape:` and `portrait:` variants alone (no code):
//! in landscape the navigation is a column beside the page, in portrait a row of links above it.
```

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/layout.rs
            div { class: "mx-auto max-w-7xl px-4 py-4 landscape:grid landscape:grid-cols-[12rem_1fr] landscape:gap-8",
                nav { class: "portrait:mb-4 portrait:border-b portrait:border-slate-300 portrait:pb-3 dark:portrait:border-slate-700", "aria-label": "Main", "data-testid": "main-nav",
                    ul { class: "flex flex-wrap gap-x-4 gap-y-1 text-sm landscape:flex-col landscape:flex-nowrap",
```

**Watch for.**
- Write the arbitrary grid template whole (`landscape:grid-cols-[12rem_1fr]`; Tailwind's
  arbitrary values write a space as an underscore).
- The page column is `main { class: "min-w-0", ... }` in the same layout, so a wide child
  cannot stretch the grid.
- The variants follow the browser's media queries, so a browser test that changes the
  viewport to portrait sees the change at once
  (`Layout_puts_the_navigation_beside_the_page_in_landscape_and_above_it_in_portrait`).
- "No horizontal overflow at 360 px" (from WorkSite's MAINTAINER-README) is a useful
  acceptance line for any responsive layout.

**See also.** "Run a test in portrait" in
BLUEPRINTS-PlayTest-SetupAndFixtures.md.
