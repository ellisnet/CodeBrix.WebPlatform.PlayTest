//! The PlayTest Site, served at the site root: the fixture application the CodeBrix.WebPlatform.PlayTest library's
//! own tests drive. A standard CodeBrix.WebPlatform frontend (Rust and Dioxus compiled to WebAssembly, the generated
//! client code, the strict Content-Security-Policy, no JavaScript of its own), with one page per kind of control and
//! interaction. Every interactive element has a native element or ARIA role, an accessible name and a `data-testid`;
//! every page writes what happened into a status line (`role="status"`) and a log, because a test cannot read the
//! WebAssembly's state directly.
//!
//! The pages are listed in `routes.rs` (and, with their test ids, in MAINTAINER-README.txt).

mod generated;
mod layout;
mod pages;
mod routes;
mod ui;
mod web;

use dioxus::prelude::*;

use crate::generated::models::SignedInUser;
use crate::routes::Route;

/// The stylesheet the platform generates with Tailwind (build output, in assets/generated/).
const TAILWIND_CSS: Asset = asset!("/assets/generated/tailwind.css");

/// The fixture's picture (created for this fixture). Served without a hash suffix, at the fixed address index.html
/// names as the site icon, so the browser never asks for a missing /favicon.ico.
pub const FIXTURE_PICTURE: Asset = asset!("/assets/fixture-picture.svg", AssetOptions::builder().with_hash_suffix(false));

/// The signed-in user as the pages know it (None: nobody, or not known yet).
pub static SIGNED_IN: GlobalSignal<Option<SignedInUser>> = Signal::global(|| None);

fn main() {
    // A panic's message goes to the console as an error line, so that a test can read it back.
    std::panic::set_hook(Box::new(|info| web::console_error(&format!("panicked: {info}"))));
    // The router replaces the address with the route's own form, which drops a query string: keep it first.
    codebrix_webplatform::browser::capture_opened_query();
    dioxus::launch(App);
}

#[component]
fn App() -> Element {
    // The platform's REST and SignalR clients, set up for this backend on the first render: a renewed session gives
    // the user again, an ended one signs the page out.
    use_hook(|| {
        generated::configure_platform(
            |user: SignedInUser| *SIGNED_IN.write() = Some(user),
            || *SIGNED_IN.write() = None,
        )
    });
    rsx! {
        document::Stylesheet { href: TAILWIND_CSS }
        Router::<Route> {}
    }
}
