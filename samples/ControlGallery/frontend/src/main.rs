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
