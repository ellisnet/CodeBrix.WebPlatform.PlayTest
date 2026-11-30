//! The few pieces every page uses: the page's frame (its title in the browser's tab, its one level-1 heading and a
//! sentence on what it demonstrates), a titled section, and the STATUS LINE and LOG every page writes what happened
//! into (Tailwind classes only: the site's policy allows no inline style attributes).

use dioxus::prelude::*;

/// What a page has seen, newest last; the status line shows the newest entry.
pub type Log = Signal<Vec<String>>;

/// The most entries a log keeps (the oldest go first).
const LOG_LIMIT: usize = 300;

/// The site's name, the end of every page's title.
pub const SITE_NAME: &str = "Control Gallery";

/// Adds an entry to a page's log (and so to its status line).
pub fn note(log: Log, text: impl Into<String>) {
    let mut log = log;
    let mut entries = log.write();
    entries.push(text.into());
    let excess = entries.len().saturating_sub(LOG_LIMIT);
    entries.drain(..excess);
}

/// A page: sets the browser's title to "<title> - Control Gallery", shows the title as the page's heading and the
/// description under it, then the page's content.
#[component]
pub fn Page(title: String, description: String, children: Element) -> Element {
    // CSP-safe: document.title through the platform's binding, never Dioxus's document::Title (a script).
    codebrix_webplatform::browser::set_title(&format!("{title} - {SITE_NAME}"));
    rsx! {
        h1 { class: "text-2xl font-semibold", "data-testid": "page-heading", "{title}" }
        p { class: "mt-1 max-w-3xl text-sm text-slate-600 dark:text-slate-400", "data-testid": "page-description", "{description}" }
        div { class: "mt-4 space-y-4", {children} }
    }
}

/// A titled group of controls.
#[component]
pub fn Section(title: String, #[props(default)] id: String, children: Element) -> Element {
    rsx! {
        section { class: "rounded-lg border border-slate-300 p-4 dark:border-slate-700", "data-testid": "{id}",
            h2 { class: "text-base font-semibold", "{title}" }
            div { class: "mt-2 space-y-2", {children} }
        }
    }
}

/// A page's status line (`role="status"`, test id `<name>-status`, the newest entry) and its log (a list named
/// "Event log", test id `<name>-log`, every entry oldest first, each item with test id `<name>-log-entry`). Both have
/// FIXED heights (the log scrolls), so that writing to them never moves the controls below.
#[component]
pub fn StatusLog(name: String, log: Log) -> Element {
    let entries = log();
    let last = entries.last().cloned().unwrap_or_default();
    rsx! {
        div { class: "rounded-lg bg-slate-100 p-3 text-sm dark:bg-slate-900",
            p { role: "status", "data-testid": "{name}-status", "aria-live": "polite", class: "h-6 truncate font-mono", "{last}" }
            ol { "data-testid": "{name}-log", "aria-label": "Event log", class: "mt-2 h-32 overflow-y-auto font-mono text-xs",
                for (index, entry) in entries.iter().enumerate() {
                    li { key: "{index}", "data-testid": "{name}-log-entry", "{entry}" }
                }
            }
        }
    }
}

/// The class of a button.
pub const BUTTON: &str = "rounded-md bg-sky-700 px-3 py-1 text-sm text-white hover:bg-sky-600 disabled:bg-slate-400";

/// The class of a text input.
pub const INPUT: &str = "rounded border border-slate-400 bg-white px-2 py-1 text-sm text-slate-900 dark:bg-slate-800 dark:text-slate-100";

/// The class of a read-out line.
pub const READOUT: &str = "font-mono text-sm";

/// The class of a link in a page's text.
pub const LINK: &str = "text-sky-800 underline dark:text-sky-300";
