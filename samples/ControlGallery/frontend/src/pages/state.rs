//! Sign-in and storage: signing in with one of the gallery's two demonstration users (the backend sets an HttpOnly
//! session cookie), "Signed in as alice", signing out; a preference kept in localStorage; and a cookie the page sets
//! itself (visible to the page, unlike the session cookie). Together they are what a browser keeps for a visitor.
//! Nothing secret is shown: only who is signed in, the preference, and the names of the cookies the page can see.

use dioxus::prelude::*;
use wasm_bindgen::JsCast;

use crate::generated::api::auth;
use crate::generated::models::SignInRequest;
use crate::ui::{note, Log, Page, Section, StatusLog, BUTTON, INPUT, READOUT};
use crate::web;
use crate::SIGNED_IN;

/// The localStorage key of the preference.
pub const PREFERENCE_KEY: &str = "gallery.preference";

/// The cookie the page sets itself.
pub const PAGE_COOKIE: &str = "gallery_page_cookie";

/// The state page.
#[component]
pub fn StatePage() -> Element {
    let log: Log = use_signal(Vec::new);
    let mut user_name = use_signal(String::new);
    let mut password = use_signal(String::new);
    let mut message = use_signal(String::new);
    let mut preference = use_signal(read_preference);
    let mut cookies = use_signal(page_cookies);
    // Ask the backend who is signed in (the session cookie decides) when the page is shown.
    use_hook(move || {
        spawn(async move {
            match auth::session().await {
                Ok(session) => {
                    match session.user.as_ref() {
                        Some(user) => note(log, format!("Session: {}", user.user_name)),
                        None => note(log, "Session: none"),
                    }
                    *SIGNED_IN.write() = session.user;
                }
                Err(error) => note(log, format!("Session unknown: {}", error.message())),
            }
        });
    });
    let user = SIGNED_IN();
    rsx! {
        Page {
            title: "Sign-in and storage",
            description: "Sign in as alice (password alice-password) or bob (bob-password); a preference the browser keeps; and cookies.",
            StatusLog { name: "state", log }

            Section { title: "Sign-in", id: "sign-in-section",
                p { class: "font-semibold", "data-testid": "signed-in-as",
                    match user.as_ref() {
                        Some(user) => rsx! { "Signed in as {user.user_name}" },
                        None => rsx! { "Not signed in" },
                    }
                }
                if user.is_none() {
                    form {
                        class: "flex flex-wrap items-end gap-2",
                        "aria-label": "Sign in",
                        "data-testid": "sign-in-form",
                        novalidate: true,
                        onsubmit: move |e| {
                            e.prevent_default();
                            let request = SignInRequest { user_name: user_name(), password: password() };
                            spawn(async move {
                                match auth::sign_in_user(&request).await {
                                    Ok(user) => {
                                        note(log, format!("Signed in: {}", user.user_name));
                                        message.set(String::new());
                                        password.set(String::new());
                                        *SIGNED_IN.write() = Some(user);
                                        codebrix_webplatform::signalr::session_started();
                                    }
                                    Err(error) => {
                                        note(log, format!("Sign-in failed: {}", error.message()));
                                        message.set(error.message());
                                    }
                                }
                            });
                        },
                        label { class: "flex flex-col text-sm",
                            "User name"
                            input { class: INPUT, name: "username", autocomplete: "username", "data-testid": "user-name", value: "{user_name}", oninput: move |e| user_name.set(e.value()) }
                        }
                        label { class: "flex flex-col text-sm",
                            "Password"
                            input { class: INPUT, r#type: "password", name: "password", autocomplete: "current-password", "data-testid": "password", value: "{password}", oninput: move |e| password.set(e.value()) }
                        }
                        button { r#type: "submit", class: BUTTON, "data-testid": "sign-in", "Sign in" }
                    }
                    p { role: "alert", class: "h-5 text-sm text-red-700 dark:text-red-400", "data-testid": "sign-in-message", "{message}" }
                } else {
                    button {
                        class: BUTTON,
                        "data-testid": "sign-out",
                        onclick: move |_| {
                            codebrix_webplatform::signalr::session_ended();
                            spawn(async move {
                                let _ = auth::sign_out_user().await;
                                *SIGNED_IN.write() = None;
                                note(log, "Signed out");
                            });
                        },
                        "Sign out"
                    }
                }
            }

            Section { title: "A preference in localStorage", id: "preference-section",
                fieldset { class: "flex gap-4", "data-testid": "preference-group",
                    legend { "Favourite colour" }
                    for value in ["red", "green", "blue"] {
                        label { key: "{value}", class: "flex items-center gap-1",
                            input {
                                r#type: "radio",
                                name: "preference",
                                "data-testid": "preference-{value}",
                                checked: preference() == value,
                                onchange: move |_| {
                                    if let Some(storage) = web::window().local_storage().ok().flatten() {
                                        let _ = storage.set_item(PREFERENCE_KEY, value);
                                    }
                                    preference.set(value.to_string());
                                    note(log, format!("Preference saved: {value}"));
                                },
                            }
                            "{value}"
                        }
                    }
                }
                p { class: READOUT, "data-testid": "preference-value",
                    if preference().is_empty() { "Preference: (none)" } else { "Preference: {preference}" }
                }
                button {
                    class: BUTTON,
                    "data-testid": "preference-clear",
                    onclick: move |_| {
                        if let Some(storage) = web::window().local_storage().ok().flatten() {
                            let _ = storage.remove_item(PREFERENCE_KEY);
                        }
                        preference.set(String::new());
                        note(log, "Preference cleared");
                    },
                    "Clear the preference"
                }
            }

            Section { title: "Cookies the page can see", id: "cookie-section",
                div { class: "flex gap-2",
                    button {
                        class: BUTTON,
                        "data-testid": "set-page-cookie",
                        onclick: move |_| {
                            if let Some(document) = web::document().dyn_ref::<web_sys::HtmlDocument>() {
                                let _ = document.set_cookie(&format!("{PAGE_COOKIE}=yes; path=/; SameSite=Lax"));
                            }
                            cookies.set(page_cookies());
                            note(log, "Page cookie set");
                        },
                        "Set the page cookie"
                    }
                    button {
                        class: BUTTON,
                        "data-testid": "refresh-cookies",
                        onclick: move |_| {
                            cookies.set(page_cookies());
                            note(log, "Cookies read");
                        },
                        "Read the cookies"
                    }
                }
                p { class: READOUT, "data-testid": "page-cookies", "Cookies visible to the page: {cookies}" }
                p { class: "text-sm", "The session cookie is HttpOnly: the page never sees it; only its effect (who is signed in) is shown." }
            }
        }
    }
}

/// The preference saved in localStorage ("" when none).
fn read_preference() -> String {
    web::window()
        .local_storage()
        .ok()
        .flatten()
        .and_then(|s| s.get_item(PREFERENCE_KEY).ok().flatten())
        .unwrap_or_default()
}

/// The NAMES of the cookies the page can see, sorted, comma-separated ("(none)" when there are none).
fn page_cookies() -> String {
    let text = web::document().dyn_ref::<web_sys::HtmlDocument>().and_then(|d| d.cookie().ok()).unwrap_or_default();
    let mut names: Vec<String> = text.split(';').filter_map(|c| c.split('=').next()).map(|n| n.trim().to_string()).filter(|n| !n.is_empty()).collect();
    names.sort();
    if names.is_empty() {
        "(none)".to_string()
    } else {
        names.join(", ")
    }
}
