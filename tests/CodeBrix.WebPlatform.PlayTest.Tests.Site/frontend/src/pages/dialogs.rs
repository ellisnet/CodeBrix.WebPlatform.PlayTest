//! Dialogs: the browser's own alert, confirm and prompt (called from Rust through web-sys) with their results; a
//! "leave the page?" warning that can be switched on; an in-page modal dialog (the `dialog` element, opened modally);
//! a menu (role menu / menuitem, with aria-expanded) and tabs (role tablist / tab / tabpanel, with aria-selected).

use dioxus::prelude::*;
use wasm_bindgen::closure::Closure;
use wasm_bindgen::JsCast;

use crate::ui::{note, Log, Page, Section, StatusLog, BUTTON, READOUT};
use crate::web;

/// The alert's message.
pub const ALERT_MESSAGE: &str = "Hello from the PlayTest Site";
/// The confirm's question.
pub const CONFIRM_MESSAGE: &str = "Do you agree?";
/// The prompt's question and its default answer.
pub const PROMPT_MESSAGE: &str = "What is your name?";
/// The prompt's default answer.
pub const PROMPT_DEFAULT: &str = "Guest";

/// The tabs: label, test id, panel text.
const TABS: [(&str, &str, &str); 3] = [
    ("First tab", "tab-first", "The first panel's content."),
    ("Second tab", "tab-second", "The second panel's content."),
    ("Third tab", "tab-third", "The third panel's content."),
];

/// The menu's items.
const MENU_ITEMS: [&str; 3] = ["Copy", "Paste", "Delete"];

