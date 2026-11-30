//! Keyboard and pointer: a focusable key area that logs every key down and up (chord, code, auto-repeat), a pointer
//! area that logs presses, releases and moves with their coordinates and buttons (for mouse tests and continuous
//! movement), a touch area, a wheel area and a scrolling box, HTML5 drag and drop (draggable items onto drop zones),
//! and a slider dragged with POINTER events - the drag Firefox's protocol can do, since it cannot do HTML5 drag and
//! drop.

use dioxus::prelude::*;

use crate::ui::{note, Log, Page, Section, StatusLog, READOUT};
use crate::web;

/// The keyboard and pointer page.
#[component]
pub fn InputPage() -> Element {
    let log: Log = use_signal(Vec::new);
    let moves = use_signal(|| 0u32);
    let last_move = use_signal(|| "none".to_string());
    let mut held = use_signal(|| "none".to_string());
    let mut dragged = use_signal(|| None::<String>);
    let mut zones = use_signal(|| (Vec::<String>::new(), Vec::<String>::new()));
    let mut slider = use_signal(|| 0i32);
    let mut sliding = use_signal(|| false);

    let pointer = move |kind: &'static str| {
        move |e: PointerEvent| {
            if let Some(event) = e.data().downcast::<web_sys::PointerEvent>() {
                let line = format!("{kind} {},{} button={} buttons={} type={}", event.offset_x(), event.offset_y(), event.button(), event.buttons(), event.pointer_type());
                if kind == "pointermove" {
                    let (mut moves, mut last_move) = (moves, last_move);
                    moves += 1;
                    last_move.set(format!("{},{} buttons={}", event.offset_x(), event.offset_y(), event.buttons()));
                } else {
                    note(log, line);
                }
            }
        }
    };
    let touch = move |kind: &'static str| {
        move |e: TouchEvent| {
            if let Some(event) = e.data().downcast::<web_sys::TouchEvent>() {
                let changed = event.changed_touches();
                let point = changed.get(0).map(|t| format!(" at {},{}", t.client_x(), t.client_y())).unwrap_or_default();
                note(log, format!("{kind} touches={} changed={}{point}", event.touches().length(), changed.length()));
            }
        }
    };
    let (zone_one, zone_two) = zones();
    rsx! {
        Page {
            title: "Keyboard and pointer",
            description: "Every key down and up with its chord, pointer presses and moves with their positions, touch, the wheel, scrolling, HTML5 drag and drop and a slider dragged with the pointer.",
            StatusLog { name: "input", log }

            Section { title: "Keys", id: "keys-section",
                div {
                    tabindex: "0",
                    role: "group",
                    "aria-label": "Key area",
                    "data-testid": "key-area",
                    class: "rounded border-2 border-dashed border-slate-400 p-4 focus:border-sky-600 focus:outline-none",
                    onkeydown: move |e| {
                        if let Some(event) = e.data().downcast::<web_sys::KeyboardEvent>() {
                            held.set(web::chord(event));
                            note(log, web::key_line("keydown", event));
                        }
                    },
                    onkeyup: move |e| {
                        if let Some(event) = e.data().downcast::<web_sys::KeyboardEvent>() {
                            held.set("none".to_string());
                            note(log, web::key_line("keyup", event));
                        }
                    },
                    "Click here, then type. Every key down and up is logged."
                }
                p { class: READOUT, "data-testid": "key-held", "Last chord down: {held}" }
            }

            Section { title: "Pointer", id: "pointer-section",
                div {
                    role: "img",
                    "aria-label": "Pointer area",
                    "data-testid": "pointer-area",
                    class: "h-48 w-full touch-none select-none rounded bg-sky-100 dark:bg-sky-950",
                    onpointerdown: pointer("pointerdown"),
                    onpointerup: pointer("pointerup"),
                    onpointermove: pointer("pointermove"),
                    onclick: move |e| {
                        if let Some(event) = e.data().downcast::<web_sys::MouseEvent>() {
                            note(log, format!("click {},{} button={} detail={}{}", event.offset_x(), event.offset_y(), event.button(), event.detail(), modifiers(event)));
                        }
                    },
                    ondoubleclick: move |_| note(log, "dblclick"),
                    oncontextmenu: move |e| {
                        e.prevent_default();
                        note(log, "contextmenu");
                    },
                }
                p { class: READOUT, "data-testid": "pointer-moves", "Moves: {moves}" }
                p { class: READOUT, "data-testid": "pointer-last-move", "Last move: {last_move}" }
            }

            Section { title: "Touch", id: "touch-section",
                div {
                    role: "button",
                    tabindex: "0",
                    "aria-label": "Touch area",
                    "data-testid": "touch-area",
                    class: "h-24 w-full touch-none select-none rounded bg-emerald-100 dark:bg-emerald-950",
                    ontouchstart: touch("touchstart"),
                    ontouchend: touch("touchend"),
                    onclick: move |_| note(log, "tap"),
                }
            }

            Section { title: "Wheel and scrolling", id: "wheel-section",
                div {
                    role: "img",
                    "aria-label": "Wheel area",
                    "data-testid": "wheel-area",
                    class: "h-24 w-full rounded bg-amber-100 dark:bg-amber-950",
                    onwheel: move |e| {
                        if let Some(event) = e.data().downcast::<web_sys::WheelEvent>() {
                            e.prevent_default();
                            note(log, format!("wheel dx={} dy={} mode={}", event.delta_x(), event.delta_y(), event.delta_mode()));
                        }
                    },
                }
                div {
                    role: "region",
                    "aria-label": "Scrolling log box",
                    "data-testid": "scroll-log-box",
                    class: "h-24 overflow-y-auto rounded border border-slate-300 dark:border-slate-700",
                    onscroll: move |e| note(log, format!("scroll top={}", e.scroll_top().round())),
                    for n in 1..=30u32 {
                        p { key: "{n}", class: "px-2", "Line {n}" }
                    }
                }
            }

            Section { title: "Drag and drop (HTML5)", id: "dnd-section",
                div { class: "flex gap-2",
                    for item in ["A", "B"] {
                        div {
                            key: "{item}",
                            draggable: "true",
                            role: "button",
                            tabindex: "0",
                            "aria-label": "Item {item}",
                            "data-testid": "drag-item-{item}",
                            class: "cursor-move rounded bg-violet-200 px-3 py-2 dark:bg-violet-900",
                            ondragstart: move |e| {
                                if let Some(event) = e.data().downcast::<web_sys::DragEvent>() {
                                    if let Some(transfer) = event.data_transfer() {
                                        let _ = transfer.set_data("text/plain", item);
                                    }
                                }
                                dragged.set(Some(item.to_string()));
                                note(log, format!("dragstart {item}"));
                            },
                            ondragend: move |_| note(log, format!("dragend {item}")),
                            "Item {item}"
                        }
                    }
                }
                div { class: "mt-2 grid grid-cols-2 gap-2",
                    for (index, zone) in ["Zone 1", "Zone 2"].into_iter().enumerate() {
                        div {
                            key: "{zone}",
                            role: "region",
                            "aria-label": "{zone}",
                            "data-testid": "drop-zone-{index + 1}",
                            class: "h-24 rounded border-2 border-dashed border-violet-500 p-2",
                            ondragover: move |e| e.prevent_default(),
                            ondrop: move |e| {
                                e.prevent_default();
                                let item = dragged().unwrap_or_else(|| "?".to_string());
                                note(log, format!("Dropped {item} on {zone}"));
                                let mut all = zones.write();
                                if index == 0 { all.0.push(item) } else { all.1.push(item) }
                                dragged.set(None);
                            },
                            "{zone}: "
                            span { "data-testid": "drop-zone-{index + 1}-items",
                                {if index == 0 { zone_one.join(",") } else { zone_two.join(",") }}
                            }
                        }
                    }
                }
            }

            Section { title: "Pointer drag (a slider)", id: "pointer-drag-section",
                div {
                    id: "pointer-slider",
                    role: "slider",
                    tabindex: "0",
                    "aria-label": "Pointer slider",
                    "aria-valuemin": "0",
                    "aria-valuemax": "100",
                    "aria-valuenow": "{slider}",
                    "data-testid": "pointer-slider",
                    class: "relative h-8 w-full touch-none select-none rounded bg-slate-300 dark:bg-slate-700",
                    onpointerdown: move |e| {
                        if let Some(event) = e.data().downcast::<web_sys::PointerEvent>() {
                            if let Some(track) = web::element::<web_sys::Element>("pointer-slider") {
                                let _ = track.set_pointer_capture(event.pointer_id());
                            }
                        }
                        sliding.set(true);
                        if let Some(v) = slider_value(&e) { slider.set(v); }
                        note(log, format!("slider drag start at {}", slider()));
                    },
                    onpointermove: move |e| {
                        if sliding() {
                            if let Some(v) = slider_value(&e) { slider.set(v); }
                        }
                    },
                    onpointerup: move |e| {
                        if sliding() {
                            if let Some(v) = slider_value(&e) { slider.set(v); }
                            sliding.set(false);
                            note(log, format!("slider drag end at {}", slider()));
                        }
                    },
                    onkeydown: move |e| {
                        let step = match e.key() {
                            Key::ArrowRight | Key::ArrowUp => 1,
                            Key::ArrowLeft | Key::ArrowDown => -1,
                            _ => 0,
                        };
                        if step != 0 {
                            e.prevent_default();
                            slider.set((slider() + step).clamp(0, 100));
                            note(log, format!("slider key to {}", slider()));
                        }
                    },
                    div {
                        class: "pointer-events-none absolute top-0 h-8 w-2 -translate-x-1/2 rounded bg-sky-700",
                        "data-testid": "pointer-slider-thumb",
                        left: "{slider}%",
                    }
                }
                p { class: READOUT, "data-testid": "pointer-slider-value", "Slider value: {slider}" }
            }
        }
    }
}

/// The modifier keys held during a mouse event, as " +Control+Shift" (nothing when none is held).
fn modifiers(event: &web_sys::MouseEvent) -> String {
    let held: Vec<&str> = [(event.ctrl_key(), "Control"), (event.alt_key(), "Alt"), (event.shift_key(), "Shift"), (event.meta_key(), "Meta")]
        .into_iter()
        .filter_map(|(down, name)| down.then_some(name))
        .collect();
    if held.is_empty() {
        String::new()
    } else {
        format!(" +{}", held.join("+"))
    }
}

/// The slider value (0 to 100) under the pointer of a pointer event on the slider's track.
fn slider_value(e: &PointerEvent) -> Option<i32> {
    let data = e.data();
    let event = data.downcast::<web_sys::PointerEvent>()?;
    let width = web::element::<web_sys::HtmlElement>("pointer-slider").map(|t| t.client_width()).unwrap_or(1).max(1);
    Some(((event.offset_x() as f64 / width as f64) * 100.0).round().clamp(0.0, 100.0) as i32)
}
