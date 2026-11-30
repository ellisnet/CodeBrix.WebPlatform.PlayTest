//! Network: buttons that call the backend through the generated client (a fast JSON answer, an echo, a delay of a
//! chosen length, a 500, a 404, an answer with distinctive headers), each result shown; a plain WebSocket that
//! echoes; the chat hub (SignalR), where every page that is connected sees every message, so two browser contexts
//! see each other's; and the console: lines at the info, warning and error levels, an uncaught error, and a panic.

use std::cell::RefCell;
use std::rc::Rc;

use codebrix_webplatform::signalr::use_subscription;
use dioxus::prelude::*;
use wasm_bindgen::closure::Closure;
use wasm_bindgen::JsCast;

use crate::generated::api::network;
use crate::generated::hubs::ChatHub;
use crate::generated::models::EchoRequest;
use crate::ui::{note, Log, Page, Section, StatusLog, BUTTON, INPUT, READOUT};
use crate::web;

/// The text of the deliberate uncaught error.
pub const THROWN_MESSAGE: &str = "PlayTest Site deliberate uncaught error";

/// The text of the deliberate panic.
pub const PANIC_MESSAGE: &str = "PlayTest Site deliberate panic";

/// The open WebSocket and the handlers it calls (kept together: dropping the handlers while the socket lives would
/// leave it calling freed code).
#[derive(Default)]
struct Socket {
    socket: Option<web_sys::WebSocket>,
    handlers: Vec<Closure<dyn Fn(web_sys::Event)>>,
}

