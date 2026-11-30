//! Locators: elements a visitor (or a test) finds in every usual way - by role and accessible name, by text, by
//! label (four kinds of label), by placeholder, alternative text, title, test id and CSS - and the harder cases:
//! names that differ only in case or white space, a toggle button, several matching elements, cards to filter, four
//! kinds of hidden element, disabled and read-only controls, headings of several levels, a list, a table, and an open
//! shadow root (made from Rust through web-sys, no script).

use dioxus::prelude::*;
use wasm_bindgen::closure::Closure;
use wasm_bindgen::JsCast;

use crate::ui::{note, Log, Page, Section, StatusLog, BUTTON, INPUT};
use crate::web;
use crate::GALLERY_PICTURE;

/// The locators page.
#[component]
pub fn Locators() -> Element {
    let log: Log = use_signal(Vec::new);
    let mut bold = use_signal(|| false);
    let click = move |name: &'static str| move |_: MouseEvent| note(log, format!("Clicked: {name}"));
    rsx! {
        Page {
            title: "Locators",
            description: "Every way of finding an element: role and name, text, label, placeholder, alternative text, title, test id and CSS, with filtering and the hard cases.",
            StatusLog { name: "locators", log }

            Section { title: "Names: exact and substring", id: "names-section",
                div { class: "flex flex-wrap gap-2",
                    button { class: BUTTON, "data-testid": "save-exact", onclick: click("Save"), "Save" }
                    button { class: BUTTON, "data-testid": "save-as", onclick: click("Save as"), "Save as" }
                    button { class: BUTTON, "data-testid": "save-lower", onclick: click("save"), "save" }
                    button { class: BUTTON, "data-testid": "spaced-name", onclick: click("Extra spaces"), "   Extra    spaces   " }
                    button { class: BUTTON, "data-testid": "icon-button", "aria-label": "Close panel", onclick: click("Close panel"), "X" }
                    button {
                        class: if bold() { "rounded-md bg-sky-900 px-3 py-1 text-sm font-bold text-white" } else { BUTTON },
                        "data-testid": "bold-toggle",
                        "aria-pressed": if bold() { "true" } else { "false" },
                        onclick: move |_| {
                            let on = !bold();
                            bold.set(on);
                            note(log, format!("Bold: {on}"));
                        },
                        "Bold"
                    }
                }
            }

            Section { title: "Text", id: "text-section",
                p { "data-testid": "text-hello", "Hello, gallery" }
                p { "data-testid": "text-nested", "Nested " strong { "bold" } " text" }
                p { "data-testid": "text-unique", "Unique text 42" }
            }

            Section { title: "Labels", id: "labels-section",
                div { class: "flex flex-col gap-2",
                    div {
                        label { r#for: "first-name", class: "mr-2", "First name" }
                        input { id: "first-name", class: INPUT, "data-testid": "label-for", r#type: "text" }
                    }
                    label { class: "flex items-center gap-2",
                        "Last name"
                        input { class: INPUT, "data-testid": "label-wrapping", r#type: "text" }
                    }
                    input { class: INPUT, "data-testid": "label-aria", "aria-label": "Search query", r#type: "search" }
                    div {
                        span { id: "city-label", class: "mr-2", "City" }
                        input { class: INPUT, "data-testid": "label-labelledby", "aria-labelledby": "city-label", r#type: "text" }
                    }
                }
            }

            Section { title: "Placeholder, alternative text and title", id: "attributes-section",
                input { class: INPUT, "data-testid": "placeholder-input", placeholder: "Type a nickname", r#type: "text" }
                img {
                    src: GALLERY_PICTURE,
                    alt: "Gallery picture: a blue square with an orange circle",
                    "data-testid": "gallery-picture",
                    width: "64",
                    height: "64",
                }
                p { span { title: "A title attribute", "data-testid": "title-span", "Text with a title" } }
            }

            Section { title: "Test id and CSS", id: "css-section",
                div { "data-testid": "by-test-id", "Found by test id" }
                div { id: "css-target-id", class: "css-target", "Found by CSS" }
            }

            Section { title: "Several matches", id: "duplicates-section",
                div { class: "flex gap-2",
                    button { class: BUTTON, "data-testid": "duplicate-1", onclick: click("Duplicate 1"), "Duplicate" }
                    button { class: BUTTON, "data-testid": "duplicate-2", onclick: click("Duplicate 2"), "Duplicate" }
                    button { class: BUTTON, "data-testid": "duplicate-3", onclick: click("Duplicate 3"), "Duplicate" }
                }
                ul { class: "grid grid-cols-3 gap-2", "aria-label": "Products",
                    for (name, price) in [("Apple", "1.00"), ("Banana", "0.50"), ("Cherry", "3.00")] {
                        li { key: "{name}", class: "rounded border border-slate-300 p-2 dark:border-slate-700", "data-testid": "product-card",
                            h3 { class: "font-semibold", "{name}" }
                            p { "Price {price}" }
                            button {
                                class: BUTTON,
                                "data-testid": "add-to-cart-{name}",
                                onclick: move |_| note(log, format!("Clicked: Add to cart ({name})")),
                                "Add to cart"
                            }
                        }
                    }
                }
            }

            Section { title: "Hidden, disabled and read-only", id: "hidden-section",
                button { class: "hidden", "data-testid": "hidden-display", "Hidden by display" }
                button { class: "invisible", "data-testid": "hidden-visibility", "Hidden by visibility" }
                div { class: "h-0 w-0 overflow-hidden", "data-testid": "zero-size-box",
                    button { "data-testid": "zero-size", "Zero size" }
                }
                div { "aria-hidden": "true", "data-testid": "aria-hidden-box",
                    p { "Hidden from assistive technology" }
                }
                div { class: "flex gap-2",
                    button { class: BUTTON, disabled: true, "data-testid": "disabled-button", "Disabled action" }
                    input { class: INPUT, readonly: true, value: "Read only value", "aria-label": "Read only field", "data-testid": "readonly-input" }
                }
                p { "data-testid": "visible-text", "Visible text" }
            }

            Section { title: "Headings", id: "headings-section",
                h2 { "data-testid": "heading-2", "Level two heading" }
                h3 { "data-testid": "heading-3", "Level three heading" }
                h4 { "data-testid": "heading-4", "Level four heading" }
            }

            Section { title: "A list and a table", id: "list-table-section",
                ul { "aria-label": "Fruits", "data-testid": "fruit-list", class: "list-disc pl-6",
                    li { "Apple" }
                    li { "Banana" }
                    li { "Cherry" }
                }
                table { "data-testid": "score-table", class: "border-collapse text-sm",
                    caption { class: "text-left font-semibold", "Scores" }
                    thead {
                        tr {
                            th { scope: "col", class: "border px-2", "Name" }
                            th { scope: "col", class: "border px-2", "Score" }
                        }
                    }
                    tbody {
                        for (name, score) in [("Ada", 10), ("Grace", 9), ("Linus", 8)] {
                            tr { key: "{name}",
                                td { class: "border px-2", "{name}" }
                                td { class: "border px-2", "{score}" }
                            }
                        }
                    }
                }
            }

            Section { title: "Shadow root", id: "shadow-section",
                p { "An open shadow root, made from Rust through web-sys when the host appears; its button writes to the log." }
                div {
                    id: "shadow-host",
                    "data-testid": "shadow-host",
                    onmounted: move |_| attach_shadow(log),
                }
            }
        }
    }
}

/// Gives the host an open shadow root holding a button and a line of text, and makes the button write to the log.
fn attach_shadow(log: Log) {
    let Some(host) = web::element::<web_sys::Element>("shadow-host") else {
        return;
    };
    if host.shadow_root().is_some() {
        return;
    }
    let Ok(root) = host.attach_shadow(&web_sys::ShadowRootInit::new(web_sys::ShadowRootMode::Open)) else {
        return;
    };
    let document = web::document();
    let Ok(button) = document.create_element("button") else {
        return;
    };
    button.set_text_content(Some("Shadow button"));
    let _ = button.set_attribute("data-testid", "shadow-button");
    let Ok(text) = document.create_element("span") else {
        return;
    };
    text.set_text_content(Some(" Text inside the shadow root"));
    let _ = text.set_attribute("data-testid", "shadow-text");
    let _ = root.append_child(&button);
    let _ = root.append_child(&text);
    let app = web::InApp::capture();
    let handler = Closure::<dyn Fn()>::new(move || app.run(|| note(log, "Clicked: Shadow button")));
    let _ = button.add_event_listener_with_callback("click", handler.as_ref().unchecked_ref());
    // The button lives as long as the page; so does its handler.
    handler.forget();
}
