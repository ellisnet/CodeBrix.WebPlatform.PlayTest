# CodeBrix.WebPlatform.PlayTest Blueprints: Controls and browser behaviours

These recipes cover what a CodeBrix.WebPlatform page is made of once it has
an address: the form controls bound to signals - text, email, password and
number fields, a text area, checkboxes with their indeterminate state, radio
groups, single and multiple selects, a range slider, date, time and colour
inputs and an editable text area - with a required-field message the browser
and a screen reader both know about, a form reset that keeps the signals and
the page in step, the mouse, wheel, keyboard, pointer and touch events a
page reads, a slider dragged with pointer capture, HTML5 drag and drop, and
the page's own modal dialog, menu button and tabs built to the ARIA patterns
with the names, roles and visibility that a person with a screen reader and
a browser test both rely on.

The second half reaches past Dioxus to the browser itself, from Rust alone
through web-sys and js-sys, because the platform's Content-Security-Policy
allows no JavaScript of the site's own: the browser's alert, confirm and
prompt, the warning before a page is left, new tabs, a file chooser opened
from code, the clipboard, localStorage and cookies, the viewport,
orientation, colour scheme, language, time zone and permissions, a browser
callback run inside the application's Dioxus runtime, a raw WebSocket whose
handlers live as long as it does, the console, panics and uncaught errors,
a 2D canvas, a WebGPU picture with its fallback, a tone through plain Web
Audio and an open shadow root.

Every recipe comes from the ControlGallery sample, where each control has a
role, an accessible name and a test id, and every page writes what happened
into a status line and a log. Reach for this file when you build a control
or call a browser API from a page; each recipe names the web-sys features it
needs, and points to the PlayTest recipe that tests it.

This file is one of the CodeBrix.WebPlatform.PlayTest blueprints. The [index](BLUEPRINTS-Index.md)
lists every recipe across all of the blueprint files and explains the
conventions the code blocks follow.

## Recipes in this file

