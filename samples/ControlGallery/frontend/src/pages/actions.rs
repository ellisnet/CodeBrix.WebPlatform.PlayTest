//! Actions: click, double-click, right-click, hover, focus and blur, each written to the log; controls that are
//! ready only after a moment - a button enabled after a second, one that appears after a second, one that slides for
//! a second, one covered by an overlay for a second - a counter, and buttons far down the page and far down a
//! scrolling box. The timers start when the page is shown.

use dioxus::prelude::*;

use crate::ui::{note, Log, Page, Section, StatusLog, BUTTON, INPUT, READOUT};
use crate::web;

/// How long the waiting cases wait, in milliseconds.
pub const WAIT_MS: u32 = 1000;

/// The actions page.
#[component]
pub fn Actions() -> Element {
    let log: Log = use_signal(Vec::new);
    let mut tooltip = use_signal(|| false);
    let mut enabled = use_signal(|| false);
    let mut appeared = use_signal(|| false);
    let mut covered = use_signal(|| true);
    let mut count = use_signal(|| 0u32);
    use_hook(move || {
        spawn(async move {
            web::sleep(WAIT_MS).await;
            enabled.set(true);
            appeared.set(true);
            covered.set(false);
            note(log, "Timers done");
        });
    });
    rsx! {
        Page {
            title: "Actions",
            description: "Mouse actions and focus, controls that become ready after a moment, a counter, and buttons that must be scrolled to.",
            StatusLog { name: "actions", log }

            Section { title: "Mouse actions", id: "mouse-section",
                div { class: "flex flex-wrap items-center gap-2",
                    button { class: BUTTON, "data-testid": "click-button", onclick: move |_| note(log, "Clicked: Click me"), "Click me" }
                    button { class: BUTTON, "data-testid": "double-click-button", ondoubleclick: move |_| note(log, "Double-clicked"), "Double-click me" }
                    button {
                        class: BUTTON,
                        "data-testid": "right-click-button",
                        oncontextmenu: move |event| {
                            event.prevent_default();
                            note(log, "Right-clicked");
                        },
                        "Right-click me"
                    }
                    span { class: "relative",
                        button {
                            class: BUTTON,
                            "data-testid": "hover-button",
                            "aria-describedby": "hover-tooltip",
                            onmouseenter: move |_| {
                                tooltip.set(true);
                                note(log, "Hovered");
                            },
                            onmouseleave: move |_| {
                                tooltip.set(false);
                                note(log, "Unhovered");
                            },
                            "Hover me"
                        }
                        if tooltip() {
                            span { id: "hover-tooltip", role: "tooltip", "data-testid": "tooltip", class: "absolute left-0 top-9 rounded bg-slate-800 px-2 py-1 text-xs text-white", "Tooltip text" }
                        }
                    }
                    label { class: "flex items-center gap-2",
                        "Focus field"
                        input {
                            class: INPUT,
                            "data-testid": "focus-input",
                            onfocus: move |_| note(log, "Focused: Focus field"),
                            onblur: move |_| note(log, "Blurred: Focus field"),
                        }
                    }
                }
            }

            Section { title: "Ready after a moment", id: "waiting-section",
                div { class: "flex flex-wrap items-center gap-2",
                    button {
                        class: BUTTON,
                        disabled: !enabled(),
                        "data-testid": "enabled-later",
                        onclick: move |_| note(log, "Clicked: Enabled later"),
                        "Enabled later"
                    }
                    if appeared() {
                        button { class: BUTTON, "data-testid": "appears-later", onclick: move |_| note(log, "Clicked: Appeared later"), "Appeared later" }
                    }
                }
                div { class: "h-12",
                    button {
                        class: "{BUTTON} gallery-slide",
                        "data-testid": "moving-button",
                        onclick: move |_| note(log, "Clicked: Moving target"),
                        "Moving target"
                    }
                }
                div { class: "relative inline-block",
                    button { class: BUTTON, "data-testid": "covered-button", onclick: move |_| note(log, "Clicked: Covered button"), "Covered button" }
                    if covered() {
                        div {
                            class: "absolute -inset-2 flex items-center justify-center bg-amber-300 text-xs text-slate-900",
                            "data-testid": "overlay",
                            onclick: move |_| note(log, "Clicked: Overlay"),
                            "Overlay"
                        }
                    }
                }
            }

            Section { title: "Counter", id: "counter-section",
                div { class: "flex items-center gap-2",
                    button { class: BUTTON, "data-testid": "increment", onclick: move |_| count += 1, "Increment" }
                    output { class: READOUT, "data-testid": "counter-value", "Count: {count}" }
                }
            }

            Section { title: "Scrolling", id: "scrolling-section",
                div { class: "h-40 overflow-y-auto rounded border border-slate-300 dark:border-slate-700", "data-testid": "scroll-box", "aria-label": "Scrolling box", role: "region",
                    for n in 1..=40u32 {
                        div { key: "{n}", class: "px-2 py-1",
                            if n == 40 {
                                button { class: BUTTON, "data-testid": "inner-far-button", onclick: move |_| note(log, "Clicked: Inner far button"), "Inner far button" }
                            } else {
                                "Item {n}"
                            }
                        }
                    }
                }
                div { class: "h-[2400px]", "data-testid": "spacer" }
                button { class: BUTTON, "data-testid": "far-button", onclick: move |_| note(log, "Clicked: Far down button"), "Far down button" }
            }
        }
    }
}
