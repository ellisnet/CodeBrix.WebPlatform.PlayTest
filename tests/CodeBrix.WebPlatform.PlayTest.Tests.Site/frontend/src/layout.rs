//! The one layout: the site's name, the navigation to every page (the router's links: real addresses, no page load),
//! who is signed in, and the page.

use dioxus::prelude::*;

use crate::routes::{navigation, Route};
use crate::SIGNED_IN;

/// The layout around every page.
#[component]
pub fn SiteLayout() -> Element {
    let user = SIGNED_IN();
    rsx! {
        div { class: "min-h-dvh",
            header { class: "border-b border-slate-300 bg-slate-100 dark:border-slate-700 dark:bg-slate-900",
                div { class: "mx-auto flex max-w-6xl items-center justify-between px-4 pt-3",
                    span { class: "font-semibold text-sky-800 dark:text-sky-300", "data-testid": "site-name", "PlayTest Site" }
                    span { class: "text-xs", "data-testid": "header-user",
                        match user {
                            Some(user) => rsx! { "Signed in as {user.user_name}" },
                            None => rsx! { "Not signed in" },
                        }
                    }
                }
                nav { class: "mx-auto max-w-6xl px-4 py-2", "aria-label": "Main",
                    ul { class: "flex flex-wrap gap-x-4 gap-y-1 text-sm",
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
            }
            main { class: "mx-auto max-w-6xl px-4 py-6", Outlet::<Route> {} }
        }
    }
}
