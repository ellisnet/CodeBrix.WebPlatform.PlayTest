//! Forms: every kind of input a form has, a form that posts to the backend (through the generated client) and shows
//! the echoed answer, a reset button, the required-field message, and an events field whose input, change and key
//! events (with the key's chord and auto-repeat) are written to the log.

use dioxus::prelude::*;
use wasm_bindgen::JsCast;

use crate::generated::api::forms;
use crate::generated::models::FormSubmission;
use crate::ui::{note, Log, Page, Section, StatusLog, BUTTON, INPUT, READOUT};
use crate::web;

/// The full name's message when it is left empty. The page checks the field itself before posting; the backend's own
/// check sends the same text (`FormsController.FullNameRequired` in the backend's Controllers/FormsController.cs), and
/// the two are kept equal by hand, as is the text the shared FormTests expect.
const FULL_NAME_REQUIRED: &str = "Enter your full name.";

/// The forms page.
#[component]
pub fn Forms() -> Element {
    let log: Log = use_signal(Vec::new);
    let mut full_name = use_signal(String::new);
    let mut email = use_signal(String::new);
    let mut password = use_signal(String::new);
    let mut quantity = use_signal(|| "1".to_string());
    let mut comments = use_signal(String::new);
    let mut subscribe = use_signal(|| false);
    let mut terms = use_signal(|| false);
    let mut plan = use_signal(String::new);
    let mut country = use_signal(|| "no".to_string());
    let mut toppings = use_signal(Vec::<String>::new);
    let mut volume = use_signal(|| 50i32);
    let mut date = use_signal(String::new);
    let mut time = use_signal(String::new);
    let mut colour = use_signal(|| "#336699".to_string());
    let mut editable = use_signal(String::new);
    let mut name_error = use_signal(|| None::<String>);
    let mut result = use_signal(String::new);
    let mut terms_state = use_signal(|| "unchecked".to_string());

    let submit = move |event: FormEvent| {
        event.prevent_default();
        if full_name().trim().is_empty() {
            name_error.set(Some(FULL_NAME_REQUIRED.to_string()));
            note(log, "submit: refused (full name required)");
            return;
        }
        name_error.set(None);
        let submission = FormSubmission {
            full_name: full_name(),
            email: email(),
            quantity: quantity(),
            comments: comments(),
            subscribe: subscribe(),
            plan: plan(),
            country: country(),
            toppings: toppings(),
            volume: volume(),
            date: date(),
            time: time(),
            colour: colour(),
        };
        note(log, "submit: sent");
        spawn(async move {
            match forms::submit(&submission).await {
                Ok(receipt) => {
                    let mut fields: Vec<String> = receipt.fields.iter().map(|(k, v)| format!("{k}={v}")).collect();
                    fields.sort();
                    result.set(format!("{} | {}", receipt.summary, fields.join("; ")));
                    note(log, format!("submit: {}", receipt.summary));
                }
                Err(error) => {
                    result.set(format!("error: {}", error.message()));
                    note(log, format!("submit: error {}", error.message()));
                }
            }
        });
    };

    // The form's own state is in the signals, which the controls show: the browser's built-in reset is cancelled
    // (it would put back the controls' markup defaults, which the signals do not keep) and the signals are reset.
    let reset = move |event: FormEvent| {
        event.prevent_default();
        if let Some(input) = web::element::<web_sys::HtmlInputElement>("terms") {
            input.set_indeterminate(false);
        }
        terms_state.set("unchecked".to_string());
        full_name.set(String::new());
        email.set(String::new());
        password.set(String::new());
        quantity.set("1".to_string());
        comments.set(String::new());
        subscribe.set(false);
        terms.set(false);
        plan.set(String::new());
        country.set("no".to_string());
        toppings.set(Vec::new());
        volume.set(50);
        date.set(String::new());
        time.set(String::new());
        colour.set("#336699".to_string());
        name_error.set(None);
        result.set(String::new());
        note(log, "reset");
    };

    let error = name_error();
    rsx! {
        Page {
            title: "Forms",
            description: "Every kind of form control - text, password, number, multi-line text, checkboxes, radio buttons, lists, a slider, date, time and colour - in a form that posts to the backend.",
            StatusLog { name: "forms", log }

            form {
                class: "space-y-3",
                "data-testid": "order-form",
                "aria-label": "Order form",
                novalidate: true,
                onsubmit: submit,
                onreset: reset,

                Section { title: "Text", id: "text-inputs",
                    div { class: "grid grid-cols-[10rem_1fr] items-center gap-2",
                        label { r#for: "full-name", "Full name" }
                        div {
                            input {
                                id: "full-name",
                                class: INPUT,
                                r#type: "text",
                                name: "fullName",
                                required: true,
                                "data-testid": "full-name",
                                "aria-invalid": if error.is_some() { "true" } else { "false" },
                                "aria-describedby": "full-name-error",
                                "aria-errormessage": "full-name-error",
                                value: "{full_name}",
                                oninput: move |e| {
                                    full_name.set(e.value());
                                    note(log, format!("input fullName={}", e.value()));
                                },
                                onchange: move |e| note(log, format!("change fullName={}", e.value())),
                            }
                            p { id: "full-name-error", role: "alert", class: "h-5 text-sm text-red-700 dark:text-red-400", "data-testid": "full-name-error",
                                if let Some(message) = error.as_ref() { "{message}" }
                            }
                        }
                        label { r#for: "email", "Email" }
                        input {
                            id: "email",
                            class: INPUT,
                            r#type: "email",
                            name: "email",
                            "data-testid": "email",
                            value: "{email}",
                            oninput: move |e| {
                                email.set(e.value());
                                note(log, format!("input email={}", e.value()));
                            },
                        }
                        label { r#for: "password", "Password" }
                        input {
                            id: "password",
                            class: INPUT,
                            r#type: "password",
                            name: "password",
                            autocomplete: "new-password",
                            "data-testid": "password",
                            value: "{password}",
                            oninput: move |e| {
                                password.set(e.value());
                                note(log, format!("input password ({} characters)", e.value().chars().count()));
                            },
                        }
                        label { r#for: "quantity", "Quantity" }
                        input {
                            id: "quantity",
                            class: INPUT,
                            r#type: "number",
                            min: "0",
                            max: "99",
                            name: "quantity",
                            "data-testid": "quantity",
                            value: "{quantity}",
                            oninput: move |e| {
                                quantity.set(e.value());
                                note(log, format!("input quantity={}", e.value()));
                            },
                        }
                        label { r#for: "comments", "Comments" }
                        textarea {
                            id: "comments",
                            class: INPUT,
                            rows: "3",
                            name: "comments",
                            "data-testid": "comments",
                            value: "{comments}",
                            oninput: move |e| {
                                comments.set(e.value());
                                note(log, format!("input comments={}", e.value().replace('\n', "\\n")));
                            },
                        }
                    }
                }

                Section { title: "Choices", id: "choice-inputs",
                    label { class: "flex items-center gap-2",
                        input {
                            r#type: "checkbox",
                            name: "subscribe",
                            "data-testid": "subscribe",
                            checked: subscribe(),
                            onchange: move |e| {
                                subscribe.set(e.checked());
                                note(log, format!("change subscribe={}", e.checked()));
                            },
                        }
                        "Subscribe to the newsletter"
                    }
                    div { class: "flex items-center gap-2",
                        label { class: "flex items-center gap-2",
                            input {
                                id: "terms",
                                r#type: "checkbox",
                                "data-testid": "terms",
                                checked: terms(),
                                onchange: move |e| {
                                    terms.set(e.checked());
                                    let state = if e.checked() { "checked" } else { "unchecked" };
                                    terms_state.set(state.to_string());
                                    note(log, format!("change terms={state}"));
                                },
                            }
                            "Accept the terms"
                        }
                        button {
                            r#type: "button",
                            class: BUTTON,
                            "data-testid": "make-indeterminate",
                            onclick: move |_| {
                                if let Some(input) = web::element::<web_sys::HtmlInputElement>("terms") {
                                    input.set_indeterminate(true);
                                }
                                terms_state.set("indeterminate".to_string());
                                note(log, "terms made indeterminate");
                            },
                            "Make indeterminate"
                        }
                        span { class: READOUT, "data-testid": "terms-state", "Terms: {terms_state}" }
                    }
                    fieldset { class: "flex gap-4", "data-testid": "plan-group",
                        legend { "Plan" }
                        for (value, label) in [("basic", "Basic"), ("standard", "Standard"), ("premium", "Premium")] {
                            label { key: "{value}", class: "flex items-center gap-1",
                                input {
                                    r#type: "radio",
                                    name: "plan",
                                    value: "{value}",
                                    "data-testid": "plan-{value}",
                                    checked: plan() == value,
                                    onchange: move |_| {
                                        plan.set(value.to_string());
                                        note(log, format!("change plan={value}"));
                                    },
                                }
                                "{label}"
                            }
                        }
                    }
                    div { class: "grid grid-cols-[10rem_1fr] items-center gap-2",
                        label { r#for: "country", "Country" }
                        select {
                            id: "country",
                            class: INPUT,
                            name: "country",
                            "data-testid": "country",
                            value: "{country}",
                            onchange: move |e| {
                                country.set(e.value());
                                note(log, format!("change country={}", e.value()));
                            },
                            option { value: "no", "Norway" }
                            option { value: "se", "Sweden" }
                            option { value: "dk", "Denmark" }
                            option { value: "fi", "Finland" }
                        }
                        label { r#for: "toppings", "Toppings" }
                        select {
                            id: "toppings",
                            class: INPUT,
                            multiple: true,
                            size: "4",
                            name: "toppings",
                            "data-testid": "toppings",
                            onchange: move |_| {
                                let chosen = selected_options("toppings");
                                note(log, format!("change toppings={}", chosen.join(",")));
                                toppings.set(chosen);
                            },
                            for (value, label) in [("cheese", "Cheese"), ("ham", "Ham"), ("olives", "Olives"), ("pineapple", "Pineapple")] {
                                option { key: "{value}", value: "{value}", selected: toppings().iter().any(|t| t == value), "{label}" }
                            }
                        }
                        label { r#for: "volume", "Volume" }
                        div { class: "flex items-center gap-2",
                            input {
                                id: "volume",
                                r#type: "range",
                                min: "0",
                                max: "100",
                                step: "1",
                                name: "volume",
                                "data-testid": "volume",
                                value: "{volume}",
                                oninput: move |e| {
                                    let v = e.value().parse().unwrap_or(0);
                                    volume.set(v);
                                    note(log, format!("input volume={v}"));
                                },
                            }
                            output { class: READOUT, "data-testid": "volume-value", "{volume}" }
                        }
                        label { r#for: "date", "Date" }
                        input {
                            id: "date",
                            class: INPUT,
                            r#type: "date",
                            name: "date",
                            "data-testid": "date",
                            value: "{date}",
                            oninput: move |e| {
                                date.set(e.value());
                                note(log, format!("input date={}", e.value()));
                            },
                        }
                        label { r#for: "time", "Time" }
                        input {
                            id: "time",
                            class: INPUT,
                            r#type: "time",
                            name: "time",
                            "data-testid": "time",
                            value: "{time}",
                            oninput: move |e| {
                                time.set(e.value());
                                note(log, format!("input time={}", e.value()));
                            },
                        }
                        label { r#for: "colour", "Colour" }
                        input {
                            id: "colour",
                            r#type: "color",
                            name: "colour",
                            "data-testid": "colour",
                            value: "{colour}",
                            oninput: move |e| {
                                colour.set(e.value());
                                note(log, format!("input colour={}", e.value()));
                            },
                        }
                    }
                }

                Section { title: "Editable text", id: "editable-section",
                    div {
                        id: "editable",
                        class: "min-h-12 rounded border border-slate-400 p-2",
                        contenteditable: "true",
                        role: "textbox",
                        "aria-multiline": "true",
                        "aria-label": "Editable notes",
                        "data-testid": "editable",
                        oninput: move |_| {
                            let text = web::element::<web_sys::HtmlElement>("editable").map(|e| e.inner_text()).unwrap_or_default();
                            note(log, format!("input editable={}", text.replace('\n', "\\n")));
                            editable.set(text);
                        },
                    }
                    p { class: READOUT, "data-testid": "editable-value", "Editable: {editable}" }
                }

                div { class: "flex gap-2",
                    button { r#type: "submit", class: BUTTON, "data-testid": "submit", "Submit" }
                    button { r#type: "reset", class: BUTTON, "data-testid": "reset", "Reset" }
                }
                p { class: READOUT, "data-testid": "form-result", "aria-live": "polite", "{result}" }
            }

            Section { title: "Input events", id: "events-section",
                label { class: "flex items-center gap-2",
                    "Events field"
                    input {
                        class: INPUT,
                        "data-testid": "events-field",
                        oninput: move |e| note(log, format!("input: {}", e.value())),
                        onchange: move |e| note(log, format!("change: {}", e.value())),
                        onkeydown: move |e| {
                            if let Some(event) = e.data().downcast::<web_sys::KeyboardEvent>() {
                                note(log, web::key_line("keydown", event));
                            }
                        },
                        onkeyup: move |e| {
                            if let Some(event) = e.data().downcast::<web_sys::KeyboardEvent>() {
                                note(log, web::key_line("keyup", event));
                            }
                        },
                    }
                }
            }
        }
    }
}

/// The values of the chosen options of a multiple select, in their order.
fn selected_options(id: &str) -> Vec<String> {
    let Some(select) = web::element::<web_sys::HtmlSelectElement>(id) else {
        return Vec::new();
    };
    let options = select.selected_options();
    (0..options.length())
        .filter_map(|i| options.item(i))
        .filter_map(|o| o.dyn_into::<web_sys::HtmlOptionElement>().ok())
        .map(|o| o.value())
        .collect()
}
