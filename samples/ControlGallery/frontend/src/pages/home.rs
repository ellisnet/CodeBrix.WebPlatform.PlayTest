//! Home: what the gallery is, and a link to every page with a sentence on what it shows (the same links as the
//! layout's navigation, as a list).

use dioxus::prelude::*;

use crate::routes::pages;
use crate::ui::{Page, LINK};

/// The home page.
#[component]
pub fn Home() -> Element {
    rsx! {
        Page {
            title: "Home",
            description: "A tour of the controls and interactions of a CodeBrix.WebPlatform application, one page each.",
            p { class: "max-w-3xl", "data-testid": "home-intro",
                "The Control Gallery is a CodeBrix.WebPlatform application written in Rust and compiled to WebAssembly, "
                "with no JavaScript of its own. Each page shows one group of controls; whatever you do there is written "
                "into the page's status line and event log, so you can see what happened."
            }
            ul { "data-testid": "home-pages", "aria-label": "Pages", class: "space-y-1",
                for page in pages().into_iter().skip(1) {
                    li { key: "{page.id}",
                        Link { to: page.route, class: LINK, "data-testid": "home-{page.id}", "{page.label}" }
                        span { class: "text-sm text-slate-600 dark:text-slate-400", " - {page.summary}" }
                    }
                }
            }
        }
    }
}