/// The dialogs page.
#[component]
pub fn Dialogs() -> Element {
    let log: Log = use_signal(Vec::new);
    let mut warn_on_leave = use_signal(|| false);
    let mut dialog_open = use_signal(|| false);
    let mut menu_open = use_signal(|| false);
    let mut tab = use_signal(|| 0usize);
    // The beforeunload handler, kept while it is switched on, and taken off when the page goes.
    let handler = use_hook(|| std::rc::Rc::new(std::cell::RefCell::new(None::<Closure<dyn Fn(web_sys::BeforeUnloadEvent)>>)));
    {
        let handler = handler.clone();
        use_drop(move || {
            web::window().set_onbeforeunload(None);
            handler.borrow_mut().take();
        });
    }
    let selected = tab();
    rsx! {
        Page { title: "Dialogs",
            StatusLog { name: "dialogs", log }

            Section { title: "Browser dialogs", id: "browser-dialogs",
                div { class: "flex flex-wrap gap-2",
                    button {
                        class: BUTTON,
                        "data-testid": "show-alert",
                        onclick: move |_| {
                            note(log, "Alert opening");
                            let _ = web::window().alert_with_message(ALERT_MESSAGE);
                            note(log, "Alert closed");
                        },
                        "Show alert"
                    }
                    button {
                        class: BUTTON,
                        "data-testid": "show-confirm",
                        onclick: move |_| {
                            let answer = web::window().confirm_with_message(CONFIRM_MESSAGE).unwrap_or(false);
                            note(log, format!("Confirm result: {answer}"));
                        },
                        "Show confirm"
                    }
                    button {
                        class: BUTTON,
                        "data-testid": "show-prompt",
                        onclick: move |_| {
                            match web::window().prompt_with_message_and_default(PROMPT_MESSAGE, PROMPT_DEFAULT) {
                                Ok(Some(answer)) => note(log, format!("Prompt result: {answer}")),
                                _ => note(log, "Prompt result: (cancelled)"),
                            }
                        },
                        "Show prompt"
                    }
                }
                label { class: "flex items-center gap-2",
                    input {
                        r#type: "checkbox",
                        "data-testid": "warn-on-leave",
                        checked: warn_on_leave(),
                        onchange: move |e| {
                            let on = e.checked();
                            warn_on_leave.set(on);
                            if on {
                                let closure = Closure::<dyn Fn(web_sys::BeforeUnloadEvent)>::new(|event: web_sys::BeforeUnloadEvent| {
                                    event.prevent_default();
                                    event.set_return_value("There are unsaved changes.");
                                });
                                web::window().set_onbeforeunload(Some(closure.as_ref().unchecked_ref()));
                                *handler.borrow_mut() = Some(closure);
                            } else {
                                web::window().set_onbeforeunload(None);
                                handler.borrow_mut().take();
                            }
                            note(log, format!("Warn before leaving: {on}"));
                        },
                    }
                    "Warn before leaving the page"
                }
            }

            Section { title: "In-page dialog", id: "modal-section",
                button {
                    class: BUTTON,
                    "data-testid": "open-dialog",
                    "aria-haspopup": "dialog",
                    onclick: move |_| {
                        if let Some(dialog) = web::element::<web_sys::HtmlDialogElement>("fixture-dialog") {
                            let _ = dialog.show_modal();
                        }
                        dialog_open.set(true);
                        note(log, "Dialog opened");
                    },
                    "Open dialog"
                }
                p { class: READOUT, "data-testid": "dialog-state", "Dialog open: {dialog_open}" }
                dialog {
                    id: "fixture-dialog",
                    "aria-labelledby": "fixture-dialog-title",
                    "data-testid": "fixture-dialog",
                    class: "rounded-lg p-4 backdrop:bg-black/50",
                    oncancel: move |_| {
                        dialog_open.set(false);
                        note(log, "Dialog cancelled");
                    },
                    h2 { id: "fixture-dialog-title", class: "font-semibold", "Fixture dialog" }
                    p { "data-testid": "dialog-body", "This is a modal dialog of the page." }
                    button {
                        class: BUTTON,
                        "data-testid": "close-dialog",
                        onclick: move |_| {
                            if let Some(dialog) = web::element::<web_sys::HtmlDialogElement>("fixture-dialog") {
                                dialog.close();
                            }
                            dialog_open.set(false);
                            note(log, "Dialog closed");
                        },
                        "Close dialog"
                    }
                }
            }

            Section { title: "Menu", id: "menu-section",
                div { class: "relative inline-block",
                    button {
                        class: BUTTON,
                        "data-testid": "menu-button",
                        "aria-haspopup": "menu",
                        "aria-expanded": if menu_open() { "true" } else { "false" },
                        "aria-controls": "actions-menu",
                        onclick: move |_| {
                            let open = !menu_open();
                            menu_open.set(open);
                            note(log, format!("Menu open: {open}"));
                        },
                        "Actions"
                    }
                    if menu_open() {
                        ul {
                            id: "actions-menu",
                            role: "menu",
                            "aria-label": "Actions",
                            "data-testid": "actions-menu",
                            class: "absolute left-0 top-9 z-10 w-40 rounded border border-slate-300 bg-white shadow dark:border-slate-700 dark:bg-slate-800",
                            onkeydown: move |e| {
                                if e.key() == Key::Escape {
                                    menu_open.set(false);
                                    note(log, "Menu closed by Escape");
                                }
                            },
                            for item in MENU_ITEMS {
                                li {
                                    key: "{item}",
                                    role: "menuitem",
                                    tabindex: "-1",
                                    "data-testid": "menu-item-{item}",
                                    class: "cursor-pointer px-3 py-1 hover:bg-sky-100 dark:hover:bg-sky-900",
                                    onclick: move |_| {
                                        menu_open.set(false);
                                        note(log, format!("Menu: {item}"));
                                    },
                                    "{item}"
                                }
                            }
                        }
                    }
                }
            }

            Section { title: "Tabs", id: "tabs-section",
                div {
                    role: "tablist",
                    "aria-label": "Fixture tabs",
                    "data-testid": "tablist",
                    class: "flex gap-1",
                    onkeydown: move |e| {
                        let next = match e.key() {
                            Key::ArrowRight => Some((tab() + 1) % TABS.len()),
                            Key::ArrowLeft => Some((tab() + TABS.len() - 1) % TABS.len()),
                            _ => None,
                        };
                        if let Some(next) = next {
                            tab.set(next);
                            if let Some(button) = web::element::<web_sys::HtmlElement>(TABS[next].1) {
                                let _ = button.focus();
                            }
                            note(log, format!("Tab: {}", TABS[next].0));
                        }
                    },
                    for (index, (label, id, _)) in TABS.into_iter().enumerate() {
                        button {
                            key: "{id}",
                            id: "{id}",
                            role: "tab",
                            "data-testid": "{id}",
                            "aria-selected": if selected == index { "true" } else { "false" },
                            "aria-controls": "panel-{index}",
                            tabindex: if selected == index { "0" } else { "-1" },
                            class: if selected == index { "rounded-t bg-sky-700 px-3 py-1 text-sm text-white" } else { "rounded-t bg-slate-200 px-3 py-1 text-sm dark:bg-slate-800" },
                            onclick: move |_| {
                                tab.set(index);
                                note(log, format!("Tab: {label}"));
                            },
                            "{label}"
                        }
                    }
                }
                for (index, (_, id, text)) in TABS.into_iter().enumerate() {
                    div {
                        key: "panel-{index}",
                        id: "panel-{index}",
                        role: "tabpanel",
                        "aria-labelledby": "{id}",
                        "data-testid": "panel-{index}",
                        hidden: selected != index,
                        class: "rounded-b border border-slate-300 p-3 dark:border-slate-700",
                        "{text}"
                    }
                }
            }
        }
    }
}
