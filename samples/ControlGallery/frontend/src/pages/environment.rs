//! Environment: what the page sees of the browser it runs in - the viewport's size and orientation (kept up to date
//! on resize), the colour scheme (the whole site styles itself light or dark from it, on solid backgrounds a pixel
//! check can tell apart), the language, the time zone and a fixed instant formatted in both, the state of a few
//! permissions, the device pixel ratio and the user agent.

use std::cell::RefCell;
use std::rc::Rc;

use dioxus::prelude::*;
use wasm_bindgen::closure::Closure;
use wasm_bindgen::{JsCast, JsValue};
use wasm_bindgen_futures::JsFuture;

use crate::ui::{Page, Section, READOUT};
use crate::web;

/// The fixed instant the page formats: 2026-03-15 12:00:00 UTC, in milliseconds since 1970.
pub const FIXED_INSTANT_MS: f64 = 1_773_576_000_000.0;

/// The permissions whose state the page reads.
const PERMISSIONS: [&str; 4] = ["geolocation", "notifications", "clipboard-read", "camera"];

/// What the page shows; read again on every resize and colour-scheme change.
#[derive(Clone, Debug, Default, PartialEq)]
struct Seen {
    width: i32,
    height: i32,
    orientation: String,
    scheme: String,
    language: String,
    languages: String,
    time_zone: String,
    fixed_date: String,
    pixel_ratio: f64,
    user_agent: String,
}

