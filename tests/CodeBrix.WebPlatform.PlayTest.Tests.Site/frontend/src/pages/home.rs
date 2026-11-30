//! Home: what the site is, and a link to every page (the same links as the header's navigation, as a list a test can
//! count and follow).

use dioxus::prelude::*;

use crate::routes::navigation;
use crate::ui::Page;

/// The home page.
#[component]
pub fn Home() -> Element {
    rsx! {
        Page { title: "Home",
            p { "data-testid": "home-intro",
                "The PlayTest Site is the fixture application of the CodeBrix.WebPlatform.PlayTest library's own tests: "
                "a standard CodeBrix.WebPlatform application with one page per kind of control and interaction."
            }
            ul { "data-testid": "home-pages", "aria-label": "Pages", class: "list-disc pl-6",
                for (route, label, id) in navigation().into_iter().skip(1) {
                    li { key: "{id}",
                        Link { to: route, class: "text-sky-800 underline dark:text-sky-300", "data-testid": "home-{id}", "{label}" }
                    }
                }
            }
        }
    }
}
