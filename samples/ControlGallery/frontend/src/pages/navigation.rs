//! Navigation waits: a page that waits on the backend (a delayed JSON answer and a picture the backend answers late)
//! before it says it is loaded; a page that sends the browser on to another address by itself, a moment after it
//! appears; the page it sends it to; and the page for an address the site does not have.

use dioxus::prelude::*;

use crate::generated::api::network;
use crate::routes::Route;
use crate::ui::{note, Log, Page, StatusLog, READOUT};
use crate::web;

/// How long the slow page's backend resources take, in milliseconds.
pub const SLOW_MS: i32 = 1500;

/// How long the redirecting page waits before it moves on, in milliseconds.
pub const REDIRECT_MS: u32 = 500;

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

/// The page the redirect lands on.
#[component]
pub fn Redirected() -> Element {
    rsx! {
        Page {
            title: "Redirected",
            description: "The page the redirecting page sends the browser to.",
            p { "data-testid": "redirected-message", "You were sent here by the redirecting page." }
        }
    }
}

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