/// The environment page.
#[component]
pub fn Environment() -> Element {
    let seen = use_signal(read);
    let mut permissions = use_signal(Vec::<(String, String)>::new);
    let changes = use_signal(|| 0u32);
    // The listeners: kept while the page is shown, removed when it goes.
    let listeners = use_hook(|| Rc::new(RefCell::new(Vec::<(web_sys::EventTarget, &'static str, Closure<dyn Fn()>)>::new())));
    use_hook({
        let listeners = listeners.clone();
        move || {
            let app = web::InApp::capture();
            let update = move || {
                app.run(|| {
                    let (mut seen, mut changes) = (seen, changes);
                    seen.set(read());
                    changes += 1;
                })
            };
            let update = Rc::new(update);
            let mut kept = listeners.borrow_mut();
            let window = web::window();
            let on_resize = Closure::<dyn Fn()>::new({
                let update = update.clone();
                move || update()
            });
            let _ = window.add_event_listener_with_callback("resize", on_resize.as_ref().unchecked_ref());
            kept.push((window.clone().into(), "resize", on_resize));
            if let Ok(Some(query)) = window.match_media("(prefers-color-scheme: dark)") {
                let on_change = Closure::<dyn Fn()>::new({
                    let update = update.clone();
                    move || update()
                });
                let _ = query.add_event_listener_with_callback("change", on_change.as_ref().unchecked_ref());
                kept.push((query.into(), "change", on_change));
            }
        }
    });
    {
        let listeners = listeners.clone();
        use_drop(move || {
            for (target, name, closure) in listeners.borrow_mut().drain(..) {
                let _ = target.remove_event_listener_with_callback(name, closure.as_ref().unchecked_ref());
            }
        });
    }
    use_hook(move || {
        spawn(async move {
            let mut states = Vec::new();
            for name in PERMISSIONS {
                states.push((name.to_string(), permission_state(name).await));
            }
            permissions.set(states);
        });
    });
    let s = seen();
    rsx! {
        Page {
            title: "Environment",
            description: "What the page sees of the browser, read again whenever the window is resized or the colour scheme changes.",
            Section { title: "Viewport and display", id: "viewport-section",
                p { class: READOUT, "data-testid": "viewport-size", "Viewport: {s.width}x{s.height}" }
                p { class: READOUT, "data-testid": "orientation", "Orientation: {s.orientation}" }
                p { class: READOUT, "data-testid": "pixel-ratio", "Device pixel ratio: {s.pixel_ratio}" }
                p { class: READOUT, "data-testid": "environment-changes", "Changes seen: {changes}" }
            }
            Section { title: "Colour scheme", id: "scheme-section",
                p { class: READOUT, "data-testid": "color-scheme", "Colour scheme: {s.scheme}" }
                div {
                    class: "h-16 w-full rounded bg-white ring-1 ring-slate-300 dark:bg-black dark:ring-slate-700",
                    "data-testid": "scheme-swatch",
                    role: "img",
                    "aria-label": "A swatch: white in the light scheme, black in the dark scheme",
                }
            }
            Section { title: "Language and time", id: "locale-section",
                p { class: READOUT, "data-testid": "language", "Language: {s.language}" }
                p { class: READOUT, "data-testid": "languages", "Languages: {s.languages}" }
                p { class: READOUT, "data-testid": "time-zone", "Time zone: {s.time_zone}" }
                p { class: READOUT, "data-testid": "fixed-date", "Fixed instant: {s.fixed_date}" }
            }
            Section { title: "Permissions", id: "permissions-section",
                ul { "data-testid": "permissions", "aria-label": "Permissions",
                    for (name, state) in permissions() {
                        li { key: "{name}", class: READOUT, "data-testid": "permission-{name}", "{name}: {state}" }
                    }
                }
            }
            Section { title: "Browser", id: "browser-section",
                p { class: "break-all font-mono text-xs", "data-testid": "user-agent", "User agent: {s.user_agent}" }
            }
        }
    }
}

/// Reads everything but the permissions.
fn read() -> Seen {
    let window = web::window();
    let width = window.inner_width().ok().and_then(|v| v.as_f64()).unwrap_or(0.0) as i32;
    let height = window.inner_height().ok().and_then(|v| v.as_f64()).unwrap_or(0.0) as i32;
    let matches = |query: &str| window.match_media(query).ok().flatten().map(|q| q.matches()).unwrap_or(false);
    let orientation = if matches("(orientation: portrait)") { "portrait" } else { "landscape" };
    let scheme = if matches("(prefers-color-scheme: dark)") { "dark" } else { "light" };
    let navigator = window.navigator();
    let language = navigator.language().unwrap_or_default();
    let languages = navigator.languages().iter().filter_map(|l| l.as_string()).collect::<Vec<_>>().join(",");
    let format = js_sys::Intl::DateTimeFormat::new(&js_sys::Array::new(), &js_sys::Object::new());
    let time_zone = js_sys::Reflect::get(&format.resolved_options(), &JsValue::from_str("timeZone"))
        .ok()
        .and_then(|v| v.as_string())
        .unwrap_or_default();
    let options = js_sys::Object::new();
    let _ = js_sys::Reflect::set(&options, &JsValue::from_str("dateStyle"), &JsValue::from_str("full"));
    let _ = js_sys::Reflect::set(&options, &JsValue::from_str("timeStyle"), &JsValue::from_str("long"));
    let fixed_date = String::from(js_sys::Date::new(&JsValue::from_f64(FIXED_INSTANT_MS)).to_locale_string(&language, &options));
    Seen {
        width,
        height,
        orientation: orientation.to_string(),
        scheme: scheme.to_string(),
        language,
        languages,
        time_zone,
        fixed_date,
        pixel_ratio: window.device_pixel_ratio(),
        user_agent: navigator.user_agent().unwrap_or_default(),
    }
}

/// The state of one permission ("granted", "denied", "prompt"), or "unsupported" when the browser cannot say.
async fn permission_state(name: &str) -> String {
    let Ok(permissions) = web::window().navigator().permissions() else {
        return "unsupported".to_string();
    };
    let descriptor = js_sys::Object::new();
    let _ = js_sys::Reflect::set(&descriptor, &JsValue::from_str("name"), &JsValue::from_str(name));
    let Ok(promise) = permissions.query(&descriptor) else {
        return "unsupported".to_string();
    };
    match JsFuture::from(promise).await {
        Ok(status) => match status.dyn_into::<web_sys::PermissionStatus>() {
            Ok(status) => match status.state() {
                web_sys::PermissionState::Granted => "granted",
                web_sys::PermissionState::Denied => "denied",
                web_sys::PermissionState::Prompt => "prompt",
                _ => "unknown",
            }
            .to_string(),
            Err(_) => "unknown".to_string(),
        },
        Err(_) => "unsupported".to_string(),
    }
}
