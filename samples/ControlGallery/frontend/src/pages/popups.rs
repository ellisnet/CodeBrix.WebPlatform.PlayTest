//! Popups: a link that opens another page of the site in a new tab (target="_blank") and a button that opens one with
//! window.open; the page they open says which of the two opened it (the query string it was opened with).

use dioxus::prelude::*;

use crate::ui::{note, Log, Page, Section, StatusLog, BUTTON, READOUT};
use crate::web;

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