/// The network page.
#[component]
pub fn Network() -> Element {
    let log: Log = use_signal(Vec::new);
    let mut fast = use_signal(String::new);
    let mut echo_text = use_signal(|| "hello".to_string());
    let mut echo = use_signal(String::new);
    let mut slow_ms = use_signal(|| "1500".to_string());
    let mut slow = use_signal(String::new);
    let mut failed = use_signal(String::new);
    let mut missing = use_signal(String::new);
    let mut headers = use_signal(String::new);
    let mut socket_state = use_signal(|| "closed".to_string());
    let mut socket_text = use_signal(|| "ping".to_string());
    let socket_messages = use_signal(Vec::<String>::new);
    let socket = use_hook(|| Rc::new(RefCell::new(Socket::default())));
    {
        let socket = socket.clone();
        use_drop(move || close_socket(&socket));
    }

    // The chat hub: connected while the page is shown; every message any page sends arrives here.
    let hub = ChatHub::use_hub();
    let hub_state = hub.use_state();
    let chat = use_signal(Vec::<String>::new);
    let mut author = use_signal(|| "guest".to_string());
    let mut chat_text = use_signal(|| "Hello from a page".to_string());
    use_subscription(|| {
        hub.on_message(move |message| {
            let mut chat = chat;
            chat.write().push(format!("#{} {}: {}", message.number, message.author, message.text));
        })
    });
    let send_hub = hub.clone();

    rsx! {
        Page { title: "Network",
            StatusLog { name: "network", log }

            Section { title: "REST calls", id: "rest-section",
                div { class: "grid grid-cols-[14rem_1fr] items-center gap-2",
                    button {
                        class: BUTTON,
                        "data-testid": "call-fast",
                        onclick: move |_| {
                            spawn(async move {
                                let text = match network::fast().await {
                                    Ok(answer) => format!("{} #{}", answer.message, answer.count),
                                    Err(error) => problem(&error),
                                };
                                note(log, format!("fast: {text}"));
                                fast.set(text);
                            });
                        },
                        "Fetch fast JSON"
                    }
                    output { class: READOUT, "data-testid": "result-fast", "{fast}" }

                    // min-w-0 / flex-1: the text field shrinks, so the button stays inside its grid cell (it
                    // overflowed into the read-out's cell, which then covered it once it showed a result).
                    div { class: "flex min-w-0 gap-2",
                        input { class: "{INPUT} min-w-0 flex-1", "aria-label": "Echo text", "data-testid": "echo-text", value: "{echo_text}", oninput: move |e| echo_text.set(e.value()) }
                        button {
                            class: BUTTON,
                            "data-testid": "call-echo",
                            onclick: move |_| {
                                let request = EchoRequest { text: echo_text() };
                                spawn(async move {
                                    let text = match network::echo(&request).await {
                                        Ok(answer) => format!("{} ({} characters, echo #{})", answer.text, answer.length, answer.count),
                                        Err(error) => problem(&error),
                                    };
                                    note(log, format!("echo: {text}"));
                                    echo.set(text);
                                });
                            },
                            "Post echo"
                        }
                    }
                    output { class: READOUT, "data-testid": "result-echo", "{echo}" }

                    div { class: "flex min-w-0 gap-2",
                        input { class: "{INPUT} min-w-0 flex-1", r#type: "number", "aria-label": "Delay in milliseconds", "data-testid": "slow-ms", value: "{slow_ms}", oninput: move |e| slow_ms.set(e.value()) }
                        button {
                            class: BUTTON,
                            "data-testid": "call-slow",
                            onclick: move |_| {
                                let ms = slow_ms().parse::<i32>().ok();
                                slow.set("waiting...".to_string());
                                spawn(async move {
                                    let text = match network::slow(ms).await {
                                        Ok(answer) => format!("waited {} ms", answer.delay_ms),
                                        Err(error) => problem(&error),
                                    };
                                    note(log, format!("slow: {text}"));
                                    slow.set(text);
                                });
                            },
                            "Call slow endpoint"
                        }
                    }
                    output { class: READOUT, "data-testid": "result-slow", "{slow}" }

                    button {
                        class: BUTTON,
                        "data-testid": "call-fail",
                        onclick: move |_| {
                            spawn(async move {
                                let text = match network::fail().await {
                                    Ok(()) => "unexpected success".to_string(),
                                    Err(error) => problem(&error),
                                };
                                note(log, format!("fail: {text}"));
                                failed.set(text);
                            });
                        },
                        "Call failing endpoint"
                    }
                    output { class: READOUT, "data-testid": "result-fail", "{failed}" }

                    button {
                        class: BUTTON,
                        "data-testid": "call-missing",
                        onclick: move |_| {
                            spawn(async move {
                                let text = match network::missing().await {
                                    Ok(()) => "unexpected success".to_string(),
                                    Err(error) => problem(&error),
                                };
                                note(log, format!("missing: {text}"));
                                missing.set(text);
                            });
                        },
                        "Call missing endpoint"
                    }
                    output { class: READOUT, "data-testid": "result-missing", "{missing}" }

                    button {
                        class: BUTTON,
                        "data-testid": "call-headers",
                        onclick: move |_| {
                            spawn(async move {
                                let text = match network::headers().await {
                                    Ok(answer) => format!("request {} with {}", answer.request_id, answer.header_names.join(", ")),
                                    Err(error) => problem(&error),
                                };
                                note(log, format!("headers: {text}"));
                                headers.set(text);
                            });
                        },
                        "Call headers endpoint"
                    }
                    output { class: READOUT, "data-testid": "result-headers", "{headers}" }
                }
            }

            Section { title: "WebSocket echo", id: "websocket-section",
                div { class: "flex flex-wrap items-center gap-2",
                    button {
                        class: BUTTON,
                        "data-testid": "ws-connect",
                        onclick: {
                            let socket = socket.clone();
                            move |_| open_socket(&socket, log, socket_state, socket_messages)
                        },
                        "Connect WebSocket"
                    }
                    button {
                        class: BUTTON,
                        "data-testid": "ws-disconnect",
                        onclick: {
                            let socket = socket.clone();
                            move |_| {
                                close_socket(&socket);
                                socket_state.set("closed".to_string());
                                note(log, "WebSocket closed by the page");
                            }
                        },
                        "Disconnect WebSocket"
                    }
                    input { class: INPUT, "aria-label": "WebSocket message", "data-testid": "ws-text", value: "{socket_text}", oninput: move |e| socket_text.set(e.value()) }
                    button {
                        class: BUTTON,
                        "data-testid": "ws-send",
                        onclick: {
                            let socket = socket.clone();
                            move |_| {
                                let text = socket_text();
                                let sent = socket.borrow().socket.as_ref().map(|s| s.send_with_str(&text).is_ok()).unwrap_or(false);
                                note(log, if sent { format!("WebSocket sent: {text}") } else { "WebSocket not open".to_string() });
                            }
                        },
                        "Send over WebSocket"
                    }
                }
                p { class: READOUT, "data-testid": "ws-state", "WebSocket: {socket_state}" }
                ul { "data-testid": "ws-messages", "aria-label": "WebSocket messages", class: "h-20 overflow-y-auto font-mono text-xs",
                    for (index, message) in socket_messages().iter().enumerate() {
                        li { key: "{index}", "{message}" }
                    }
                }
            }

            Section { title: "Chat hub (SignalR)", id: "chat-section",
                p { class: READOUT, "data-testid": "hub-state", "Hub: {hub_state:?}" }
                div { class: "flex flex-wrap items-center gap-2",
                    input { class: INPUT, "aria-label": "Chat author", "data-testid": "chat-author", value: "{author}", oninput: move |e| author.set(e.value()) }
                    input { class: INPUT, "aria-label": "Chat message", "data-testid": "chat-text", value: "{chat_text}", oninput: move |e| chat_text.set(e.value()) }
                    button {
                        class: BUTTON,
                        "data-testid": "chat-send",
                        onclick: move |_| {
                            let hub = send_hub.clone();
                            let (who, text) = (author(), chat_text());
                            spawn(async move {
                                match hub.send(&who, &text).await {
                                    Ok(message) => note(log, format!("Chat sent #{}", message.number)),
                                    Err(error) => note(log, format!("Chat failed: {}", error.message())),
                                }
                            });
                        },
                        "Send to chat"
                    }
                }
                ul { "data-testid": "chat-messages", "aria-label": "Chat messages", class: "h-24 overflow-y-auto font-mono text-xs",
                    for (index, line) in chat().iter().enumerate() {
                        li { key: "{index}", "data-testid": "chat-message", "{line}" }
                    }
                }
            }

            Section { title: "Console and errors", id: "console-section",
                div { class: "flex flex-wrap gap-2",
                    button { class: BUTTON, "data-testid": "console-log", onclick: move |_| { web::console_log("PlayTest log line"); note(log, "console.log written"); }, "Log to console" }
                    button { class: BUTTON, "data-testid": "console-info", onclick: move |_| { web::console_info("PlayTest info line"); note(log, "console.info written"); }, "Info to console" }
                    button { class: BUTTON, "data-testid": "console-warn", onclick: move |_| { web::console_warn("PlayTest warning line"); note(log, "console.warn written"); }, "Warning to console" }
                    button { class: BUTTON, "data-testid": "console-error", onclick: move |_| { web::console_error("PlayTest error line"); note(log, "console.error written"); }, "Error to console" }
                    button {
                        class: BUTTON,
                        "data-testid": "throw-error",
                        onclick: move |_| {
                            note(log, "Uncaught error scheduled");
                            throw_uncaught();
                        },
                        "Throw an uncaught error"
                    }
                    button {
                        class: "rounded-md bg-red-700 px-3 py-1 text-sm text-white",
                        "data-testid": "panic-button",
                        onclick: move |_| deliberate_panic(),
                        "Panic (stops the application)"
                    }
                }
            }
        }
    }
}

/// An error answer as one line: "error 500 server_error: <title>".
fn problem(error: &codebrix_webplatform::api::ApiError) -> String {
    match error.status() {
        Some(status) => format!("error {status} {}: {}", error.code(), error.message()),
        None => format!("error {}: {}", error.code(), error.message()),
    }
}

/// Throws a JavaScript Error that nothing catches, from a timer callback of its own - outside Dioxus's event
/// handling, so the application keeps working. The browser reports it as an uncaught error of the page.
fn throw_uncaught() {
    let callback = Closure::once_into_js(throw_now);
    let _ = web::window().set_timeout_with_callback_and_timeout_and_arguments_0(callback.unchecked_ref(), 0);
}

/// Throws the deliberate uncaught error (called from a timer).
fn throw_now() {
    wasm_bindgen::throw_val(js_sys::Error::new(THROWN_MESSAGE).into());
}

/// Panics on purpose: the panic hook writes the message to the console as an error, then the browser reports
/// WebAssembly's own error; the application does not answer any more (reload the page).
fn deliberate_panic() {
    panic!("{PANIC_MESSAGE}");
}

/// Opens the echo WebSocket (closing one that is open), with handlers that write into the page's signals.
fn open_socket(socket: &Rc<RefCell<Socket>>, log: Log, state: Signal<String>, messages: Signal<Vec<String>>) {
    close_socket(socket);
    let address = codebrix_webplatform::browser::origin().replacen("http", "ws", 1) + "/api/ws/echo";
    let ws = match web_sys::WebSocket::new(&address) {
        Ok(ws) => ws,
        Err(error) => {
            note(log, format!("WebSocket failed: {}", web::js_text(&error)));
            return;
        }
    };
    let app = web::InApp::capture();
    let mut state = state;
    state.set("connecting".to_string());
    let on_open = {
        let app = app.clone();
        Closure::<dyn Fn(web_sys::Event)>::new(move |_| {
            app.run(|| {
                let mut state = state;
                state.set("open".to_string());
                note(log, "WebSocket open");
            })
        })
    };
    let on_message = {
        let app = app.clone();
        Closure::<dyn Fn(web_sys::Event)>::new(move |event: web_sys::Event| {
            let text = event.dyn_ref::<web_sys::MessageEvent>().and_then(|m| m.data().as_string()).unwrap_or_default();
            app.run(|| {
                let mut messages = messages;
                messages.write().push(text.clone());
                note(log, format!("WebSocket received: {text}"));
            })
        })
    };
    let on_close = {
        let app = app.clone();
        Closure::<dyn Fn(web_sys::Event)>::new(move |_| {
            app.run(|| {
                let mut state = state;
                state.set("closed".to_string());
                note(log, "WebSocket closed");
            })
        })
    };
    ws.set_onopen(Some(on_open.as_ref().unchecked_ref()));
    ws.set_onmessage(Some(on_message.as_ref().unchecked_ref()));
    ws.set_onclose(Some(on_close.as_ref().unchecked_ref()));
    let mut kept = socket.borrow_mut();
    kept.socket = Some(ws);
    kept.handlers = vec![on_open, on_message, on_close];
}

/// Closes the WebSocket, if one is open, and drops its handlers.
fn close_socket(socket: &Rc<RefCell<Socket>>) {
    let mut kept = socket.borrow_mut();
    if let Some(ws) = kept.socket.take() {
        ws.set_onopen(None);
        ws.set_onmessage(None);
        ws.set_onclose(None);
        let _ = ws.close();
    }
    kept.handlers.clear();
}
