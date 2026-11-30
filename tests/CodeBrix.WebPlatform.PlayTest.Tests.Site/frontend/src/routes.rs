//! The pages, inside the one layout (`SiteLayout`), in the order of the navigation. Each has a real address, so a
//! test can open it directly, and back, forward and reload work.
//!
//! The router macro's code for the catch-all route (`/:..segments`) has a call the compiler reports as unreachable
//! (Dioxus 0.7.10's Routable derive with this Rust release); the lint is allowed here, in the module that holds the
//! Routable enum and nothing else of the application's logic.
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

/// The navigation: every page a visitor opens from the header, with its label and test id.
pub fn navigation() -> Vec<(Route, &'static str, &'static str)> {
    vec![
        (Route::Home {}, "Home", "nav-home"),
        (Route::Locators {}, "Locators", "nav-locators"),
        (Route::Actions {}, "Actions", "nav-actions"),
        (Route::Forms {}, "Forms", "nav-forms"),
        (Route::InputPage {}, "Keyboard and pointer", "nav-input"),
        (Route::Dialogs {}, "Dialogs", "nav-dialogs"),
        (Route::Files {}, "Files", "nav-files"),
        (Route::Clipboard {}, "Clipboard", "nav-clipboard"),
        (Route::Network {}, "Network", "nav-network"),
        (Route::StatePage {}, "State", "nav-state"),
        (Route::Environment {}, "Environment", "nav-environment"),
        (Route::Popups {}, "Popups", "nav-popups"),
        (Route::Canvas {}, "Canvas", "nav-canvas"),
        (Route::Audio {}, "Audio", "nav-audio"),
        (Route::SlowPage {}, "Slow page", "nav-slow"),
        (Route::Redirect {}, "Redirect", "nav-redirect"),
    ]
}
