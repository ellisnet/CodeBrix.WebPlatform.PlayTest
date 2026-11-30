//! Small helpers on the browser (Rust only, through web-sys and js-sys; no JavaScript of the site's own): the window
//! and document, elements by id, the console, timers, key chords, base64, and running a browser callback inside the
//! application's Dioxus runtime.

use std::rc::{Rc, Weak};

use dioxus::dioxus_core::{Runtime, ScopeId};
use wasm_bindgen::{JsCast, JsValue};

/// The page's window.
pub fn window() -> web_sys::Window {
    web_sys::window().expect("the frontend runs in a page")
}

/// The page's document.
pub fn document() -> web_sys::Document {
    window().document().expect("the page has a document")
}

/// The element of an id, as the type asked for (None when there is none, or it is another kind of element).
pub fn element<T: JsCast>(id: &str) -> Option<T> {
    document().get_element_by_id(id).and_then(|e| e.dyn_into::<T>().ok())
}

/// Writes a line to the browser's console at the "log" level.
pub fn console_log(text: &str) {
    web_sys::console::log_1(&JsValue::from_str(text));
}

/// Writes a line to the browser's console at the "info" level.
pub fn console_info(text: &str) {
    web_sys::console::info_1(&JsValue::from_str(text));
}

/// Writes a line to the browser's console at the "warning" level.
pub fn console_warn(text: &str) {
    web_sys::console::warn_1(&JsValue::from_str(text));
}

/// Writes a line to the browser's console at the "error" level.
pub fn console_error(text: &str) {
    web_sys::console::error_1(&JsValue::from_str(text));
}

/// Waits `milliseconds` (a browser timer).
pub async fn sleep(milliseconds: u32) {
    codebrix_webplatform::browser::sleep_ms(milliseconds as i32).await;
}

/// A JavaScript value's text, for a message (an Error's message, or the value as text).
pub fn js_text(value: &JsValue) -> String {
    if let Some(error) = value.dyn_ref::<js_sys::Error>() {
        return String::from(error.message());
    }
    value.as_string().unwrap_or_else(|| format!("{value:?}"))
}

/// A key event as a chord: the modifiers held, in the order Control, Alt, Shift, Meta, then the key's value
/// ("Control+Shift+ArrowRight", "a", "Enter", "Space" for the space bar).
pub fn chord(event: &web_sys::KeyboardEvent) -> String {
    let mut parts = Vec::new();
    let key = event.key();
    let is = |name: &str| key == name;
    if event.ctrl_key() && !is("Control") {
        parts.push("Control".to_string());
    }
    if event.alt_key() && !is("Alt") {
        parts.push("Alt".to_string());
    }
    if event.shift_key() && !is("Shift") {
        parts.push("Shift".to_string());
    }
    if event.meta_key() && !is("Meta") {
        parts.push("Meta".to_string());
    }
    parts.push(if key == " " { "Space".to_string() } else { key });
    parts.join("+")
}

/// One line for a key event: "keydown: Control+a (KeyA)", with " repeat" for an auto-repeated one.
pub fn key_line(kind: &str, event: &web_sys::KeyboardEvent) -> String {
    let repeat = if event.repeat() { " repeat" } else { "" };
    format!("{kind}: {} ({}){repeat}", chord(event), event.code())
}

/// The bytes as standard base64 (with padding): how the JSON of a .NET byte[] carries them.
pub fn base64(bytes: &[u8]) -> String {
    const ALPHABET: &[u8; 64] = b"ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789+/";
    let mut text = String::with_capacity(bytes.len().div_ceil(3) * 4);
    for chunk in bytes.chunks(3) {
        let b = [chunk[0], *chunk.get(1).unwrap_or(&0), *chunk.get(2).unwrap_or(&0)];
        let n = ((b[0] as u32) << 16) | ((b[1] as u32) << 8) | b[2] as u32;
        text.push(ALPHABET[(n >> 18) as usize & 63] as char);
        text.push(ALPHABET[(n >> 12) as usize & 63] as char);
        text.push(if chunk.len() > 1 { ALPHABET[(n >> 6) as usize & 63] as char } else { '=' });
        text.push(if chunk.len() > 2 { ALPHABET[n as usize & 63] as char } else { '=' });
    }
    text
}

/// The application's Dioxus runtime, captured while rendering, so that a browser callback Dioxus does not run
/// itself (a WebSocket's message, a media query's change, an audio context's state) can write signals.
#[derive(Clone)]
pub struct InApp(Weak<Runtime>);

impl InApp {
    /// The runtime that is current now (call it while rendering, in a hook).
    pub fn capture() -> InApp {
        InApp(Rc::downgrade(&Runtime::current()))
    }

    /// Runs `f` inside the application's runtime (nothing happens once the application is gone).
    pub fn run(&self, f: impl FnOnce()) {
        if let Some(runtime) = self.0.upgrade() {
            runtime.in_scope(ScopeId::ROOT, f);
        }
    }
}

#[cfg(test)]
mod tests {
    use super::base64;

    #[test]
    fn base64_matches_the_standard_alphabet_and_padding() {
        assert_eq!(base64(b""), "");
        assert_eq!(base64(b"f"), "Zg==");
        assert_eq!(base64(b"fo"), "Zm8=");
        assert_eq!(base64(b"foo"), "Zm9v");
        assert_eq!(base64(b"foobar"), "Zm9vYmFy");
        assert_eq!(base64(&[0xfb, 0xff]), "+/8=");
    }
}
