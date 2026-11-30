//! Audio: PLAIN browser audio (Web Audio through web-sys - an AudioContext and an oscillator), with no audio
//! library: "Play tone" starts a 440 Hz tone, "Stop" ends it, and the page shows the context's state as the browser
//! reports it. Opened with `?autostart`, the page starts the tone as soon as it appears, without a click, to show
//! what the browser's autoplay policy does (the state stays "suspended" where sound needs a gesture).

use std::cell::RefCell;
use std::rc::Rc;

use dioxus::prelude::*;
use wasm_bindgen::closure::Closure;
use wasm_bindgen::JsCast;

use crate::ui::{note, Log, Page, Section, StatusLog, BUTTON, READOUT};
use crate::web;

/// The tone's frequency, in hertz.
pub const TONE_HZ: f32 = 440.0;

/// The tone's loudness (0 to 1).
const TONE_GAIN: f32 = 0.1;

/// The page's audio: the context (made at the first play) and the oscillator while the tone plays.
#[derive(Default)]
struct Tone {
    context: Option<web_sys::AudioContext>,
    oscillator: Option<web_sys::OscillatorNode>,
    on_state: Option<Closure<dyn Fn()>>,
}

/// The audio page.
#[component]
pub fn Audio() -> Element {
    let log: Log = use_signal(Vec::new);
    let state = use_signal(|| "none".to_string());
    let playing = use_signal(|| false);
    let tone = use_hook(|| Rc::new(RefCell::new(Tone::default())));
    let app = use_hook(web::InApp::capture);
    let autostart = use_hook(|| codebrix_webplatform::browser::opened_query_value("autostart").is_some());
    use_hook({
        let (tone, app) = (tone.clone(), app.clone());
        move || {
            if autostart {
                note(log, "Autostart requested");
                play(&tone, &app, log, state, playing);
            }
        }
    });
    {
        let tone = tone.clone();
        use_drop(move || {
            let mut tone = tone.borrow_mut();
            if let Some(oscillator) = tone.oscillator.take() {
                let _ = oscillator.stop();
            }
            if let Some(context) = tone.context.take() {
                context.set_onstatechange(None);
                let _ = context.close();
            }
            tone.on_state = None;
        });
    }
    rsx! {
        Page {
            title: "Audio",
            description: "A quiet 440 Hz tone played with the browser's own Web Audio, and the audio context's state as the browser reports it.",
            StatusLog { name: "audio", log }
            Section { title: "A tone", id: "tone-section",
                div { class: "flex gap-2",
                    button {
                        class: BUTTON,
                        "data-testid": "play-tone",
                        onclick: {
                            let (tone, app) = (tone.clone(), app.clone());
                            move |_| play(&tone, &app, log, state, playing)
                        },
                        "Play tone"
                    }
                    button {
                        class: BUTTON,
                        "data-testid": "stop-tone",
                        onclick: {
                            let tone = tone.clone();
                            move |_| {
                                let mut playing = playing;
                                if let Some(oscillator) = tone.borrow_mut().oscillator.take() {
                                    let _ = oscillator.stop();
                                    note(log, "Tone stopped");
                                }
                                playing.set(false);
                            }
                        },
                        "Stop"
                    }
                }
                p { class: READOUT, "data-testid": "audio-state", "Audio context: {state}" }
                p { class: READOUT, "data-testid": "tone-playing", "Tone playing: {playing}" }
            }
        }
    }
}

/// Starts the tone: makes the context the first time (with a handler that shows each state change), resumes it, and
/// starts a new oscillator through a quiet gain.
fn play(tone: &Rc<RefCell<Tone>>, app: &web::InApp, log: Log, state: Signal<String>, playing: Signal<bool>) {
    let (mut state, mut playing) = (state, playing);
    let mut tone = tone.borrow_mut();
    if tone.context.is_none() {
        match web_sys::AudioContext::new() {
            Ok(context) => {
                let on_state = {
                    let (context, app) = (context.clone(), app.clone());
                    Closure::<dyn Fn()>::new(move || {
                        let text = state_text(context.state());
                        app.run(|| {
                            let mut state = state;
                            state.set(text.clone());
                            note(log, format!("Audio context: {text}"));
                        })
                    })
                };
                context.set_onstatechange(Some(on_state.as_ref().unchecked_ref()));
                tone.on_state = Some(on_state);
                tone.context = Some(context);
            }
            Err(error) => {
                note(log, format!("No audio context: {}", web::js_text(&error)));
                return;
            }
        }
    }
    let Some(context) = tone.context.clone() else {
        return;
    };
    let _ = context.resume();
    if let Some(old) = tone.oscillator.take() {
        let _ = old.stop();
    }
    let started = (|| -> Result<web_sys::OscillatorNode, wasm_bindgen::JsValue> {
        let oscillator = context.create_oscillator()?;
        oscillator.set_type(web_sys::OscillatorType::Sine);
        oscillator.frequency().set_value(TONE_HZ);
        let gain = context.create_gain()?;
        gain.gain().set_value(TONE_GAIN);
        oscillator.connect_with_audio_node(&gain)?;
        gain.connect_with_audio_node(&context.destination())?;
        oscillator.start()?;
        Ok(oscillator)
    })();
    match started {
        Ok(oscillator) => {
            tone.oscillator = Some(oscillator);
            playing.set(true);
            note(log, "Tone started");
        }
        Err(error) => note(log, format!("Tone failed: {}", web::js_text(&error))),
    }
    let text = state_text(context.state());
    state.set(text);
}

/// The context's state as the browser names it.
fn state_text(state: web_sys::AudioContextState) -> String {
    match state {
        web_sys::AudioContextState::Suspended => "suspended",
        web_sys::AudioContextState::Running => "running",
        web_sys::AudioContextState::Closed => "closed",
        _ => "unknown",
    }
    .to_string()
}