- [Bind text, email, password, number and multi-line inputs to signals](#bind-text-email-password-number-and-multi-line-inputs-to-signals)
- [Show a required-field message the browser and a screen reader both know about](#show-a-required-field-message-the-browser-and-a-screen-reader-both-know-about)
- [Reset a form whose state lives in signals](#reset-a-form-whose-state-lives-in-signals)
- [Make an editable text area out of a contenteditable element](#make-an-editable-text-area-out-of-a-contenteditable-element)
- [Use a checkbox, and set its indeterminate state from code](#use-a-checkbox-and-set-its-indeterminate-state-from-code)
- [Group radio buttons in a fieldset with a legend](#group-radio-buttons-in-a-fieldset-with-a-legend)
- [Use a single select and a multiple select](#use-a-single-select-and-a-multiple-select)
- [Use a range slider with its value shown beside it](#use-a-range-slider-with-its-value-shown-beside-it)
- [Use date, time and colour inputs](#use-date-time-and-colour-inputs)
- [Show a counter in an output element](#show-a-counter-in-an-output-element)
- [Handle double-click, right-click, hover and focus on ordinary controls](#handle-double-click-right-click-hover-and-focus-on-ordinary-controls)
- [Read the modifier keys held during a click](#read-the-modifier-keys-held-during-a-click)
- [Put controls far down the page and inside a scrolling box](#put-controls-far-down-the-page-and-inside-a-scrolling-box)
- [Read the mouse wheel and a box's scrolling](#read-the-mouse-wheel-and-a-boxs-scrolling)
- [Log key events with their chord, code and auto-repeat](#log-key-events-with-their-chord-code-and-auto-repeat)
- [Make a focusable area that takes keys](#make-a-focusable-area-that-takes-keys)
- [Build a slider dragged with pointer events and stepped with the keys](#build-a-slider-dragged-with-pointer-events-and-stepped-with-the-keys)
- [Drag items onto drop zones with HTML5 drag and drop](#drag-items-onto-drop-zones-with-html5-drag-and-drop)
- [Handle touch events on an element](#handle-touch-events-on-an-element)
- [Open a modal dialog with the dialog element](#open-a-modal-dialog-with-the-dialog-element)
- [Build an accessible menu button with keyboard navigation](#build-an-accessible-menu-button-with-keyboard-navigation)
- [Build tabs with roving focus and the arrow keys](#build-tabs-with-roving-focus-and-the-arrow-keys)
- [Label inputs four ways](#label-inputs-four-ways)
- [Use placeholder, alternative text, title, test id and CSS hooks](#use-placeholder-alternative-text-title-test-id-and-css-hooks)
- [Hide an element in each of the usual ways](#hide-an-element-in-each-of-the-usual-ways)
- [Mark up lists, tables and heading levels for role queries](#mark-up-lists-tables-and-heading-levels-for-role-queries)
- [Show the browser's alert, confirm and prompt from Rust](#show-the-browsers-alert-confirm-and-prompt-from-rust)
- [Warn before the page is left, and take the warning off again](#warn-before-the-page-is-left-and-take-the-warning-off-again)
- [Open another page in a new tab with a link or window.open](#open-another-page-in-a-new-tab-with-a-link-or-windowopen)
- [Open a file chooser from code](#open-a-file-chooser-from-code)
- [Write and read the clipboard from Rust](#write-and-read-the-clipboard-from-rust)
- [Notice copy, cut and paste in a field](#notice-copy-cut-and-paste-in-a-field)
- [Keep a preference in localStorage](#keep-a-preference-in-localstorage)
- [Set and read a cookie from the page](#set-and-read-a-cookie-from-the-page)
- [Read the viewport, orientation and colour scheme, and follow their changes](#read-the-viewport-orientation-and-colour-scheme-and-follow-their-changes)
- [Read the language and time zone, and format an instant in them](#read-the-language-and-time-zone-and-format-an-instant-in-them)
- [Query the state of a browser permission](#query-the-state-of-a-browser-permission)
- [Run a browser callback inside the application's Dioxus runtime](#run-a-browser-callback-inside-the-applications-dioxus-runtime)
- [Open a raw WebSocket from Rust and keep its handlers alive](#open-a-raw-websocket-from-rust-and-keep-its-handlers-alive)
- [Write to the browser console at each level](#write-to-the-browser-console-at-each-level)
- [Send a panic's message to the console](#send-a-panics-message-to-the-console)
- [Throw an uncaught error without stopping the application](#throw-an-uncaught-error-without-stopping-the-application)
- [Draw on a 2D canvas from Rust](#draw-on-a-2d-canvas-from-rust)
- [Draw a still WebGPU picture with a fallback where WebGPU is missing](#draw-a-still-webgpu-picture-with-a-fallback-where-webgpu-is-missing)
- [Play a tone with plain Web Audio and close it when the page goes](#play-a-tone-with-plain-web-audio-and-close-it-when-the-page-goes)
- [Make an open shadow root from Rust](#make-an-open-shadow-root-from-rust)

## Related blueprints

- [BLUEPRINTS-ApplicationStructure.md](BLUEPRINTS-ApplicationStructure.md) - the root component, the routes, the helper module and the styling these pages sit in
- [BLUEPRINTS-BackendAndBuild.md](BLUEPRINTS-BackendAndBuild.md) - the backend actions, hub and socket the forms, uploads, downloads and live pages call
- [BLUEPRINTS-PlayTest-FormsKeyboardAndPointer.md](BLUEPRINTS-PlayTest-FormsKeyboardAndPointer.md) - testing the form controls, keys and pointer input shown here
- [BLUEPRINTS-PlayTest-DialogsFilesAndPopups.md](BLUEPRINTS-PlayTest-DialogsFilesAndPopups.md) - testing the dialogs, file choosers, the clipboard and new tabs
- [BLUEPRINTS-PlayTest-StateAndEnvironment.md](BLUEPRINTS-PlayTest-StateAndEnvironment.md) - testing storage, cookies and the browser's environment
- [BLUEPRINTS-PlayTest-MakingPagesTestable.md](BLUEPRINTS-PlayTest-MakingPagesTestable.md) - the status line, log and published state these pages use
- [BLUEPRINTS-NotYetCovered.md](BLUEPRINTS-NotYetCovered.md) - testing the touch area and other page features no test here drives

---

## Text fields and form state

### Bind text, email, password, number and multi-line inputs to signals

**Also seen in.** CodeBrix.WebPlatform WorkSite (form components)

**When you want this.** Any form. Each field's value lives in a signal, the
input shows the signal, and `oninput` writes it back, so the form's state is
always the signals and never has to be read out of the page.

**The shape.** One `use_signal` per field; each `input` has an `id` that a
`label { r#for: ... }` points at (so the label is its accessible name),
`value: "{signal}"` and `oninput` that sets the signal. A password field
says `autocomplete: "new-password"` and logs only its length.

**Code.**

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/forms.rs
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
```

**Watch for.**
- Keep a number field's value as the text the user typed (`"1"`) and parse
  it where it is used; the backend contract here takes it as a string too.
- `type` is a Rust keyword: write `r#type`, and `r#for` on a label.
- Never put a password's text in a log or status line.

**See also.** "Submit a form through the generated client and show the answer"
in BLUEPRINTS-BackendAndBuild.md for where these signals go; "Fill and clear
text fields" in BLUEPRINTS-PlayTest-FormsKeyboardAndPointer.md for the test
side.

### Show a required-field message the browser and a screen reader both know about

**Also seen in.** CodeBrix.WebPlatform WorkSite (FormAlert, field errors)

**When you want this.** A form refuses to submit while a required field is
empty and must say so where the user (and a test) looks: next to the field,
announced, and tied to the field as its error message.

**The shape.** The form has `novalidate` so the browser's own bubble does
not appear; the submit handler checks the field and sets an error signal.
The field carries `aria-invalid` from that signal and points at the message
with `aria-describedby` and `aria-errormessage`; the message element is a
`role="alert"` paragraph with a fixed height, so it does not move the form
when it appears.

**Code.**

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/forms.rs
/// The full name's message when it is left empty. The page checks the field itself before posting; the backend's own
/// check sends the same text (`FormsController.FullNameRequired` in the backend's Controllers/FormsController.cs), and
/// the two are kept equal by hand, as is the text the shared FormTests expect.
const FULL_NAME_REQUIRED: &str = "Enter your full name.";
```

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/forms.rs
    let submit = move |event: FormEvent| {
        event.prevent_default();
        if full_name().trim().is_empty() {
            name_error.set(Some(FULL_NAME_REQUIRED.to_string()));
            note(log, "submit: refused (full name required)");
            return;
        }
        name_error.set(None);
```

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/forms.rs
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
```

The backend checks the same rule and answers the platform's validation
problem when it fails:

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/backend/ControlGallery.Api/Controllers/FormsController.cs
    [HttpPost("submit")]
    [ProducesResponseType(typeof(FormReceipt), StatusCodes.Status200OK)]
    public IActionResult Submit([FromBody] FormSubmission submission)
    {
        if (submission == null || string.IsNullOrWhiteSpace(submission.FullName))
        {
            return new ApiProblemResult(ApiProblems.Validation("fullName", FullNameRequired));
        }
```

**Watch for.**
- Check in the page AND on the backend; the page's check is for the user,
  the backend's is the rule.
- A test reads all three links: the `alert` role's text, `aria-invalid`, and
  the field's accessible error message and description (see
  `Submitting_without_a_name_shows_the_required_field_message`). Reading an
  accessible description is one of the things a test cannot do on Firefox
  (PlayTest AGENT-README "WHAT FIREFOX CANNOT DO").

**See also.** "Show a validation answer beside each field" in
BLUEPRINTS-BackendAndBuild.md for showing the backend's own field messages;
"Check a required field's error message" in
BLUEPRINTS-PlayTest-FormsKeyboardAndPointer.md.

### Reset a form whose state lives in signals

**When you want this.** A Reset button on a form bound to signals. The
browser's built-in reset would put the controls back to their markup
defaults, which the signals do not know about, so the page and its state
would disagree.

**The shape.** `onreset` cancels the browser's reset with
`prevent_default()` and sets every signal back to its starting value,
including the DOM-only indeterminate property and the error message.

**Code.**

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/forms.rs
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
```

**Watch for.**
- Keep the starting values in one place; the sample repeats them in the
  signal declarations and the reset, so they must change together.

**See also.** "Reset a form" in BLUEPRINTS-PlayTest-FormsKeyboardAndPointer.md
for the test side.

### Make an editable text area out of a contenteditable element

**When you want this.** Rich or free-form text editing where a `textarea`
will not do.

**The shape.** A `div` with `contenteditable: "true"`, `role: "textbox"`,
`aria-multiline` and an `aria-label` (so it has a role and a name). Its
`oninput` reads the element's `inner_text()` through web-sys and stores it
in a signal shown below.

**Code.**

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/forms.rs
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
```

**Watch for.**
- Do not bind the element's content from the signal while the user types;
  the page only reads it.
- A browser test fills it with `FillAsync` like an input.

## Choices

### Use a checkbox, and set its indeterminate state from code

**When you want this.** A yes/no choice, and a "partly" state (a parent of
several choices) that HTML has no attribute for.

**The shape.** A checkbox inside its `label` (the wrapping label names
it), `checked` from a signal, `onchange` reading `e.checked()`.
Indeterminate is a DOM property only: the page finds the input by id
through web-sys and calls `set_indeterminate(true)`, and shows the state in
a read-out because no attribute reflects it.

**Code.**

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/forms.rs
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
```

**Watch for.**
- `r#type: "button"` on the "Make indeterminate" button: a button inside a
  form is a submit button unless it says otherwise.
- The form's reset must clear the DOM property too (`set_indeterminate(false)`;
  see "Reset a form whose state lives in signals").
- The `Cargo.toml` needs the web-sys `HtmlInputElement` feature for this.

### Group radio buttons in a fieldset with a legend

**Also seen in.** frontend/src/pages/state.rs (the preference group)

**When you want this.** One choice of several. The `fieldset`/`legend` pair
gives the group a role and an accessible name, so a test (or a screen
reader) finds "the Plan group" and then a radio in it.

**The shape.** A `fieldset` with a `legend`; one `label` wrapping each
`input r#type: "radio"` with a shared `name`; `checked` compares the signal
with the option's value; `onchange` sets the signal.

**Code.**

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/forms.rs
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
```

**Watch for.**
- Loop over a const array of `(value, label)` pairs and key each label by
  its value.
- A test scopes the lookup: `GetByRole(AriaRole.Group, new() { Name =
  "Favourite colour" }).GetByLabel("green")` (state page).

**See also.** "Keep a preference in localStorage" for the state page's group,
which also remembers the choice.

### Use a single select and a multiple select

**Also seen in.** CodeBrix.WebPlatform WorkSite (select component)

**When you want this.** A choice from a list, and several choices from a
list.

**The shape.** A single `select` binds `value` and reads `e.value()` in
`onchange`. A multiple `select` cannot hand back all chosen values through
the event, so its `onchange` reads the element's `selected_options()`
through web-sys, and each `option` sets `selected` from the signal.

**Code.**

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/forms.rs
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
```

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/forms.rs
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
```

**Watch for.**
- `selected_options` needs the web-sys features `HtmlSelectElement`,
  `HtmlOptionElement` and `HtmlCollection`.
- A test chooses by value or label: `SelectOptionAsync("dk")`,
  `SelectOptionAsync(new[] { "ham" })`.

### Use a range slider with its value shown beside it

**When you want this.** A number picked by dragging, with the current
value visible.

**The shape.** `input r#type: "range"` with `min`, `max`, `step`, the
value from an `i32` signal, `oninput` parsing `e.value()`; an `output`
element beside it shows the number.

**Code.**

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/forms.rs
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
```

**Watch for.**
- Parse defensively (`unwrap_or(0)`); the event's value is text.
- A browser test sets a range input with `FillAsync("10")` and moves it with
  the arrow keys.

### Use date, time and colour inputs

**When you want this.** A date, a time of day or a colour, with the
browser's own picker.

**The shape.** Each is an `input` of its type bound to a string signal. The
values are always in the browser's fixed formats, whatever the user's
locale: `yyyy-MM-dd`, `HH:mm`, `#rrggbb`, and the contract documents them.

**Code.**

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/forms.rs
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
```

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/backend/ControlGallery.Api/Contracts/FormContracts.cs
    /// <summary>The date input, yyyy-MM-dd or "".</summary>
    public string Date { get; set; }

    /// <summary>The time input, HH:mm or "".</summary>
    public string Time { get; set; }

    /// <summary>The colour input, #rrggbb.</summary>
    public string Colour { get; set; }
```

**Watch for.**
- An empty date or time is `""`, not a missing field; the backend contract
  treats both as strings.

## Buttons, mouse and scrolling

### Show a counter in an output element

**When you want this.** A value the page computes and shows, with a
read-out a test can check.

**The shape.** A `u32` signal incremented with `count += 1` in `onclick`,
shown in an `output` element with a test id.

**Code.**

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/actions.rs
            Section { title: "Counter", id: "counter-section",
                div { class: "flex items-center gap-2",
                    button { class: BUTTON, "data-testid": "increment", onclick: move |_| count += 1, "Increment" }
                    output { class: READOUT, "data-testid": "counter-value", "Count: {count}" }
                }
            }
```

### Handle double-click, right-click, hover and focus on ordinary controls

**When you want this.** The mouse actions a page reacts to beyond a click,
and a tooltip that describes its control.

**The shape.** `ondoubleclick`; `oncontextmenu` with `prevent_default()`
(no browser menu); `onmouseenter` / `onmouseleave` showing a
`role="tooltip"` element that the button names in `aria-describedby`;
`onfocus` / `onblur` on an input inside its label.

**Code.**

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/actions.rs
            Section { title: "Mouse actions", id: "mouse-section",
                div { class: "flex flex-wrap items-center gap-2",
                    button { class: BUTTON, "data-testid": "click-button", onclick: move |_| note(log, "Clicked: Click me"), "Click me" }
                    button { class: BUTTON, "data-testid": "double-click-button", ondoubleclick: move |_| note(log, "Double-clicked"), "Double-click me" }
                    button {
                        class: BUTTON,
                        "data-testid": "right-click-button",
                        oncontextmenu: move |event| {
                            event.prevent_default();
                            note(log, "Right-clicked");
                        },
                        "Right-click me"
                    }
                    span { class: "relative",
                        button {
                            class: BUTTON,
                            "data-testid": "hover-button",
                            "aria-describedby": "hover-tooltip",
                            onmouseenter: move |_| {
                                tooltip.set(true);
                                note(log, "Hovered");
                            },
                            onmouseleave: move |_| {
                                tooltip.set(false);
                                note(log, "Unhovered");
                            },
                            "Hover me"
                        }
                        if tooltip() {
                            span { id: "hover-tooltip", role: "tooltip", "data-testid": "tooltip", class: "absolute left-0 top-9 rounded bg-slate-800 px-2 py-1 text-xs text-white", "Tooltip text" }
                        }
                    }
                    label { class: "flex items-center gap-2",
                        "Focus field"
                        input {
                            class: INPUT,
                            "data-testid": "focus-input",
                            onfocus: move |_| note(log, "Focused: Focus field"),
                            onblur: move |_| note(log, "Blurred: Focus field"),
                        }
                    }
                }
            }
```

**Watch for.**
- The tooltip's id is referenced from the button, so it becomes the
  button's accessible description while shown.

**See also.** "Click, double-click and right-click a control" and "Hover to show
a tooltip" in BLUEPRINTS-PlayTest-LocatorsAndActions.md.

### Read the modifier keys held during a click

**When you want this.** Ctrl-click, Shift-click and similar.

**The shape.** Downcast the click to `web_sys::MouseEvent` and read
`ctrl_key`, `alt_key`, `shift_key`, `meta_key`; the sample joins the held
ones into " +Control+Shift" and logs them with the position, the button and
`detail` (the click count).

**Code.**

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/input.rs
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
```

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/input.rs
                    onclick: move |e| {
                        if let Some(event) = e.data().downcast::<web_sys::MouseEvent>() {
                            note(log, format!("click {},{} button={} detail={}{}", event.offset_x(), event.offset_y(), event.button(), event.detail(), modifiers(event)));
                        }
                    },
```

**See also.** "Use click options: a click count, a trial click, a position and
modifier keys" in BLUEPRINTS-PlayTest-LocatorsAndActions.md and "Press, release
and click the mouse at exact positions" in
BLUEPRINTS-PlayTest-FormsKeyboardAndPointer.md.

### Put controls far down the page and inside a scrolling box

**When you want this.** To check that a control below the fold, or deep
inside a scrolling region, is reached (by a user scrolling, or by a test's
action scrolling it into view).

**The shape.** A fixed-height `overflow-y-auto` box with `role="region"`
and a name holds forty rows, the last a button; a tall spacer
(`h-[2400px]`) pushes another button below the viewport.

**Code.**

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/actions.rs
            Section { title: "Scrolling", id: "scrolling-section",
                div { class: "h-40 overflow-y-auto rounded border border-slate-300 dark:border-slate-700", "data-testid": "scroll-box", "aria-label": "Scrolling box", role: "region",
                    for n in 1..=40u32 {
                        div { key: "{n}", class: "px-2 py-1",
                            if n == 40 {
                                button { class: BUTTON, "data-testid": "inner-far-button", onclick: move |_| note(log, "Clicked: Inner far button"), "Inner far button" }
                            } else {
                                "Item {n}"
                            }
                        }
                    }
                }
                div { class: "h-[2400px]", "data-testid": "spacer" }
                button { class: BUTTON, "data-testid": "far-button", onclick: move |_| note(log, "Clicked: Far down button"), "Far down button" }
            }
```

### Read the mouse wheel and a box's scrolling

**When you want this.** Zooming or stepping with the wheel, or reacting to
a scroll position.

**The shape.** `onwheel` downcasts to `web_sys::WheelEvent`, calls
`prevent_default()` (the page does not scroll) and reads the deltas and
the delta mode. A scrolling `region` with a name logs `e.scroll_top()` from
`onscroll`.

**Code.**

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/input.rs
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
```

**Watch for.**
- `delta_mode` says whether the deltas are pixels, lines or pages; read it
  before scaling.

**See also.** "Move the mouse continuously and turn the wheel" in
BLUEPRINTS-PlayTest-FormsKeyboardAndPointer.md.

## Keyboard, pointer and touch

### Log key events with their chord, code and auto-repeat

**When you want this.** Keyboard shortcuts, games, or any control that
reacts to keys, where you need to see exactly what the browser delivered:
the modifiers, the key value, the physical code, and whether the key is
auto-repeating.

**The shape.** A Dioxus keyboard handler downcasts the event data to the
`web_sys::KeyboardEvent` (`e.data().downcast::<web_sys::KeyboardEvent>()`).
`web::chord` builds "Control+Shift+ArrowRight" (modifiers in a fixed order,
"Space" for the space bar) and `web::key_line` adds the code and " repeat".

**Code.**

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/web.rs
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
```

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/forms.rs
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
```

**Watch for.**
- A modifier key's own keydown has that modifier set; the chord leaves it
  out, so pressing Shift logs "Shift", not "Shift+Shift".
- The downcast works only in the web renderer; the `KeyboardEvent` web-sys
  feature must be on.

**See also.** "Type keys, chords and text into a field" in
BLUEPRINTS-PlayTest-FormsKeyboardAndPointer.md, whose assertions read these log
lines.

### Make a focusable area that takes keys

**When you want this.** A region that is not a form field must receive
keystrokes (a canvas, a game, a custom widget).

**The shape.** A `div` with `tabindex: "0"` (so it can take focus),
`role: "group"` and an `aria-label` (so a test can find and focus it),
visible focus styling, and `onkeydown` / `onkeyup` handlers. The last chord
down is shown in a read-out until the key is released.

**Code.**

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/input.rs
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
```

**Watch for.**
- A test clicks or focuses the area first; keys go to the focused element.
- `focus:outline-none` with a coloured border keeps the focus visible.

**See also.** "Send key chords and hold keys like a game player" in
BLUEPRINTS-PlayTest-FormsKeyboardAndPointer.md.

### Build a slider dragged with pointer events and stepped with the keys

**When you want this.** A custom control (a slider, a scrubber, a knob)
that follows the pointer while the button is held, even when the pointer
leaves the element, and that keyboard users can step.

**The shape.** A `div` with `role: "slider"`, `tabindex`, a name and
`aria-valuemin` / `aria-valuemax` / `aria-valuenow`. `onpointerdown` calls
`set_pointer_capture` on the track so moves keep arriving, sets a
`sliding` flag and the value; `onpointermove` updates while sliding;
`onpointerup` ends it. `onkeydown` steps with the arrow keys. The thumb is
placed with the `left` style property, which Dioxus sets through the
element's style object (allowed by the CSP, unlike an inline `style`
attribute).

**Code.**

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/input.rs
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
```

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/input.rs
/// The slider value (0 to 100) under the pointer of a pointer event on the slider's track.
fn slider_value(e: &PointerEvent) -> Option<i32> {
    let data = e.data();
    let event = data.downcast::<web_sys::PointerEvent>()?;
    let width = web::element::<web_sys::HtmlElement>("pointer-slider").map(|t| t.client_width()).unwrap_or(1).max(1);
    Some(((event.offset_x() as f64 / width as f64) * 100.0).round().clamp(0.0, 100.0) as i32)
}
```

**Watch for.**
- Keep `aria-valuenow` in step with the value; a test asserts it (from
  `A_pointer_drag_moves_the_slider`: `ToHaveAttributeAsync("aria-valuenow",
  ...)`).
- `pointer-events-none` on the thumb so it never becomes the event target
  (offsets would then be relative to the thumb).
- Pointer-event drags work in every browser a test runs on, unlike HTML5
  drag and drop, which a test cannot drive on Firefox.

**See also.** "Change one value at run time without a style attribute" in
BLUEPRINTS-ApplicationStructure.md for the `left` property; "Drag a slider with
the pointer" in BLUEPRINTS-PlayTest-FormsKeyboardAndPointer.md.

### Drag items onto drop zones with HTML5 drag and drop

**When you want this.** Moving items between lists or onto targets with the
browser's own drag and drop.

**The shape.** Each item is `draggable: "true"` with a role, a name and a
tab stop; `ondragstart` puts the item on the `DataTransfer` and remembers
it in a signal. Each zone cancels `ondragover` (which is what makes it a
drop target) and, in `ondrop`, appends the remembered item to its list.

**Code.**

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/input.rs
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
```

**Watch for.**
- Without `prevent_default()` in `ondragover` the browser never fires
  `drop` on the zone.
- Needs the web-sys features `DragEvent` and `DataTransfer`.
- HTML5 drag and drop cannot be driven by a browser test on Firefox; a
  pointer-event drag (see "Build a slider dragged with pointer events and
  stepped with the keys") is the drag that works there.

**See also.** "Drag and drop with HTML5 drag and drop" in
BLUEPRINTS-PlayTest-FormsKeyboardAndPointer.md.

### Handle touch events on an element

**When you want this.** Touch screens: how many fingers are down and where
the changed one is.

**The shape.** A closure factory makes `ontouchstart` / `ontouchend`
handlers that downcast to `web_sys::TouchEvent` and read `touches()` and
`changed_touches()`. The area is a `role="button"` with `tabindex` and a
name, and also handles `onclick` (a tap also clicks).

**Code.**

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/input.rs
    let touch = move |kind: &'static str| {
        move |e: TouchEvent| {
            if let Some(event) = e.data().downcast::<web_sys::TouchEvent>() {
                let changed = event.changed_touches();
                let point = changed.get(0).map(|t| format!(" at {},{}", t.client_x(), t.client_y())).unwrap_or_default();
                note(log, format!("{kind} touches={} changed={}{point}", event.touches().length(), changed.length()));
            }
        }
    };
```

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/input.rs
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
```

**Watch for.**
- Needs the web-sys features `TouchEvent` and `TouchList`.
- A browser test needs a touch-enabled context (`HasTouch`) to tap; Firefox
  cannot emulate a touch screen (the sample's MAINTAINER-README, "WHAT THE
  SAMPLE DOES NOT HAVE").

## Dialogs, menus and tabs of the page

### Open a modal dialog with the dialog element

**Also seen in.** CodeBrix.WebPlatform WorkSite (Modal component)

**When you want this.** A modal of the page itself: focus kept inside,
Escape closes it, the page behind is inert, with no script of your own.

**The shape.** A `dialog` element with an id and `aria-labelledby` its
heading. The open button calls `show_modal()` on the
`HtmlDialogElement` found by id; the close button calls `close()`;
`oncancel` (Escape) updates the page's state. A read-out shows whether it is
open.

**Code.**

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/dialogs.rs
            Section { title: "A dialog of the page", id: "modal-section",
                button {
                    class: BUTTON,
                    "data-testid": "open-dialog",
                    "aria-haspopup": "dialog",
                    onclick: move |_| {
                        if let Some(dialog) = web::element::<web_sys::HtmlDialogElement>("about-dialog") {
                            let _ = dialog.show_modal();
                        }
                        dialog_open.set(true);
                        note(log, "Dialog opened");
                    },
                    "Open dialog"
                }
                p { class: READOUT, "data-testid": "dialog-state", "Dialog open: {dialog_open}" }
                dialog {
                    id: "about-dialog",
                    "aria-labelledby": "about-dialog-title",
                    "data-testid": "about-dialog",
                    class: "rounded-lg p-4 backdrop:bg-black/50",
                    oncancel: move |_| {
                        dialog_open.set(false);
                        note(log, "Dialog cancelled");
                    },
                    h2 { id: "about-dialog-title", class: "font-semibold", "About the gallery" }
                    p { "data-testid": "dialog-body", "A modal dialog of the page: Escape or the button closes it." }
                    button {
                        class: BUTTON,
                        "data-testid": "close-dialog",
                        onclick: move |_| {
                            if let Some(dialog) = web::element::<web_sys::HtmlDialogElement>("about-dialog") {
                                dialog.close();
                            }
                            dialog_open.set(false);
                            note(log, "Dialog closed");
                        },
                        "Close dialog"
                    }
                }
            }
```

**Watch for.**
- `backdrop:bg-black/50` styles the backdrop with Tailwind's `backdrop:`
  variant (no inline style).
- Needs the web-sys feature `HtmlDialogElement`.
- A test finds it with `GetByRole(AriaRole.Dialog, new() { Name = "About the
  gallery" })`, the name coming from `aria-labelledby`.

**See also.** "Test the page's own modal dialog, menu and tabs" in
BLUEPRINTS-PlayTest-DialogsFilesAndPopups.md; "Show the browser's alert, confirm
and prompt from Rust" for the browser's own dialogs.

### Build an accessible menu button with keyboard navigation

**When you want this.** A button that opens a list of actions, usable from
the keyboard: the first item focused when it opens, the arrow keys moving,
Escape closing it and giving the focus back.

**The shape.** The button has `aria-haspopup="menu"`, `aria-expanded` from
a signal and `aria-controls`. The `ul` has `role="menu"` and a name; each
`li` has `role="menuitem"` and `tabindex="-1"`. The first item takes focus
in `onmounted` through `MountedEvent::set_focus`. The list's `onkeydown`
finds the focused item from `document.active_element()` and focuses the
next or previous one; Escape closes and focuses the button.

**Code.**

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/dialogs.rs
/// The menu's items.
const MENU_ITEMS: [&str; 3] = ["Copy", "Paste", "Delete"];
```

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/dialogs.rs
            Section { title: "Menu", id: "menu-section",
                div { class: "relative inline-block",
                    button {
                        class: BUTTON,
                        id: "menu-button",
                        "data-testid": "menu-button",
                        "aria-haspopup": "menu",
                        "aria-expanded": if menu_open() { "true" } else { "false" },
                        "aria-controls": "actions-menu",
                        onclick: move |_| {
                            let open = !menu_open();
                            menu_open.set(open);
                            note(log, format!("Menu open: {open}"));
                        },
                        "Actions"
                    }
                    if menu_open() {
                        ul {
                            id: "actions-menu",
                            role: "menu",
                            "aria-label": "Actions",
                            "data-testid": "actions-menu",
                            class: "absolute left-0 top-9 z-10 w-40 rounded border border-slate-300 bg-white shadow dark:border-slate-700 dark:bg-slate-800",
                            onkeydown: move |e| {
                                match e.key() {
                                    Key::Escape => {
                                        menu_open.set(false);
                                        note(log, "Menu closed by Escape");
                                        if let Some(button) = web::element::<web_sys::HtmlElement>("menu-button") {
                                            let _ = button.focus();
                                        }
                                    }
                                    Key::ArrowDown | Key::ArrowUp => {
                                        e.prevent_default();
                                        let focused = web::document().active_element().map(|a| a.id()).unwrap_or_default();
                                        let at = MENU_ITEMS.iter().position(|i| format!("menu-item-{i}") == focused).unwrap_or(0);
                                        let next = if e.key() == Key::ArrowDown { (at + 1) % MENU_ITEMS.len() } else { (at + MENU_ITEMS.len() - 1) % MENU_ITEMS.len() };
                                        if let Some(item) = web::element::<web_sys::HtmlElement>(&format!("menu-item-{}", MENU_ITEMS[next])) {
                                            let _ = item.focus();
                                        }
                                    }
                                    _ => {}
                                }
                            },
                            for (index, item) in MENU_ITEMS.into_iter().enumerate() {
                                li {
                                    key: "{item}",
                                    id: "menu-item-{item}",
                                    role: "menuitem",
                                    tabindex: "-1",
                                    onmounted: move |e: MountedEvent| {
                                        if index == 0 {
                                            spawn(async move {
                                                let _ = e.set_focus(true).await;
                                            });
                                        }
                                    },
                                    "data-testid": "menu-item-{item}",
                                    class: "cursor-pointer px-3 py-1 hover:bg-sky-100 dark:hover:bg-sky-900",
                                    onclick: move |_| {
                                        menu_open.set(false);
                                        note(log, format!("Menu: {item}"));
                                    },
                                    "{item}"
                                }
                            }
                        }
                    }
                }
            }
```

**Watch for.**
- Give each item an id derived from its text so the handler can find the
  focused one and the next.
- `onmounted` needs the Dioxus feature `mounted` (on in this `Cargo.toml`; see "List
  exactly the web-sys features the pages use" in BLUEPRINTS-ApplicationStructure.md).

### Build tabs with roving focus and the arrow keys

**When you want this.** Tabs that follow the ARIA tabs pattern: one tab in
the tab order, arrow keys to move, the panel tied to its tab.

**The shape.** A `role="tablist"` container with a name; each tab is a
`button role="tab"` with `aria-selected`, `aria-controls` and `tabindex`
"0" for the selected one and "-1" for the rest; each panel is
`role="tabpanel"` with `aria-labelledby` its tab and `hidden` unless
selected. The tab list's `onkeydown` moves the selection and focuses the new
tab.

**Code.**

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/dialogs.rs
/// The tabs: label, test id, panel text.
const TABS: [(&str, &str, &str); 3] = [
    ("First tab", "tab-first", "The first panel's content."),
    ("Second tab", "tab-second", "The second panel's content."),
    ("Third tab", "tab-third", "The third panel's content."),
];
```

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/dialogs.rs
            Section { title: "Tabs", id: "tabs-section",
                div {
                    role: "tablist",
                    "aria-label": "Gallery tabs",
                    "data-testid": "tablist",
                    class: "flex gap-1",
                    onkeydown: move |e| {
                        let next = match e.key() {
                            Key::ArrowRight => Some((tab() + 1) % TABS.len()),
                            Key::ArrowLeft => Some((tab() + TABS.len() - 1) % TABS.len()),
                            _ => None,
                        };
                        if let Some(next) = next {
                            tab.set(next);
                            if let Some(button) = web::element::<web_sys::HtmlElement>(TABS[next].1) {
                                let _ = button.focus();
                            }
                            note(log, format!("Tab: {}", TABS[next].0));
                        }
                    },
                    for (index, (label, id, _)) in TABS.into_iter().enumerate() {
                        button {
                            key: "{id}",
                            id: "{id}",
                            role: "tab",
                            "data-testid": "{id}",
                            "aria-selected": if selected == index { "true" } else { "false" },
                            "aria-controls": "panel-{index}",
                            tabindex: if selected == index { "0" } else { "-1" },
                            class: if selected == index { "rounded-t bg-sky-700 px-3 py-1 text-sm text-white" } else { "rounded-t bg-slate-200 px-3 py-1 text-sm dark:bg-slate-800" },
                            onclick: move |_| {
                                tab.set(index);
                                note(log, format!("Tab: {label}"));
                            },
                            "{label}"
                        }
                    }
                }
                for (index, (_, id, text)) in TABS.into_iter().enumerate() {
                    div {
                        key: "panel-{index}",
                        id: "panel-{index}",
                        role: "tabpanel",
                        "aria-labelledby": "{id}",
                        "data-testid": "panel-{index}",
                        hidden: selected != index,
                        class: "rounded-b border border-slate-300 p-3 dark:border-slate-700",
                        "{text}"
                    }
                }
            }
```

**Watch for.**
- Use the `hidden` attribute for inactive panels so role queries leave them
  out.
- Clicking a tab and the arrow keys both set the same `tab` signal; the tab
  attributes are computed from it, so the two never disagree.

## Names, roles and visibility

### Label inputs four ways

**When you want this.** Every input needs an accessible name; the right
technique depends on the markup around it.

**The shape.** A `label` with `r#for` the input's id; a `label` wrapping
the input; an `aria-label` on the input; `aria-labelledby` pointing at
another element's id.

**Code.**

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/locators.rs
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
```

**Watch for.**
- All four give the same result to `GetByLabel(...)` in a browser test.

**See also.** "Find form fields by their label, placeholder, alternative text or
title" in BLUEPRINTS-PlayTest-LocatorsAndActions.md.

### Use placeholder, alternative text, title, test id and CSS hooks

**When you want this.** The remaining ways an element is named or found: a
placeholder, an image's alternative text, a title tooltip, a test id, an id
and a class.

**The shape.** Plain attributes in the markup. The picture is an `asset!`
with a fixed address (no hash suffix) also used as the site icon.
Prefer a role and an accessible name; the rest are for elements that have
none (see "Give every control a native role, an accessible name and a test
id" in BLUEPRINTS-PlayTest-MakingPagesTestable.md).

**Code.**

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/locators.rs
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
```

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/main.rs
/// The gallery's picture (made for this sample). Served without a hash suffix, at the fixed address index.html names
/// as the site icon, so the browser never asks for a missing /favicon.ico.
pub const GALLERY_PICTURE: Asset = asset!("/assets/gallery-picture.svg", AssetOptions::builder().with_hash_suffix(false));
```

### Hide an element in each of the usual ways

**When you want this.** Knowing which kind of hiding you use matters for
tests and assistive technology: `display: none`, `visibility: hidden`, a
zero-size box and `aria-hidden` are not the same.

**The shape.** Tailwind's `hidden` and `invisible`, a `h-0 w-0
overflow-hidden` box, and `aria-hidden="true"` (visible on screen, hidden
from the accessibility tree); a disabled button and a read-only input
beside them.

**Code.**

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/locators.rs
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
```

**Watch for.**
- Role queries in a browser test leave hidden elements out unless asked
  (`IncludeHidden = true`).

**See also.** "Tell hidden elements from missing ones" and "Check disabled and
read-only controls" in BLUEPRINTS-PlayTest-LocatorsAndActions.md.

### Mark up lists, tables and heading levels for role queries

**When you want this.** Content a user scans and a test reads by role: a
named list, a table with a caption and column headers, headings at their
real levels, and cards in a list that a test can filter.

**The shape.** `ul` with `aria-label`; `table` with `caption`, `thead` with
`th scope="col"`, `tbody`; `h2`-`h4`; a product list of `li` cards each with
a heading, a price and its own "Add to cart" button.

**Code.**

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/locators.rs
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
```

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/locators.rs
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
```

**Watch for.**
- Three buttons with the same name are deliberate here: a test must pick
  one (First, Nth) or narrow to its card.

**See also.** "Find headings, list items and table cells", "Handle several
matches: strict mode, First, Last and Nth" and "Narrow a list with Filter" in
BLUEPRINTS-PlayTest-LocatorsAndActions.md.

## The browser's dialogs, new tabs and leaving the page

### Show the browser's alert, confirm and prompt from Rust

**When you want this.** A quick message, a yes/no question or a line of
text from the user, with the browser's own dialogs.

**The shape.** `web_sys::Window` has `alert_with_message`,
`confirm_with_message` and `prompt_with_message_and_default`. They block
until answered; the handler logs before and after so the order is visible.

**Code.**

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/dialogs.rs
/// The alert's message.
pub const ALERT_MESSAGE: &str = "Hello from the Control Gallery";
/// The confirm's question.
pub const CONFIRM_MESSAGE: &str = "Do you agree?";
/// The prompt's question and its default answer.
pub const PROMPT_MESSAGE: &str = "What is your name?";
/// The prompt's default answer.
pub const PROMPT_DEFAULT: &str = "Guest";
```

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/dialogs.rs
            Section { title: "Browser dialogs", id: "browser-dialogs",
                div { class: "flex flex-wrap gap-2",
                    button {
                        class: BUTTON,
                        "data-testid": "show-alert",
                        onclick: move |_| {
                            note(log, "Alert opening");
                            let _ = web::window().alert_with_message(ALERT_MESSAGE);
                            note(log, "Alert closed");
                        },
                        "Show alert"
                    }
                    button {
                        class: BUTTON,
                        "data-testid": "show-confirm",
                        onclick: move |_| {
                            let answer = web::window().confirm_with_message(CONFIRM_MESSAGE).unwrap_or(false);
                            note(log, format!("Confirm result: {answer}"));
                        },
                        "Show confirm"
                    }
                    button {
                        class: BUTTON,
                        "data-testid": "show-prompt",
                        onclick: move |_| {
                            match web::window().prompt_with_message_and_default(PROMPT_MESSAGE, PROMPT_DEFAULT) {
                                Ok(Some(answer)) => note(log, format!("Prompt result: {answer}")),
                                _ => note(log, "Prompt result: (cancelled)"),
                            }
                        },
                        "Show prompt"
                    }
                }
```

**Watch for.**
- A cancelled prompt returns `Ok(None)`; treat errors the same way.
- In a browser test with no dialog handler, PlayTest dismisses alert,
  confirm and prompt at once (confirm false, prompt null); a handler that
  is attached must answer (PlayTest AGENT-README "DIALOGS").

**See also.** "Answer alert, confirm and prompt dialogs" and "Rely on the
default answer when no handler is attached" in
BLUEPRINTS-PlayTest-DialogsFilesAndPopups.md; "Open a modal dialog with the
dialog element" for a dialog of the page's own.

### Warn before the page is left, and take the warning off again

**When you want this.** Unsaved changes: the browser asks "leave the page?"
when the user navigates away or closes the tab.

**The shape.** A checkbox switches a `beforeunload` handler on and off. The
handler is a `Closure` that calls `prevent_default()` and sets a return
value; it is kept in an `Rc<RefCell<Option<Closure>>>` from `use_hook` so it
lives while installed, and `use_drop` removes it and drops it when the page
goes.

**Code.**

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/dialogs.rs
    // The beforeunload handler, kept while it is switched on, and taken off when the page goes.
    let handler = use_hook(|| std::rc::Rc::new(std::cell::RefCell::new(None::<Closure<dyn Fn(web_sys::BeforeUnloadEvent)>>)));
    {
        let handler = handler.clone();
        use_drop(move || {
            web::window().set_onbeforeunload(None);
            handler.borrow_mut().take();
        });
    }
```

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/dialogs.rs
                label { class: "flex items-center gap-2",
                    input {
                        r#type: "checkbox",
                        "data-testid": "warn-on-leave",
                        checked: warn_on_leave(),
                        onchange: move |e| {
                            let on = e.checked();
                            warn_on_leave.set(on);
                            if on {
                                let closure = Closure::<dyn Fn(web_sys::BeforeUnloadEvent)>::new(|event: web_sys::BeforeUnloadEvent| {
                                    event.prevent_default();
                                    event.set_return_value("There are unsaved changes.");
                                });
                                web::window().set_onbeforeunload(Some(closure.as_ref().unchecked_ref()));
                                *handler.borrow_mut() = Some(closure);
                            } else {
                                web::window().set_onbeforeunload(None);
                                handler.borrow_mut().take();
                            }
                            note(log, format!("Warn before leaving: {on}"));
                        },
                    }
                    "Warn before leaving the page"
                }
```

**Watch for.**
- Dropping a `Closure` that the window still calls leaves it calling freed
  code: clear `onbeforeunload` before dropping the closure, as the
  `use_drop` does.
- Browsers show their own text; the return value only switches the dialog
  on.
- PlayTest accepts `beforeunload` when no handler is attached, so a page can
  always be left in a test; `CloseAsync(new() { RunBeforeUnload = true })`
  raises it.

**See also.** "Test a warning before leaving the page" in
BLUEPRINTS-PlayTest-DialogsFilesAndPopups.md.

### Open another page in a new tab with a link or window.open

**When you want this.** "Open in a new tab" from a link or from code.

**The shape.** An `a` with `target: "_blank"`; or
`window.open_with_url_and_target(url, "_blank")`, whose `Ok(None)` means a
popup blocker refused it. The target page reads its query with
`opened_query_value` (see "Say on a page opened in a new tab who opened it"
in BLUEPRINTS-PlayTest-MakingPagesTestable.md for the whole target page).

**Code.**

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/popups.rs
                div { class: "flex flex-wrap items-center gap-4",
                    a {
                        href: "/popup-target?from=link",
                        target: "_blank",
                        class: "text-sky-800 underline dark:text-sky-300",
                        "data-testid": "popup-link",
                        onclick: move |_| note(log, "Popup link followed"),
                        "Open the target in a new tab"
                    }
                    button {
                        class: BUTTON,
                        "data-testid": "popup-button",
                        onclick: move |_| {
                            let opened = web::window().open_with_url_and_target("/popup-target?from=window-open", "_blank");
                            note(log, match opened {
                                Ok(Some(_)) => "window.open: opened",
                                Ok(None) => "window.open: blocked",
                                Err(_) => "window.open: failed",
                            });
                        },
                        "Open with window.open"
                    }
                }
```

**See also.** "Keep the query string a page was opened with" in
BLUEPRINTS-ApplicationStructure.md; "Follow a popup or a new tab" in
BLUEPRINTS-PlayTest-DialogsFilesAndPopups.md.

## Files and the clipboard

### Open a file chooser from code

**When you want this.** A styled "Choose a file" button instead of the
browser's file input.

**The shape.** A hidden `input r#type: "file"` (class `hidden`, still named
with `aria-label`) does the work; the button finds it by id through web-sys
and calls `click()` on it.

**Code.**

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/files.rs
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
```

**Watch for.**
- The browser opens the chooser only from a user action (the button's
  click handler), not from a timer.
- A browser test sets files on the hidden input directly or answers the
  chooser event (PlayTest AGENT-README "FILES AND DOWNLOADS").

**See also.** "Choose files and upload them as base64 inside a JSON body" in
BLUEPRINTS-BackendAndBuild.md for `choose`; "Answer a file chooser the page
opens" in BLUEPRINTS-PlayTest-DialogsFilesAndPopups.md.

### Write and read the clipboard from Rust

**When you want this.** A Copy button, or reading what the user copied.

**The shape.** `window.navigator().clipboard()` returns the asynchronous
clipboard; `write_text` and `read_text` return promises awaited with
`wasm_bindgen_futures::JsFuture` inside a spawned task. A failure (no
permission) is shown with `web::js_text`.

**Code.**

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/clipboard.rs
            Section { title: "The asynchronous clipboard", id: "async-clipboard",
                label { class: "flex items-center gap-2",
                    "Text to copy"
                    input { class: INPUT, "data-testid": "copy-text", value: "{text}", oninput: move |e| text.set(e.value()) }
                }
                div { class: "flex gap-2",
                    button {
                        class: BUTTON,
                        "data-testid": "copy-button",
                        onclick: move |_| {
                            let value = text();
                            spawn(async move {
                                let clipboard = web::window().navigator().clipboard();
                                match JsFuture::from(clipboard.write_text(&value)).await {
                                    Ok(_) => note(log, format!("Copied: {value}")),
                                    Err(error) => note(log, format!("Copy failed: {}", web::js_text(&error))),
                                }
                            });
                        },
                        "Copy"
                    }
                    button {
                        class: BUTTON,
                        "data-testid": "paste-button",
                        onclick: move |_| {
                            spawn(async move {
                                let clipboard = web::window().navigator().clipboard();
                                match JsFuture::from(clipboard.read_text()).await {
                                    Ok(value) => {
                                        let value = value.as_string().unwrap_or_default();
                                        note(log, format!("Pasted: {value}"));
                                        pasted.set(value);
                                    }
                                    Err(error) => note(log, format!("Paste failed: {}", web::js_text(&error))),
                                }
                            });
                        },
                        "Paste"
                    }
                }
                p { class: READOUT, "data-testid": "pasted-text", "Pasted: {pasted}" }
```

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/web.rs
/// A JavaScript value's text, for a message (an Error's message, or the value as text).
pub fn js_text(value: &JsValue) -> String {
    if let Some(error) = value.dyn_ref::<js_sys::Error>() {
        return String::from(error.message());
    }
    value.as_string().unwrap_or_else(|| format!("{value:?}"))
}
```

**Watch for.**
- Reading needs permission; a browser test grants "clipboard-read" and
  "clipboard-write" on its context first (Chrome and Edge need them).
- A browser has one clipboard for all its contexts: clipboard tests must
  not run in parallel on one browser.

**See also.** "Use the clipboard from a test" in
BLUEPRINTS-PlayTest-DialogsFilesAndPopups.md.

### Notice copy, cut and paste in a field

**When you want this.** Reacting to the keyboard's copy, cut and paste
(analytics, a paste that should be cleaned up).

**The shape.** Dioxus `oncopy`, `oncut` and `onpaste` handlers on the
fields; the pasted text arrives through the field's `oninput` as usual.

**Code.**

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/clipboard.rs
            Section { title: "Keyboard copy and paste", id: "keyboard-clipboard",
                label { class: "flex items-center gap-2",
                    "Source field"
                    input {
                        class: INPUT,
                        "data-testid": "source-field",
                        value: "Copy me with the keyboard",
                        oncopy: move |_| note(log, "copy event"),
                        oncut: move |_| note(log, "cut event"),
                    }
                }
                label { class: "flex items-center gap-2",
                    "Scratch field"
                    textarea {
                        class: INPUT,
                        rows: "2",
                        "data-testid": "scratch-field",
                        onpaste: move |_| note(log, "paste event"),
                        oninput: move |e| note(log, format!("input scratch={}", e.value())),
                    }
                }
```

**See also.** "Write and read the clipboard from Rust" for the Copy and Paste
buttons.

## Storage in the browser

### Keep a preference in localStorage

**When you want this.** A small choice that should survive a reload in the
same browser, with no backend.

**The shape.** `window.local_storage()` returns `Result<Option<Storage>>`;
the page reads the key once to seed a signal (`use_signal(read_preference)`),
writes it with `set_item` when a radio changes, and removes it with
`remove_item`.

**Code.**

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/state.rs
/// The localStorage key of the preference.
pub const PREFERENCE_KEY: &str = "gallery.preference";
```

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/state.rs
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
```

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/state.rs
/// The preference saved in localStorage ("" when none).
fn read_preference() -> String {
    web::window()
        .local_storage()
        .ok()
        .flatten()
        .and_then(|s| s.get_item(PREFERENCE_KEY).ok().flatten())
        .unwrap_or_default()
}
```

**Watch for.**
- Storage can be unavailable (private modes, policies); `.ok().flatten()`
  turns every failure into "no preference".
- Name keys with an application prefix (`gallery.preference`).

**See also.** "Group radio buttons in a fieldset with a legend" for the radio
group; "Check that a preference survives a reload" in
BLUEPRINTS-PlayTest-StateAndEnvironment.md for the test side.

### Set and read a cookie from the page

**When you want this.** A cookie the page itself sets (not the HttpOnly
session cookie, which it can never see).

**The shape.** `document.dyn_ref::<web_sys::HtmlDocument>()` gives
`set_cookie` and `cookie`; the page sets `name=yes; path=/; SameSite=Lax`
and lists only the NAMES of the cookies it can see.

**Code.**

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/state.rs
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
```

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/state.rs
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
```

**Watch for.**
- Needs the web-sys feature `HtmlDocument`.
- Show names, not values, when a cookie may hold anything sensitive.

**See also.** "Configure cookie authentication to answer 401 instead of
redirecting" in BLUEPRINTS-BackendAndBuild.md for the session cookie the page
cannot see; "Read, add and clear cookies" in
BLUEPRINTS-PlayTest-StateAndEnvironment.md.

## The browser's environment

### Read the viewport, orientation and colour scheme, and follow their changes

**When you want this.** A page that adapts in code (not only in CSS) to the
window's size, orientation and the user's light or dark preference.

**The shape.** `read()` takes everything at once into a `Seen` value:
`inner_width` / `inner_height`, and `match_media` for
`(orientation: portrait)` and `(prefers-color-scheme: dark)`. A hook adds a
`resize` listener on the window and a `change` listener on the dark-scheme
media query; both run `read()` again inside the runtime through `InApp`.
The listeners and their closures are kept in a list and removed in
`use_drop`.

**Code.**

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/environment.rs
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
```

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/environment.rs
/// Reads everything but the permissions.
fn read() -> Seen {
    let window = web::window();
    let width = window.inner_width().ok().and_then(|v| v.as_f64()).unwrap_or(0.0) as i32;
    let height = window.inner_height().ok().and_then(|v| v.as_f64()).unwrap_or(0.0) as i32;
    let matches = |query: &str| window.match_media(query).ok().flatten().map(|q| q.matches()).unwrap_or(false);
    let orientation = if matches("(orientation: portrait)") { "portrait" } else { "landscape" };
    let scheme = if matches("(prefers-color-scheme: dark)") { "dark" } else { "light" };
```

**Watch for.**
- Remove what you add: the page keeps `(target, event name, closure)`
  triples so `use_drop` can call `remove_event_listener_with_callback` with
  the same closure.
- A browser test changes these from outside (viewport size, emulated colour
  scheme) and asserts the read-outs.

**See also.** "Follow the visitor's light or dark setting with dark: variants"
in BLUEPRINTS-ApplicationStructure.md when CSS alone is enough; "Check the fixed
viewport, scale and colour scheme" in
BLUEPRINTS-PlayTest-StateAndEnvironment.md.

### Read the language and time zone, and format an instant in them

**When you want this.** Showing dates and times the way the user's browser
is set up, with no date library.

**The shape.** `navigator.language()` and `languages()`; the time zone from
`Intl.DateTimeFormat().resolvedOptions().timeZone` through js-sys and
`Reflect::get`; a fixed instant formatted with
`Date::to_locale_string(&language, &options)` where the options object sets
`dateStyle` and `timeStyle`.

**Code.**

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/environment.rs
/// The fixed instant the page formats: 2026-03-15 12:00:00 UTC, in milliseconds since 1970.
pub const FIXED_INSTANT_MS: f64 = 1_773_576_000_000.0;
```

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/environment.rs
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
```

**Watch for.**
- A fixed instant (not "now") is what makes the formatted text assertable:
  a test that sets the context's locale and time zone can expect exact
  words (`"15. März 2026"`, `"13:00:00"` in Europe/Berlin).

**See also.** "Give a context its own language, time zone and permissions" in
BLUEPRINTS-PlayTest-StateAndEnvironment.md.

### Query the state of a browser permission

**When you want this.** Deciding whether to show a "allow location" prompt,
or explaining why a feature is off.

**The shape.** `navigator.permissions()` then `query(descriptor)` with a
js-sys object `{ name }`; await the promise, cast to `PermissionStatus` and
map `state()` to text. Every failure becomes "unsupported" (a browser that
does not know the permission name rejects the query).

**Code.**

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/environment.rs
/// The permissions whose state the page reads.
const PERMISSIONS: [&str; 4] = ["geolocation", "notifications", "clipboard-read", "camera"];
```

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/environment.rs
    use_hook(move || {
        spawn(async move {
            let mut states = Vec::new();
            for name in PERMISSIONS {
                states.push((name.to_string(), permission_state(name).await));
            }
            permissions.set(states);
        });
    });
```

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/environment.rs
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
```

**Watch for.**
- Needs the web-sys features `Permissions`, `PermissionStatus`,
  `PermissionState`.

**See also.** "Give a context its own language, time zone and permissions" in
BLUEPRINTS-PlayTest-StateAndEnvironment.md, which grants them.

## Browser callbacks, sockets and errors

### Run a browser callback inside the application's Dioxus runtime

**When you want this.** A callback Dioxus does not run itself (a
WebSocket's message, a media query's change, an audio context's state
change, a plain DOM listener) has to write signals.

**The shape.** `InApp::capture()` while rendering (in a hook) keeps a weak
reference to the current `Runtime`; `app.run(|| ...)` later runs the
closure in the root scope, and does nothing once the application is gone.

**Code.**

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/web.rs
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
```

Used from a shadow-root button's click listener:

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/locators.rs
    let app = web::InApp::capture();
    let handler = Closure::<dyn Fn()>::new(move || app.run(|| note(log, "Clicked: Shadow button")));
    let _ = button.add_event_listener_with_callback("click", handler.as_ref().unchecked_ref());
    // The button lives as long as the page; so does its handler.
    handler.forget();
```

**Watch for.**
- Capture in a hook or event handler, where a runtime is current; not in a
  browser callback.
- `handler.forget()` leaks the closure on purpose for an element that lives
  as long as the page; anything shorter-lived keeps its closure and removes
  the listener.

**See also.** The platform's SignalR client runs its hub handlers inside the
runtime in the same way (CodeBrix.WebPlatform AGENT-README).

### Open a raw WebSocket from Rust and keep its handlers alive

**When you want this.** A plain WebSocket (not a SignalR hub): a device
feed, an echo, a protocol of your own.

**The shape.** `web_sys::WebSocket::new` on the page's origin with the
scheme changed to `ws`. The three handlers are `Closure`s that run their
signal writes inside the Dioxus runtime through `InApp`. The socket and its
closures are kept together in one struct in an `Rc<RefCell<...>>` from
`use_hook`; closing takes the handlers off the socket, closes it and drops
the closures, and `use_drop` does that when the page goes.

**Code.**

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/network.rs
/// The open WebSocket and the handlers it calls (kept together: dropping the handlers while the socket lives would
/// leave it calling freed code).
#[derive(Default)]
struct Socket {
    socket: Option<web_sys::WebSocket>,
    handlers: Vec<Closure<dyn Fn(web_sys::Event)>>,
}
```

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/network.rs
    let socket = use_hook(|| Rc::new(RefCell::new(Socket::default())));
    {
        let socket = socket.clone();
        use_drop(move || close_socket(&socket));
    }
```

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/network.rs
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
```

**Watch for.**
- Dropping the closures while the socket can still call them leaves it
  calling freed code; keep them with the socket.
- `replacen("http", "ws", 1)` turns `https` into `wss` as well.
- No client is generated for a raw WebSocket; the backend action is
  `[WireIgnore]` (see "Serve a raw WebSocket from the backend with an Origin
  check" in BLUEPRINTS-BackendAndBuild.md).

**See also.** "Run a browser callback inside the application's Dioxus runtime"
for `InApp`; "Observe WebSocket frames" in
BLUEPRINTS-PlayTest-NetworkAndRealTime.md.

### Write to the browser console at each level

**When you want this.** Diagnostics a developer (or a browser test, which
captures console messages with their level) can read.

**The shape.** Small wrappers over `web_sys::console::log_1`, `info_1`,
`warn_1` and `error_1` in `web.rs`; buttons call them.

**Code.**

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/web.rs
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
```

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/network.rs
            Section { title: "Console and errors", id: "console-section",
                div { class: "flex flex-wrap gap-2",
                    button { class: BUTTON, "data-testid": "console-log", onclick: move |_| { web::console_log("Gallery log line"); note(log, "console.log written"); }, "Log to console" }
                    button { class: BUTTON, "data-testid": "console-info", onclick: move |_| { web::console_info("Gallery info line"); note(log, "console.info written"); }, "Info to console" }
                    button { class: BUTTON, "data-testid": "console-warn", onclick: move |_| { web::console_warn("Gallery warning line"); note(log, "console.warn written"); }, "Warning to console" }
                    button { class: BUTTON, "data-testid": "console-error", onclick: move |_| { web::console_error("Gallery error line"); note(log, "console.error written"); }, "Error to console" }
```

**Watch for.**
- Needs the web-sys feature `console`.

**See also.** "Watch console messages and uncaught page errors" in
BLUEPRINTS-PlayTest-NetworkAndRealTime.md.

### Send a panic's message to the console

**When you want this.** A release build compiled with `panic = "abort"`
shows only "RuntimeError: unreachable" when it panics. A panic hook that
writes the message first makes the real reason visible in the console (and
in a browser test's captured console).

**The shape.** `std::panic::set_hook` as the first line of `main`, writing
"panicked: ..." through `web::console_error`; the release profile keeps
`panic = "abort"` and explains what the browser then reports.

**Code.**

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/main.rs
fn main() {
    // A panic's message goes to the console as an error line, where a developer (or a test) can read it.
    std::panic::set_hook(Box::new(|info| web::console_error(&format!("panicked: {info}"))));
    // The router replaces the address with the route's own form, which drops a query string: keep it first.
    codebrix_webplatform::browser::capture_opened_query();
    dioxus::launch(App);
}
```

```toml
# From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/Cargo.toml
[profile.release]
opt-level = "z"
lto = true
codegen-units = 1
# A panic ends the WebAssembly: the panic hook (main.rs) writes "panicked: ..." to the console as an error, then the
# browser reports WebAssembly's "RuntimeError: unreachable" as an uncaught error.
panic = "abort"
# No `strip`: wasm-bindgen needs the custom sections the linker writes; wasm-opt shrinks the file afterwards.
```

**See also.** "Set the frontend's release profile and leave strip out" in
BLUEPRINTS-BackendAndBuild.md.

### Throw an uncaught error without stopping the application

**When you want this.** To check how errors are reported (a browser test
listens for page errors), without the error tearing down Dioxus's event
handling.

**The shape.** The handler schedules a zero-delay browser timer whose
callback (`Closure::once_into_js`) throws a `js_sys::Error` with
`wasm_bindgen::throw_val`. The throw happens outside Dioxus's handler, so
the page keeps working.

**Code.**

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/network.rs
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
```

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/network.rs
                    button {
                        class: BUTTON,
                        "data-testid": "throw-error",
                        onclick: move |_| {
                            note(log, "Uncaught error scheduled");
                            throw_uncaught();
                        },
                        "Throw an uncaught error"
                    }
```

**See also.** "Watch console messages and uncaught page errors" in
BLUEPRINTS-PlayTest-NetworkAndRealTime.md.

## Canvas, sound and shadow DOM

### Draw on a 2D canvas from Rust

**When you want this.** A simple picture, chart or preview with no
graphics library.

**The shape.** A `canvas` with fixed `width` and `height`, `role: "img"` and
an `aria-label`; `onmounted` calls `draw_2d`, which gets the
`CanvasRenderingContext2d` through web-sys and fills rectangles and an arc.

**Code.**

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/canvas.rs
            Section { title: "2D canvas", id: "canvas-2d-section",
                canvas {
                    id: CANVAS_2D_ID,
                    width: "320",
                    height: "180",
                    role: "img",
                    "aria-label": "The gallery picture drawn on a 2D canvas",
                    "data-testid": "canvas-2d",
                    class: "rounded ring-1 ring-slate-300",
                    onmounted: move |_| draw_2d(),
                }
                p { class: READOUT, "data-testid": "canvas-2d-state", "2D canvas drawn from Rust through web-sys." }
            }
```

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/canvas.rs
/// Draws the picture on the 2D canvas.
fn draw_2d() {
    let Some(canvas) = web::element::<web_sys::HtmlCanvasElement>(CANVAS_2D_ID) else {
        return;
    };
    let Some(context) = canvas.get_context("2d").ok().flatten().and_then(|c| c.dyn_into::<web_sys::CanvasRenderingContext2d>().ok()) else {
        return;
    };
    context.set_fill_style_str("#1e3a8a");
    context.fill_rect(0.0, 0.0, 320.0, 180.0);
    context.set_fill_style_str("#ef4444");
    context.fill_rect(20.0, 20.0, 80.0, 80.0);
    context.set_fill_style_str("#22c55e");
    context.begin_path();
    let _ = context.arc(200.0, 90.0, 50.0, 0.0, std::f64::consts::TAU);
    context.fill();
    context.set_fill_style_str("#facc15");
    context.fill_rect(20.0, 140.0, 280.0, 20.0);
    let _ = canvas.set_attribute("data-state", "ready");
}
```

**Watch for.**
- Draw from `onmounted`, when the element exists.
- `set_fill_style_str` takes a CSS colour string.
- `data-state` "ready" on the canvas tells a test the picture is drawn.

**See also.** "Draw a still WebGPU picture with a fallback where WebGPU is
missing" for the same picture drawn with WebGPU; "Test a canvas page through the
state it publishes" in BLUEPRINTS-PlayTest-CanvasAudioAndEvidence.md.

### Draw a still WebGPU picture with a fallback where WebGPU is missing

**Also seen in.** CodeBrix.WebPlatform.WebGpu GraphicsDemo

**When you want this.** A page that uses the CodeBrix.WebPlatform.WebGpu
canvas host and the graphics library's `SpriteBatch` for shapes, and still
works (with a message) in a browser without WebGPU.

**The shape.** `WebGpuBoundary { fallback, child }` around a component that
calls `codebrix_webgpu::use_gpu()`, builds `CanvasLayers::single` of a
`RendererHandle` for its own `CanvasRenderer`, and renders `WebGpuCanvas`
with a clear colour, an id, a label and `interactive: false`. The renderer
makes its `SpriteBatch` in `prepare` and, in `render`, begins a graphics
frame and pass, scales by the pixel ratio and fills shapes. Colours are
given as linear values converted from 8-bit sRGB.

**Code.**

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/canvas.rs
use codebrix_webgpu::glam::{Affine2, Vec2};
use codebrix_webgpu::{wgpu, CanvasFrame, CanvasLayers, CanvasRenderer, CanvasTarget, GpuContext, GpuUnavailable, RendererHandle, WebGpuBoundary, WebGpuCanvas};
use codebrix_webgpu_graphics::{BlendPreset, Color4, GraphicsContext, RectangleF, SpriteBatch, SpriteBatchBeginOptions};
use dioxus::prelude::*;
use wasm_bindgen::JsCast;

use crate::ui::{Page, Section, READOUT};
use crate::web;

/// The WebGPU canvas element's id.
pub const WEBGPU_CANVAS_ID: &str = "webgpu-canvas";

/// The 2D canvas element's id.
pub const CANVAS_2D_ID: &str = "canvas-2d";
```

The page puts the canvas component inside the boundary, with a fallback
that says why WebGPU is missing (`reason.advice()`):

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/canvas.rs
            Section { title: "WebGPU", id: "webgpu-section",
                WebGpuBoundary {
                    fallback: |reason: GpuUnavailable| rsx! {
                        div {
                            role: "status",
                            "data-testid": "webgpu-fallback",
                            "data-state": "unavailable",
                            class: "rounded bg-amber-100 p-3 text-sm text-amber-900 dark:bg-amber-950 dark:text-amber-200",
                            "WebGPU is not available in this browser ({reason.advice()}), so the WebGPU picture is not drawn."
                        }
                    },
                    ShapesCanvas {}
                }
            }
```

The component inside the boundary asks for the GPU context and hands the
canvas host its layer; the layer makes its `SpriteBatch` in `prepare` and
draws in `render`:

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/canvas.rs
/// The WebGPU canvas (only made where WebGPU works).
#[component]
fn ShapesCanvas() -> Element {
    let gpu = codebrix_webgpu::use_gpu();
    let layers = use_hook(|| CanvasLayers::single(RendererHandle::new(Shapes::new(&gpu))));
    let adapter = adapter_name(&gpu);
    rsx! {
        p { class: READOUT, "data-testid": "webgpu-adapter", "WebGPU adapter: {adapter}" }
        WebGpuCanvas {
            context: gpu.clone(),
            layers,
            clear_color: wgpu::Color { r: srgb(0x1e), g: srgb(0x3a), b: srgb(0x8a), a: 1.0 },
            id: WEBGPU_CANVAS_ID,
            label: "The gallery picture drawn with WebGPU: a red square, a green circle and a yellow bar on dark blue.",
            class: "h-[180px] w-[320px] rounded",
            interactive: false,
        }
    }
}

/// The layer that draws the picture and publishes the canvas's state on its element.
struct Shapes {
    graphics: GraphicsContext,
    batch: Option<SpriteBatch>,
    frames: u64,
    adapter: String,
}

impl Shapes {
    fn new(gpu: &GpuContext) -> Shapes {
        Shapes { graphics: GraphicsContext::wrap_gpu_context(gpu), batch: None, frames: 0, adapter: adapter_name(gpu) }
    }
}

impl CanvasRenderer for Shapes {
    fn prepare(&mut self, _context: &GpuContext, _target: &CanvasTarget) {
        match SpriteBatch::new(&self.graphics) {
            Ok(batch) => self.batch = Some(batch),
            Err(error) => web::console_error(&format!("canvas: {error}")),
        }
    }

    fn render(&mut self, frame: &mut CanvasFrame<'_>) {
        let ratio = frame.info.pixel_ratio as f32;
        let (width, height) = (frame.info.width, frame.info.height);
        let graphics = self.graphics.clone();
        if let Some(batch) = self.batch.as_mut() {
            let mut graphics_frame = graphics.begin_canvas_frame(frame, None);
            match graphics_frame.begin_render_pass(None, None) {
                Ok(mut pass) => {
                    let options = SpriteBatchBeginOptions { transform: Affine2::from_scale(Vec2::splat(ratio)), blend: BlendPreset::AlphaBlend };
                    if batch.begin(&pass, options).is_ok() {
                        batch.fill_rectangle(RectangleF::new(20.0, 20.0, 80.0, 80.0), colour(0xef, 0x44, 0x44));
                        batch.fill_circle(Vec2::new(200.0, 90.0), 50.0, colour(0x22, 0xc5, 0x5e), 0);
                        batch.fill_rectangle(RectangleF::new(20.0, 140.0, 280.0, 20.0), colour(0xfa, 0xcc, 0x15));
                        let _ = batch.end(&mut pass);
                    }
                }
                Err(error) => web::console_error(&format!("canvas: {error}")),
            };
        }
        for error in graphics.take_errors() {
            web::console_error(&format!("canvas: {error}"));
        }
```

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/canvas.rs
/// The GPU adapter as the browser describes it: its name, or - where the browser gives none - its backend and kind.
fn adapter_name(gpu: &GpuContext) -> String {
    let info = gpu.adapter_info();
    if info.name.is_empty() {
        format!("{:?} {:?}", info.backend, info.device_type)
    } else {
        info.name
    }
}

/// A colour from 8-bit sRGB components, as the linear colour the graphics library takes.
fn colour(r: u8, g: u8, b: u8) -> Color4 {
    Color4::new(srgb(r) as f32, srgb(g) as f32, srgb(b) as f32, 1.0)
}

/// One 8-bit sRGB component as a linear value.
fn srgb(value: u8) -> f64 {
    let c = value as f64 / 255.0;
    if c <= 0.04045 {
        c / 12.92
    } else {
        ((c + 0.055) / 1.055).powf(2.4)
    }
}
```

The build program registers the graphics crate bundles before anything is
materialized (see "Let the build program register crate bundles and offer
check, generate, build, run and serve" in BLUEPRINTS-BackendAndBuild.md),
and the frontend names the crates:

```toml
# Adapted from CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/Cargo.toml
# The canvas page only: the WebGPU context and canvas host (the CodeBrix.WebPlatform.WebGpu package's crate bundle)
# and the graphics library's SpriteBatch of shapes (the CodeBrix.WebPlatform.WebGpu.Graphics package's bundle).
codebrix-webgpu = "..."
codebrix-webgpu-graphics = "..."
```

**Watch for.**
- Errors go to the console (`graphics.take_errors()` after each frame), not
  to a panic.
- Transform the batch by the pixel ratio so the picture is drawn in CSS
  pixels on any display.
- The crate version lines in `Cargo.toml` are the source of truth for the
  bundles' versions; the build program's project file pins the packages.
- The fallback has a role, a test id and a `data-state` of its own, so a
  browser without WebGPU still shows (and a test still finds) something.

**See also.** "Publish a canvas's state as attributes on the canvas element" in
BLUEPRINTS-PlayTest-MakingPagesTestable.md for the rest of `render`, and
"Require a WebGPU adapter, or test the fallback" in
BLUEPRINTS-PlayTest-CanvasAudioAndEvidence.md for the tests;
CodeBrix.WebPlatform.WebGpu AGENT-README.txt.

### Play a tone with plain Web Audio and close it when the page goes

**Also seen in.** CodeBrix.WebPlatform.Audio AudioDemo (the audio add-in instead of plain Web Audio)

**When you want this.** A beep or tone with the browser's own Web Audio,
no audio library.

**The shape.** A `Tone` struct in an `Rc<RefCell<...>>` holds the
`AudioContext` (made at the first play), the current `OscillatorNode` and
the `statechange` closure. `play` makes the context once (with the state
handler), resumes it, stops any old oscillator, and connects a new sine
oscillator through a quiet `GainNode` to the destination. `use_drop` stops
the oscillator, removes the handler and closes the context.

**Code.**

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/audio.rs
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
```

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/audio.rs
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
```

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/audio.rs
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
```

**Watch for.**
- An oscillator plays once: stop it and make a new one for the next play.
- `resume()` is needed where the browser starts the context suspended.
- Needs the web-sys features `AudioContext`, `AudioContextState`,
  `OscillatorNode`, `OscillatorType`, `GainNode`, `AudioParam`,
  `AudioDestinationNode`, `AudioNode`, `AudioScheduledSourceNode`,
  `BaseAudioContext`.

**See also.** "Show the state of a browser audio context as text" in
BLUEPRINTS-PlayTest-MakingPagesTestable.md and "Test a page that plays sound" in
BLUEPRINTS-PlayTest-CanvasAudioAndEvidence.md; "Keep the query string a page was
opened with" in BLUEPRINTS-ApplicationStructure.md for the page's `?autostart`.

### Make an open shadow root from Rust

**When you want this.** Encapsulated markup (a widget whose styles and ids
do not leak), made without script.

**The shape.** A host `div` whose `onmounted` calls `attach_shadow`: it finds
the host, skips it when it already has a root, attaches an open shadow root
with `ShadowRootInit::new(ShadowRootMode::Open)`, creates the children with
`document.create_element`, and adds a click listener that writes to the log
through `InApp`.

**Code.**

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/locators.rs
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
```

**Watch for.**
- Only an OPEN root lets a browser test's locators reach inside: the
  GetBy... locators find elements there, and a CSS selector is matched in
  the document and inside each open shadow root, though one selector cannot
  span the boundary between them.
- Test ids set with `set_attribute` inside the root work like any other.

**See also.** "Reach into an open shadow root" in
BLUEPRINTS-PlayTest-LocatorsAndActions.md.
