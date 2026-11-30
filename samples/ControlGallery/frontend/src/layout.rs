//! The one layout: the site's name and who is signed in, the navigation to every page (the router's links: real
//! addresses, no page load), and the page.
//!
//! The layout follows the screen's orientation with Tailwind's `landscape:` and `portrait:` variants alone (no code):
//! in landscape the navigation is a column beside the page, in portrait a row of links above it.

use dioxus::prelude::*;

use crate::routes::{navigation, Route};
use crate::ui::SITE_NAME;
use crate::SIGNED_IN;

/// The layout around every page.
#[component]
pub fn SiteLayout() -> Element {
    let user = SIGNED_IN();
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
            div { class: "mx-auto max-w-7xl px-4 py-4 landscape:grid landscape:grid-cols-[12rem_1fr] landscape:gap-8",
                nav { class: "portrait:mb-4 portrait:border-b portrait:border-slate-300 portrait:pb-3 dark:portrait:border-slate-700", "aria-label": "Main", "data-testid": "main-nav",
                    ul { class: "flex flex-wrap gap-x-4 gap-y-1 text-sm landscape:flex-col landscape:flex-nowrap",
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
                main { class: "min-w-0", "data-testid": "page-content", Outlet::<Route> {} }
            }
        }
    }
}
