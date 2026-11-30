//! Clipboard: a button that writes known text through the asynchronous clipboard (navigator.clipboard, from Rust
//! through web-sys), a button that reads it back and shows it, and plain fields for Control+C / Control+V, whose
//! copy and paste events are logged.

use dioxus::prelude::*;
use wasm_bindgen_futures::JsFuture;

use crate::ui::{note, Log, Page, Section, StatusLog, BUTTON, INPUT, READOUT};
use crate::web;

/// The text the copy field starts with.
pub const COPY_TEXT: &str = "Gallery clipboard text";

/// The clipboard page.
#[component]
pub fn Clipboard() -> Element {
    let log: Log = use_signal(Vec::new);
    let mut text = use_signal(|| COPY_TEXT.to_string());
    let mut pasted = use_signal(String::new);
    rsx! {
        Page {
            title: "Clipboard",
            description: "Writing and reading the clipboard from the page, and copy, cut and paste with the keyboard.",
            StatusLog { name: "clipboard", log }

            Section { title: "The asynchronous clipboard", id: "async-clipboard",
                label { class: "flex items-center gap-2",
                    "Text to copy"
                    input { class: INPUT, "data-testid": "copy-text", value: "{text}", oninput: move |e| text.set(e.value()) }
                }
                div { class: "flex gap-2",
                    button {
                        class: BUTTON,
                        "data-testid": "copy-button",
                        onclick: move |_| {
                            let value = text();
                            spawn(async move {
                                let clipboard = web::window().navigator().clipboard();
                                match JsFuture::from(clipboard.write_text(&value)).await {
                                    Ok(_) => note(log, format!("Copied: {value}")),
                                    Err(error) => note(log, format!("Copy failed: {}", web::js_text(&error))),
                                }
                            });
                        },
                        "Copy"
                    }
                    button {
                        class: BUTTON,
                        "data-testid": "paste-button",
                        onclick: move |_| {
                            spawn(async move {
                                let clipboard = web::window().navigator().clipboard();
                                match JsFuture::from(clipboard.read_text()).await {
                                    Ok(value) => {
                                        let value = value.as_string().unwrap_or_default();
                                        note(log, format!("Pasted: {value}"));
                                        pasted.set(value);
                                    }
                                    Err(error) => note(log, format!("Paste failed: {}", web::js_text(&error))),
                                }
                            });
                        },
                        "Paste"
                    }
                }
                p { class: READOUT, "data-testid": "pasted-text", "Pasted: {pasted}" }
            }

            Section { title: "Keyboard copy and paste", id: "keyboard-clipboard",
                label { class: "flex items-center gap-2",
                    "Source field"
                    input {
                        class: INPUT,
                        "data-testid": "source-field",
                        value: "Copy me with the keyboard",
                        oncopy: move |_| note(log, "copy event"),
                        oncut: move |_| note(log, "cut event"),
                    }
                }
                label { class: "flex items-center gap-2",
                    "Scratch field"
                    textarea {
                        class: INPUT,
                        rows: "2",
                        "data-testid": "scratch-field",
                        onpaste: move |_| note(log, "paste event"),
                        oninput: move |e| note(log, format!("input scratch={}", e.value())),
                    }
                }
            }
        }
    }
}
