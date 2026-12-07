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
