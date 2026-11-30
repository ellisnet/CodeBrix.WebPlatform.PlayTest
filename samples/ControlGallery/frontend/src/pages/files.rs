//! Files: a single and a multiple file input (the chosen names and sizes shown, and the files uploaded to the
//! backend, which answers name, size and SHA-256 per file), a button that opens a file chooser from code, a download
//! the backend answers as an attachment, a link with the `download` attribute, and a download that starts after a
//! delay.

use dioxus::html::FileData;
use dioxus::prelude::*;

use crate::generated::api::files;
use crate::generated::models::{UploadFile, UploadRequest};
use crate::ui::{note, Log, Page, Section, StatusLog, BUTTON, READOUT};
use crate::web;

/// How long the delayed download waits, in milliseconds.
pub const DOWNLOAD_DELAY_MS: u32 = 1500;

/// The file name the `a download` link asks the browser to save under.
pub const REPORT_DOWNLOAD_NAME: &str = "gallery-report.csv";

/// The files page.
#[component]
pub fn Files() -> Element {
    let log: Log = use_signal(Vec::new);
    let chosen_single = use_signal(String::new);
    let chosen_multiple = use_signal(String::new);
    let chosen_button = use_signal(String::new);
    let uploaded_single = use_signal(String::new);
    let uploaded_multiple = use_signal(String::new);
    let uploaded_button = use_signal(String::new);
    rsx! {
        Page {
            title: "Files",
            description: "Choosing one file or several, each uploaded to the backend at once; a file chooser opened from code; and three kinds of download.",
            StatusLog { name: "files", log }

            Section { title: "Choosing and uploading", id: "upload-section",
                div { class: "grid grid-cols-[10rem_1fr] items-center gap-2",
                    label { r#for: "single-file", "Single file" }
                    input {
                        id: "single-file",
                        r#type: "file",
                        "data-testid": "single-file",
                        onchange: move |e| choose(log, "single", e.files(), chosen_single, uploaded_single),
                    }
                    label { r#for: "multiple-files", "Several files" }
                    input {
                        id: "multiple-files",
                        r#type: "file",
                        multiple: true,
                        "data-testid": "multiple-files",
                        onchange: move |e| choose(log, "multiple", e.files(), chosen_multiple, uploaded_multiple),
                    }
                }
                p { class: READOUT, "data-testid": "chosen-single", "Chosen (single): {chosen_single}" }
                p { class: READOUT, "data-testid": "uploaded-single", "Uploaded (single): {uploaded_single}" }
                p { class: READOUT, "data-testid": "chosen-multiple", "Chosen (several): {chosen_multiple}" }
                p { class: READOUT, "data-testid": "uploaded-multiple", "Uploaded (several): {uploaded_multiple}" }
            }

            Section { title: "A file chooser opened from code", id: "chooser-section",
                input {
                    id: "hidden-file-input",
                    r#type: "file",
                    class: "hidden",
                    "aria-label": "Hidden file input",
                    "data-testid": "hidden-file-input",
                    onchange: move |e| choose(log, "button", e.files(), chosen_button, uploaded_button),
                }
                button {
                    class: BUTTON,
                    "data-testid": "open-file-chooser",
                    onclick: move |_| {
                        if let Some(input) = web::element::<web_sys::HtmlInputElement>("hidden-file-input") {
                            input.click();
                            note(log, "File chooser opened");
                        }
                    },
                    "Choose a file"
                }
                p { class: READOUT, "data-testid": "chosen-button", "Chosen (button): {chosen_button}" }
                p { class: READOUT, "data-testid": "uploaded-button", "Uploaded (button): {uploaded_button}" }
            }

            Section { title: "Downloads", id: "download-section",
                ul { class: "list-disc space-y-1 pl-6",
                    li {
                        a { href: files::attachment_url(), class: "text-sky-800 underline dark:text-sky-300", "data-testid": "download-attachment",
                            "Download the attachment"
                        }
                    }
                    li {
                        a { href: files::report_url(), download: REPORT_DOWNLOAD_NAME, class: "text-sky-800 underline dark:text-sky-300", "data-testid": "download-report",
                            "Download the report"
                        }
                    }
                }
                button {
                    class: BUTTON,
                    "data-testid": "download-delayed",
                    onclick: move |_| {
                        note(log, "Delayed download requested");
                        spawn(async move {
                            web::sleep(DOWNLOAD_DELAY_MS).await;
                            codebrix_webplatform::browser::navigate(&files::delayed_url());
                            note(log, "Delayed download started");
                        });
                    },
                    "Download after a delay"
                }
            }
        }
    }
}

/// Shows the files chosen in an input (name and size) and uploads them, showing the backend's answer.
fn choose(log: Log, input: &'static str, chosen: Vec<FileData>, shown: Signal<String>, uploaded: Signal<String>) {
    let (mut shown, mut uploaded) = (shown, uploaded);
    let text = chosen.iter().map(|f| format!("{} ({} bytes)", f.name(), f.size())).collect::<Vec<_>>().join(", ");
    note(log, format!("Chosen ({input}): {text}"));
    shown.set(text);
    uploaded.set("uploading...".to_string());
    if chosen.is_empty() {
        uploaded.set(String::new());
        return;
    }
    spawn(async move {
        let mut sent = Vec::new();
        for file in chosen {
            match file.read_bytes().await {
                Ok(bytes) => sent.push(UploadFile {
                    name: file.name(),
                    content_type: file.content_type().unwrap_or_default(),
                    content: web::base64(&bytes),
                }),
                Err(error) => {
                    uploaded.set(format!("error: could not read {}: {error}", file.name()));
                    return;
                }
            }
        }
        match files::upload(&UploadRequest { input: input.to_string(), files: sent }).await {
            Ok(receipt) => {
                let text = receipt.files.iter().map(|f| format!("{} {} {}", f.name, f.size, f.sha256)).collect::<Vec<_>>().join(", ");
                note(log, format!("Uploaded ({input}): {text}"));
                uploaded.set(text);
            }
            Err(error) => {
                note(log, format!("Upload failed ({input}): {}", error.message()));
                uploaded.set(format!("error: {}", error.message()));
            }
        }
    });
}
