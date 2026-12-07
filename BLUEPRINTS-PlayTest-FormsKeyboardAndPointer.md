# CodeBrix.WebPlatform.PlayTest Blueprints: PlayTest forms, keyboard and pointer

These recipes cover input that goes beyond a click: filling and clearing text,
email, password, number and multi-line fields; checkboxes including the
indeterminate state; radio groups; single and multiple select lists; sliders,
dates, times, colours and editable text; submitting a whole form and checking
both the page's answer and what the backend stored; a required field's error
message and a Reset button. The keyboard recipes type text character by
character, send chords that follow the platform, insert text with no key
events and hold keys down the way a game player does; the pointer recipes
press, release, click and move the mouse at exact positions, turn the wheel,
drag and drop with HTML5 drag and drop, and drag a slider the page draws
itself.

Reach for this file when a test fills in a form, when a page reacts to
individual keys rather than to a final value, or when a canvas, a game or a
custom control needs pointer input at a known position.

This file is one of the CodeBrix.WebPlatform.PlayTest blueprints. The [index](BLUEPRINTS-Index.md)
lists every recipe across all of the blueprint files and explains the
conventions the code blocks follow.

## Recipes in this file

- [Fill and clear text fields](#fill-and-clear-text-fields)
- [Check, uncheck and read checkboxes, including the indeterminate state](#check-uncheck-and-read-checkboxes-including-the-indeterminate-state)
- [Choose a radio button in a group](#choose-a-radio-button-in-a-group)
- [Choose options in single and multiple select lists](#choose-options-in-single-and-multiple-select-lists)
- [Set sliders, dates, times, colours and editable text](#set-sliders-dates-times-colours-and-editable-text)
- [Submit a form and check what the backend received](#submit-a-form-and-check-what-the-backend-received)
- [Check a required field's error message](#check-a-required-fields-error-message)
- [Reset a form](#reset-a-form)
- [Type keys, chords and text into a field](#type-keys-chords-and-text-into-a-field)
- [Send key chords and hold keys like a game player](#send-key-chords-and-hold-keys-like-a-game-player)
- [Use the page's selector shortcuts](#use-the-pages-selector-shortcuts)
- [Press, release and click the mouse at exact positions](#press-release-and-click-the-mouse-at-exact-positions)
- [Move the mouse continuously and turn the wheel](#move-the-mouse-continuously-and-turn-the-wheel)
- [Drag and drop with HTML5 drag and drop](#drag-and-drop-with-html5-drag-and-drop)
- [Drag a slider with the pointer](#drag-a-slider-with-the-pointer)

## Related blueprints

- [BLUEPRINTS-PlayTest-LocatorsAndActions.md](BLUEPRINTS-PlayTest-LocatorsAndActions.md) - finding the fields and the basic click, hover and focus actions
- [BLUEPRINTS-PlayTest-SetupAndFixtures.md](BLUEPRINTS-PlayTest-SetupAndFixtures.md) - the fixture that reads what the backend received
- [BLUEPRINTS-PlayTest-MakingPagesTestable.md](BLUEPRINTS-PlayTest-MakingPagesTestable.md) - the event log, the pointer read-outs and the echoing backend these tests assert against
- [BLUEPRINTS-ControlsAndBrowserBehaviours.md](BLUEPRINTS-ControlsAndBrowserBehaviours.md) - how the gallery's form controls and input areas are built
- [BLUEPRINTS-NotYetCovered.md](BLUEPRINTS-NotYetCovered.md) - touch input and game-style input on a canvas, which no test here shows

---

## Form controls

### Fill and clear text fields

**When you want this.** Typing into text, email, password, number and
multi-line fields.

**The shape.** `FillAsync(text)` REPLACES a field's text: it focuses the field,
selects the old text with the platform's select-all chord as real keys, and
inserts the new text, so the page sees input events. `ClearAsync()` is
`FillAsync("")`. Assert with `ToHaveValueAsync` / `ToBeEmptyAsync`.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/FormTests.cs
    [Fact]
    public async Task FillAsync_types_into_text_email_password_number_and_multi_line_fields()
    {
        await Page.GotoAsync("/forms");

        await Page.GetByLabel("Full name").FillAsync("Ada Lovelace");
        await Page.GetByRole(AriaRole.Textbox, new() { Name = "Email" }).FillAsync("ada@example.org");
        await Page.GetByLabel("Password").FillAsync("difference-engine");
        await Page.GetByRole(AriaRole.Spinbutton, new() { Name = "Quantity" }).FillAsync("7");
        await Page.GetByLabel("Comments").FillAsync("First line\nSecond line");

        await Expect(Id("full-name")).ToHaveValueAsync("Ada Lovelace");
        await Expect(Id("email")).ToHaveValueAsync("ada@example.org");
        await Expect(Id("password")).ToHaveValueAsync("difference-engine");
        await Expect(Id("quantity")).ToHaveValueAsync("7");
        await Expect(Id("comments")).ToHaveValueAsync("First line\nSecond line");
        await Expect(Log).ToContainTextAsync("input fullName=Ada Lovelace");
        await Expect(Log).ToContainTextAsync("input password (17 characters)");
        await Expect(Id("full-name")).ToBeEditableAsync();
    }

    [Fact]
    public async Task ClearAsync_empties_a_field()
    {
        await Page.GotoAsync("/forms");
        var email = Page.GetByLabel("Email");
        await email.FillAsync("someone@example.org");

        await email.ClearAsync();

        await Expect(email).ToBeEmptyAsync();
        await Expect(email).ToHaveValueAsync("");
    }
```

**Watch for.**
- Number fields have role `spinbutton`, multi-line fields `textbox`.
- `FillAsync` on a date, time, month, week, local date-time, colour or range
  input sets the value directly ("Malformed value" when the input refuses it);
  checkboxes, radios, file and button inputs cannot be filled.
- The page's log shows the field received real input events; a page that logs
  keys sees the select-all chord too.

### Check, uncheck and read checkboxes, including the indeterminate state

**When you want this.** Checkboxes and toggles.

**The shape.** `CheckAsync`, `UncheckAsync` and `SetCheckedAsync(bool)` click
ONLY when needed and fail if the click did not change the state.
`ToBeCheckedAsync` (with `Checked = false` or `Indeterminate = true`), the role
option `Checked = true`, `IsCheckedAsync` and `ToHaveJSPropertyAsync("checked",
true)` read it.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/FormTests.cs
    [Fact]
    public async Task CheckAsync_UncheckAsync_and_SetCheckedAsync_change_a_checkbox()
    {
        await Page.GotoAsync("/forms");
        var subscribe = Page.GetByRole(AriaRole.Checkbox, new() { Name = "Subscribe to the newsletter" });
        await Expect(subscribe).Not.ToBeCheckedAsync();

        await subscribe.CheckAsync();
        await Expect(subscribe).ToBeCheckedAsync();
        await Expect(Page.GetByRole(AriaRole.Checkbox, new() { Name = "Subscribe to the newsletter", Checked = true })).ToBeVisibleAsync();
        (await subscribe.IsCheckedAsync()).Should().BeTrue();

        await subscribe.UncheckAsync();
        await Expect(subscribe).ToBeCheckedAsync(new() { Checked = false });

        await subscribe.SetCheckedAsync(true);
        await Expect(subscribe).ToHaveJSPropertyAsync("checked", true);
        await Expect(Log).ToContainTextAsync("change subscribe=true");
    }

    [Fact]
    public async Task A_checkbox_can_be_indeterminate()
    {
        await Page.GotoAsync("/forms");
        var terms = Page.GetByRole(AriaRole.Checkbox, new() { Name = "Accept the terms" });

        await Page.GetByRole(AriaRole.Button, new() { Name = "Make indeterminate" }).ClickAsync();

        await Expect(terms).ToBeCheckedAsync(new() { Indeterminate = true });
        await Expect(Id("terms-state")).ToHaveTextAsync("Terms: indeterminate");

        await terms.CheckAsync();
        await Expect(Id("terms-state")).ToHaveTextAsync("Terms: checked");
    }
```

**Watch for.**
- A label, or an element inside one, acts for its control: `GetByLabel("...")`
  can be checked directly.
- `ToHaveJSPropertyAsync` works on Firefox only for `value`, `checked` and
  `indeterminate`; any other property fails there with the capability message.

### Choose a radio button in a group

**When you want this.** One choice of several.

**The shape.** Find the group by role `group` and its name (a `fieldset` with a
`legend`), then the radio by role and name, or by label; `CheckAsync` it.
`GetByRole(AriaRole.Radio, new() { Checked = true })` finds the chosen one.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/FormTests.cs
    [Fact]
    public async Task Radio_buttons_of_a_group_check_one_at_a_time()
    {
        await Page.GotoAsync("/forms");
        var plan = Page.GetByRole(AriaRole.Group, new() { Name = "Plan" });

        await plan.GetByRole(AriaRole.Radio, new() { Name = "Standard" }).CheckAsync();
        await Expect(plan.GetByRole(AriaRole.Radio, new() { Checked = true })).ToHaveAccessibleNameAsync("Standard");

        await plan.GetByLabel("Premium").CheckAsync();
        await Expect(plan.GetByRole(AriaRole.Radio, new() { Name = "Premium" })).ToBeCheckedAsync();
        await Expect(plan.GetByRole(AriaRole.Radio, new() { Name = "Standard" })).Not.ToBeCheckedAsync();
        await Expect(plan.GetByRole(AriaRole.Radio)).ToHaveCountAsync(3);
    }
```

**Watch for.** `UncheckAsync` on a radio button fails ("Clicking the checkbox
did not change its state"): a radio is unchecked by checking another.

### Choose options in single and multiple select lists

**When you want this.** A drop-down (`combobox`) or a multiple list (`listbox`).

**The shape.** `SelectOptionAsync("x")` matches an option's value or label;
`SelectOptionValue { Value, Label, Index }` matches exactly; an array chooses
several options of a multiple list. The chosen values are returned.
`ToHaveValueAsync` / `ToHaveValuesAsync` assert them.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/FormTests.cs
    [Fact]
    public async Task SelectOptionAsync_chooses_by_value_and_by_label()
    {
        await Page.GotoAsync("/forms");
        var country = Page.GetByRole(AriaRole.Combobox, new() { Name = "Country" });
        await Expect(country).ToHaveValueAsync("no");

        var chosen = await country.SelectOptionAsync("se");
        chosen.Should().Equal("se");
        await Expect(country).ToHaveValueAsync("se");

        await country.SelectOptionAsync(new SelectOptionValue { Label = "Finland" });
        await Expect(country).ToHaveValueAsync("fi");
        await country.SelectOptionAsync(new SelectOptionValue { Index = 2 });
        await Expect(country).ToHaveValueAsync("dk");
        await country.SelectOptionAsync(new[] { new SelectOptionValue { Value = "fi" } });
        await Expect(country).ToHaveValueAsync("fi");
        await Expect(Log).ToContainTextAsync("change country=fi");
    }

    [Fact]
    public async Task SelectOptionAsync_chooses_several_options_of_a_multiple_list()
    {
        await Page.GotoAsync("/forms");
        var toppings = Page.GetByRole(AriaRole.Listbox, new() { Name = "Toppings" });

        var chosen = await toppings.SelectOptionAsync(new[] { "cheese", "olives" });

        chosen.Should().Equal("cheese", "olives");
        await Expect(toppings).ToHaveValuesAsync(new[] { "cheese", "olives" });
        await Expect(toppings).ToHaveValuesAsync(new[] { new Regex("^ch"), new Regex("^ol") });
        await Expect(Log).ToContainTextAsync("change toppings=cheese,olives");
    }
```

**Watch for.** `Index` counts from 0 in the list's order (the gallery's
countries are no, se, dk, fi, so `Index = 2` is "dk").

### Set sliders, dates, times, colours and editable text

**When you want this.** The inputs that are not typed into character by
character: a range slider, date, time and colour pickers, and a
`contenteditable` area.

**The shape.** `FillAsync` sets the value of range, date, time and colour inputs
directly (in the input's own value format) and of a `contenteditable` element
(role `textbox`). Keys move a slider: `PressAsync("ArrowRight")`.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/FormTests.cs
    [Fact]
    public async Task A_slider_is_set_by_FillAsync_and_moved_by_the_arrow_keys()
    {
        await Page.GotoAsync("/forms");
        var volume = Page.GetByRole(AriaRole.Slider, new() { Name = "Volume" });
        await Expect(volume).ToHaveValueAsync("50");

        await volume.FillAsync("75");
        await Expect(Id("volume-value")).ToHaveTextAsync("75");

        await volume.PressAsync("ArrowRight");
        await Expect(volume).ToHaveValueAsync("76");
        await Expect(Id("volume-value")).ToHaveTextAsync("76");
    }

    [Fact]
    public async Task FillAsync_sets_date_time_and_colour_inputs()
    {
        await Page.GotoAsync("/forms");

        await Page.GetByLabel("Date").FillAsync("2026-03-15");
        await Page.GetByLabel("Time").FillAsync("13:45");
        await Page.GetByLabel("Colour").FillAsync("#ff8800");

        await Expect(Id("date")).ToHaveValueAsync("2026-03-15");
        await Expect(Id("time")).ToHaveValueAsync("13:45");
        await Expect(Id("colour")).ToHaveValueAsync("#ff8800");
        await Expect(Log).ToContainTextAsync("input date=2026-03-15");
    }

    [Fact]
    public async Task FillAsync_writes_into_editable_text()
    {
        await Page.GotoAsync("/forms");
        var notes = Page.GetByRole(AriaRole.Textbox, new() { Name = "Editable notes" });
        await Expect(notes).ToBeEditableAsync();

        await notes.FillAsync("Notes for the engine");

        await Expect(notes).ToHaveTextAsync("Notes for the engine");
        await Expect(Id("editable-value")).ToHaveTextAsync("Editable: Notes for the engine");
    }
```

**Watch for.**
- Use each input's value format: `yyyy-MM-dd`, `HH:mm`, lower-case `#rrggbb`.
- A `contenteditable` area has no value: assert its text (`ToHaveTextAsync`).
- For a slider drawn by the page (not an `input type="range"`), drag it with the
  pointer (see "Drag a slider with the pointer").

## Whole forms

### Submit a form and check what the backend received

**When you want this.** An end-to-end check: the user fills a form, submits it,
the backend stores it and the page shows the answer.

**The shape.** Scope locators to the form (role `form`, its name from
`aria-label`), fill it, click Submit, assert the page's answer (retrying), then
assert the backend's state through the fixture (see "Read and reset the
backend's state directly through its services" in
BLUEPRINTS-PlayTest-SetupAndFixtures.md).

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/FormTests.cs
    [Fact]
    public async Task Submitting_the_form_posts_it_to_the_backend_and_shows_the_answer()
    {
        await Page.GotoAsync("/forms");
        var form = Page.GetByRole(AriaRole.Form, new() { Name = "Order form" });
        await form.GetByLabel("Full name").FillAsync("Ada Lovelace");
        await form.GetByLabel("Email").FillAsync("ada@example.org");
        await form.GetByLabel("Subscribe to the newsletter").CheckAsync();
        await form.GetByLabel("Basic").CheckAsync();
        await form.GetByLabel("Country").SelectOptionAsync("dk");
        await form.GetByLabel("Toppings").SelectOptionAsync(new[] { "ham" });

        await form.GetByRole(AriaRole.Button, new() { Name = "Submit" }).ClickAsync();

        await Expect(Id("form-result")).ToHaveTextAsync(
            "Received #1 from Ada Lovelace | colour=#336699; comments=; country=dk; date=; email=ada@example.org; fullName=Ada Lovelace; "
            + "plan=basic; quantity=1; subscribe=true; time=; toppings=ham; volume=50");
        var state = await BackendStateAsync();
        state.GetProperty("formPosts").GetArrayLength().Should().Be(1);
        state.GetProperty("formPosts")[0].GetProperty("fullName").GetString().Should().Be("Ada Lovelace");
    }
```

**Watch for.**
- The frontend posts through the generated client, so the request carries the
  backend's request marker header; a test that posts by hand must send it too.
- The page's answer echoes every field in a fixed order: one assertion checks
  the whole round trip.

**See also.** "Echo what the backend received so a test can compare it field
by field" in BLUEPRINTS-PlayTest-MakingPagesTestable.md (the backend's
answer); "Read and reset the backend's state directly through its services" in
BLUEPRINTS-PlayTest-SetupAndFixtures.md.

### Check a required field's error message

**When you want this.** Validation: submitting with a missing value must show a
message, mark the field invalid, and send nothing.

**The shape.** The page shows the message in an element with role `alert`, sets
`aria-invalid="true"` on the field, and points at the message with
`aria-errormessage` and `aria-describedby`. The test asserts each, and that the
backend got nothing.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/FormTests.cs
    [Fact]
    public async Task Submitting_without_a_name_shows_the_required_field_message()
    {
        await Page.GotoAsync("/forms");
        var fullName = Page.GetByLabel("Full name");

        await Page.GetByRole(AriaRole.Button, new() { Name = "Submit" }).ClickAsync();

        await Expect(Page.GetByRole(AriaRole.Alert)).ToHaveTextAsync("Enter your full name.");
        await Expect(fullName).ToHaveAttributeAsync("aria-invalid", "true");
        await Expect(fullName).ToHaveAccessibleErrorMessageAsync("Enter your full name.");
        await Expect(fullName).ToHaveAccessibleDescriptionAsync("Enter your full name.");
        await Expect(Id("form-result")).ToBeEmptyAsync();
        (await BackendStateAsync()).GetProperty("formPosts").GetArrayLength().Should().Be(0);
    }
```

The field and its message in the page:

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/forms.rs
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
```

**Watch for.**
- `ToHaveAccessibleErrorMessageAsync` reads the message the browser associates
  through `aria-errormessage` (and `aria-invalid`).
- `ToHaveAccessibleDescriptionAsync` fails on Firefox with the capability
  message; this test is one of the shared tests that fail there by design.
- The message element has a fixed height (`h-5`), so showing it never moves the
  controls below.

### Reset a form

**When you want this.** A Reset button must put every control back.

**The shape.** Change several controls, click Reset, assert each default value.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/FormTests.cs
    [Fact]
    public async Task Reset_puts_every_control_back()
    {
        await Page.GotoAsync("/forms");
        await Page.GetByLabel("Full name").FillAsync("Grace Hopper");
        await Page.GetByLabel("Quantity").FillAsync("12");
        await Page.GetByLabel("Country").SelectOptionAsync("se");
        await Page.GetByLabel("Volume").FillAsync("10");

        await Page.GetByRole(AriaRole.Button, new() { Name = "Reset" }).ClickAsync();

        await Expect(Page.GetByLabel("Full name")).ToBeEmptyAsync();
        await Expect(Page.GetByLabel("Quantity")).ToHaveValueAsync("1");
        await Expect(Page.GetByLabel("Country")).ToHaveValueAsync("no");
        await Expect(Page.GetByLabel("Volume")).ToHaveValueAsync("50");
        await Expect(Id("forms-status")).ToHaveTextAsync("reset");
    }
```

## The keyboard

### Type keys, chords and text into a field

**When you want this.** A field that reacts to individual keys (shortcuts,
autocomplete, key logging) rather than only to its final value.

**The shape.** `PressSequentiallyAsync("text")` types character by character
(with an optional `Delay`); `PressAsync("Shift+ArrowLeft")` sends one key or
chord to the element (focusing it first); `Page.Keyboard.TypeAsync` types into
whatever has the focus; `Page.Keyboard.InsertTextAsync` inserts text WITHOUT
key events.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/FormTests.cs
    [Fact]
    public async Task PressSequentiallyAsync_and_PressAsync_send_keys_with_their_chords()
    {
        await Page.GotoAsync("/forms");
        var field = Page.GetByLabel("Events field");

        await field.PressSequentiallyAsync("ab");
        await Expect(field).ToHaveValueAsync("ab");
        await Expect(Log).ToContainTextAsync("keydown: a (KeyA)");
        await Expect(Log).ToContainTextAsync("keyup: b (KeyB)");
        await Expect(Log).ToContainTextAsync("input: ab");

        await field.PressAsync("Shift+ArrowLeft");
        await Expect(Log).ToContainTextAsync("keydown: Shift+ArrowLeft (ArrowLeft)");

        await field.PressAsync("ControlOrMeta+a");
        await field.PressAsync("Backspace");
        await Expect(field).ToBeEmptyAsync();

        await field.PressSequentiallyAsync("xyz", new() { Delay = 20 });
        await Page.Keyboard.PressAsync("Tab");
        await Expect(Id("forms-status")).ToHaveTextAsync("change: xyz");
    }

    [Fact]
    public async Task InsertTextAsync_inserts_text_without_key_events()
    {
        await Page.GotoAsync("/forms");
        var field = Page.GetByLabel("Events field");
        await field.FocusAsync();

        await Page.Keyboard.InsertTextAsync("inserted");

        await Expect(field).ToHaveValueAsync("inserted");
        await Expect(Log).ToContainTextAsync("input: inserted");
        await Expect(Log).Not.ToContainTextAsync("keydown: i");
    }

    [Fact]
    public async Task Keyboard_TypeAsync_types_into_the_focused_field()
    {
        await Page.GotoAsync("/forms");
        await Page.GetByLabel("Events field").ClickAsync();

        await Page.Keyboard.TypeAsync("Hi!");

        await Expect(Page.GetByLabel("Events field")).ToHaveValueAsync("Hi!");
        await Expect(Log).ToContainTextAsync("keydown: ! (Digit1)");
    }
```

**Watch for.**
- `ControlOrMeta` is Meta on macOS and Control elsewhere: use it for shortcuts
  that follow the platform.
- Keys are named as `"a"`, `"KeyA"`, `"Enter"`, `"ArrowLeft"`, `"F5"`; chords
  as `"Control+Shift+a"`. The layout is US: `!` is Shift+Digit1.
- `change` fires when the field loses the focus (`Tab` above), not on each key.

### Send key chords and hold keys like a game player

**When you want this.** Keyboard input to an area that is not a text field: a
game, a canvas, a keyboard-driven widget. Some keys must be HELD (move while an
arrow is down) and some pressed together.

**The shape.** Focus the area, then `Page.Keyboard.PressAsync("Control+a")` for a
chord, `DownAsync` ... `UpAsync` to hold keys, and a second `DownAsync` of a
held key for a repeat. The page logs every key down and up with its code.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/KeyboardAndPointerTests.cs
[Collection(GalleryCollection.Name)]
public sealed class KeyboardAndPointerTests(GalleryFixture fixture) : ApplicationTests(fixture)
{
    private ILocator Status => Id("input-status");

    private ILocator Log => Id("input-log");

    [Fact]
    public async Task Keyboard_PressAsync_sends_a_chord_to_the_focused_area()
    {
        await Page.GotoAsync("/input");
        await Page.GetByRole(AriaRole.Group, new() { Name = "Key area" }).ClickAsync();

        await Page.Keyboard.PressAsync("Control+a");

        await Expect(Log).ToContainTextAsync("keydown: Control+a (KeyA)");
        await Expect(Status).ToHaveTextAsync("keyup: Control (ControlLeft)");
        await Expect(Id("key-held")).ToHaveTextAsync("Last chord down: none");
    }

    [Fact]
    public async Task Keyboard_DownAsync_holds_a_key_until_UpAsync()
    {
        await Page.GotoAsync("/input");
        await Page.GetByRole(AriaRole.Group, new() { Name = "Key area" }).FocusAsync();

        await Page.Keyboard.DownAsync("Shift");
        await Page.Keyboard.DownAsync("ArrowRight");
        await Expect(Id("key-held")).ToHaveTextAsync("Last chord down: Shift+ArrowRight");
        await Page.Keyboard.UpAsync("ArrowRight");
        await Page.Keyboard.UpAsync("Shift");

        await Expect(Log).ToContainTextAsync("keydown: Shift (ShiftLeft)");
        await Expect(Log).ToContainTextAsync("keydown: Shift+ArrowRight (ArrowRight)");
        await Expect(Status).ToHaveTextAsync("keyup: Shift (ShiftLeft)");
    }

    [Fact]
    public async Task Keyboard_DownAsync_on_a_held_key_repeats_it()
    {
        await Page.GotoAsync("/input");
        await Page.GetByRole(AriaRole.Group, new() { Name = "Key area" }).FocusAsync();

        await Page.Keyboard.DownAsync("w");
        await Page.Keyboard.DownAsync("w");
        await Page.Keyboard.UpAsync("w");

        await Expect(Id("input-log-entry")).ToHaveTextAsync(new[] { "keydown: w (KeyW)", "keydown: w (KeyW) repeat", "keyup: w (KeyW)" });
    }
```

**Watch for.**
- A held key is NOT repeated over time by the browser: a second `DownAsync` is
  reported as a repeat (`repeat = true`). To hold a key for a while, `DownAsync`,
  wait, `UpAsync`.
- With Shift held, name letter keys by CODE (`"KeyD"`) for the same result on
  every browser: Chrome and Edge report `"d"`, Firefox `"D"`.
- Keys still held when the context closes are released.
- No text is typed while a modifier other than Shift is held.

### Use the page's selector shortcuts

**When you want this.** Short scripts or code moved from older suites that act
on CSS selectors directly on the page.

**The shape.** `Page.FillAsync`, `CheckAsync`, `SelectOptionAsync`, `ClickAsync`,
`PressAsync`, `FocusAsync` and the reads (`InputValueAsync`, `IsCheckedAsync`,
`IsEditableAsync`, `IsVisibleAsync`, `TextContentAsync`, `GetAttributeAsync`)
take a CSS selector as their first argument.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/FormTests.cs
    [Fact]
    public async Task Page_selector_shortcuts_act_on_the_first_match_of_a_css_selector()
    {
        await Page.GotoAsync("/forms");

        await Page.FillAsync("[data-testid='full-name']", "Ada");
        await Page.CheckAsync("[data-testid='subscribe']");
        await Page.SelectOptionAsync("[data-testid='country']", "dk");
        await Page.ClickAsync("[data-testid='plan-premium']");
        await Page.PressAsync("[data-testid='events-field']", "z");
        await Page.FocusAsync("[data-testid='email']");

        (await Page.InputValueAsync("[data-testid='full-name']")).Should().Be("Ada");
        (await Page.IsCheckedAsync("[data-testid='subscribe']")).Should().BeTrue();
        (await Page.IsCheckedAsync("[data-testid='plan-premium']")).Should().BeTrue();
        (await Page.InputValueAsync("[data-testid='country']")).Should().Be("dk");
        (await Page.InputValueAsync("[data-testid='events-field']")).Should().Be("z");
        (await Page.IsEditableAsync("[data-testid='email']")).Should().BeTrue();
        (await Page.IsVisibleAsync("[data-testid='order-form']")).Should().BeTrue();
        (await Page.TextContentAsync("[data-testid='terms-state']")).Should().Be("Terms: unchecked");
        (await Page.GetAttributeAsync("[data-testid='quantity']", "max")).Should().Be("99");
        await Expect(Page.Locator("[data-testid='email']")).ToBeFocusedAsync();
    }
```

**Watch for.** The shortcuts take the FIRST match, not a strict one, unless the
call's `Strict = true` or the context's `StrictSelectors = true`. Prefer
locators in new tests.

## The pointer

### Press, release and click the mouse at exact positions

**When you want this.** Pointer input where the POSITION matters: a canvas, a
drawing area, a map, a game.

**The shape.** Take the element's box with `BoundingBoxAsync`, then drive
`Page.Mouse` in viewport CSS pixels: `MoveAsync(x, y)`, `DownAsync`, `UpAsync`,
`ClickAsync`, `DblClickAsync`, with a `Button` option. The page reports
positions relative to the area, so the test can compare exact numbers.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/KeyboardAndPointerTests.cs
    [Fact]
    public async Task Mouse_MoveAsync_DownAsync_and_UpAsync_press_at_an_exact_position()
    {
        await Page.GotoAsync("/input");
        var area = Page.GetByRole(AriaRole.Img, new() { Name = "Pointer area" });
        var box = await area.BoundingBoxAsync();

        await Page.Mouse.MoveAsync(box.X + 10, box.Y + 20);
        await Expect(Id("pointer-last-move")).ToHaveTextAsync("Last move: 10,20 buttons=0");
        await Page.Mouse.DownAsync();
        await Page.Mouse.UpAsync();

        await Expect(Log).ToContainTextAsync("pointerdown 10,20 button=0 buttons=1 type=mouse");
        await Expect(Log).ToContainTextAsync("pointerup 10,20 button=0 buttons=0 type=mouse");
        await Expect(Status).ToHaveTextAsync("click 10,20 button=0 detail=1");
    }

    [Fact]
    public async Task Mouse_ClickAsync_DblClickAsync_and_the_right_button_click_at_a_position()
    {
        await Page.GotoAsync("/input");
        var box = await Id("pointer-area").BoundingBoxAsync();

        await Page.Mouse.ClickAsync(box.X + 30, box.Y + 40);
        await Expect(Status).ToHaveTextAsync("click 30,40 button=0 detail=1");

        await Page.Mouse.DblClickAsync(box.X + 30, box.Y + 40);
        await Expect(Status).ToHaveTextAsync("dblclick");

        await Page.Mouse.ClickAsync(box.X + 30, box.Y + 40, new() { Button = MouseButton.Right });
        await Expect(Log).ToContainTextAsync("pointerup 30,40 button=2 buttons=0 type=mouse");
        await Expect(Log).ToContainTextAsync("contextmenu");
    }
```

**Watch for.**
- Mouse coordinates are viewport CSS pixels at device scale 1; add the box's
  `X` and `Y` to an offset inside the element.
- Raw mouse moves never scroll the page; scroll the element into view first if
  it may be off screen.

### Move the mouse continuously and turn the wheel

**When you want this.** Hover paths, drawing strokes, games that track the
pointer, and wheel-driven zoom or scroll.

**The shape.** `Mouse.MoveAsync(x, y, new() { Steps = n })` sends n intermediate
moves from the current position; `Mouse.WheelAsync(dx, dy)` turns the wheel over
whatever is under the pointer.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/KeyboardAndPointerTests.cs
    [Fact]
    public async Task Mouse_MoveAsync_with_steps_moves_continuously()
    {
        await Page.GotoAsync("/input");
        var box = await Id("pointer-area").BoundingBoxAsync();
        await Page.Mouse.MoveAsync(box.X + 10, box.Y + 10);
        await Expect(Id("pointer-last-move")).ToHaveTextAsync("Last move: 10,10 buttons=0");

        await Page.Mouse.MoveAsync(box.X + 110, box.Y + 60, new() { Steps = 10 });

        await Expect(Id("pointer-last-move")).ToHaveTextAsync("Last move: 110,60 buttons=0");
        var moves = int.Parse(Regex.Match(await Id("pointer-moves").InnerTextAsync(), @"\d+").Value, CultureInfo.InvariantCulture);
        moves.Should().BeGreaterThanOrEqualTo(11);
    }

    [Fact]
    public async Task Mouse_WheelAsync_scrolls_the_wheel_over_the_area()
    {
        await Page.GotoAsync("/input");
        await Page.GetByRole(AriaRole.Img, new() { Name = "Wheel area" }).HoverAsync();

        await Page.Mouse.WheelAsync(0, 120);

        await Expect(Status).ToHaveTextAsync("wheel dx=0 dy=120 mode=0");
    }

    [Fact]
    public async Task ScrollIntoViewIfNeededAsync_scrolls_a_box_whose_scrolling_the_page_logs()
    {
        await Page.GotoAsync("/input");
        var box = Page.GetByRole(AriaRole.Region, new() { Name = "Scrolling log box" });
        var lastLine = box.GetByText("Line 30", new() { Exact = true });
        await Expect(lastLine).Not.ToBeInViewportAsync();

        await lastLine.ScrollIntoViewIfNeededAsync();

        await Expect(lastLine).ToBeInViewportAsync();
        await Expect(Log).ToContainTextAsync("scroll top=");
    }
```

**Watch for.** Assert the number of moves as a lower bound (`>= 11`), not an
exact count: browsers may coalesce or add pointer events.

### Drag and drop with HTML5 drag and drop

**When you want this.** Draggable items (`draggable="true"`) dropped on drop
zones.

**The shape.** `source.DragToAsync(target)` presses on the source, moves to the
target and releases; `Page.DragAndDropAsync(sourceSelector, targetSelector)` does
the same with CSS selectors.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/KeyboardAndPointerTests.cs
    [Fact]
    public async Task DragToAsync_drags_an_item_onto_a_drop_zone()
    {
        await Page.GotoAsync("/input");

        await Page.GetByRole(AriaRole.Button, new() { Name = "Item A" }).DragToAsync(Page.GetByRole(AriaRole.Region, new() { Name = "Zone 1" }));

        await Expect(Id("drop-zone-1-items")).ToHaveTextAsync("A");
        await Expect(Log).ToContainTextAsync("dragstart A");
        await Expect(Log).ToContainTextAsync("Dropped A on Zone 1");
        await Expect(Id("drop-zone-2-items")).ToBeEmptyAsync();
    }

    [Fact]
    public async Task DragAndDropAsync_drags_between_two_selectors()
    {
        await Page.GotoAsync("/input");

        await Page.DragAndDropAsync("[data-testid='drag-item-B']", "[data-testid='drop-zone-2']");

        await Expect(Id("drop-zone-2-items")).ToHaveTextAsync("B");
        await Expect(Log).ToContainTextAsync("Dropped B on Zone 2");
    }
```

**Watch for.** HTML5 drag and drop works on Chrome and Edge; on Firefox it fails
with "HTML5 drag and drop is not supported on Firefox; this test cannot pass on
Firefox." (both tests are among those that fail there by design).
Pointer-event drags work on every browser.

### Drag a slider with the pointer

**When you want this.** A control the PAGE implements with pointer events - a
custom slider, a canvas handle, a splitter - rather than a native input.

**The shape.** Either press, move in steps and release with `Page.Mouse`, or use
`DragToAsync` with `SourcePosition` and `TargetPosition` inside the element's
box. Assert the control's ARIA value, with a small tolerance for rounding.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/KeyboardAndPointerTests.cs
    [Fact]
    public async Task A_pointer_drag_moves_the_slider()
    {
        await Page.GotoAsync("/input");
        var slider = Page.GetByRole(AriaRole.Slider, new() { Name = "Pointer slider" });
        await slider.ScrollIntoViewIfNeededAsync();
        var box = await slider.BoundingBoxAsync();
        var middle = box.Y + box.Height / 2;

        await Page.Mouse.MoveAsync(box.X + 2, middle);
        await Page.Mouse.DownAsync();
        await Page.Mouse.MoveAsync(box.X + box.Width * 0.75f, middle, new() { Steps = 8 });
        await Page.Mouse.UpAsync();

        await Expect(slider).ToHaveAttributeAsync("aria-valuenow", new Regex("^7[456]$"));
        await Expect(Id("pointer-slider-value")).ToHaveTextAsync(new Regex(@"^Slider value: 7[456]$"));
        await Expect(Log).ToContainTextAsync("slider drag start at 0");
    }

    [Fact]
    public async Task DragToAsync_with_positions_drags_along_the_slider_and_the_keys_step_it()
    {
        await Page.GotoAsync("/input");
        var slider = Page.GetByRole(AriaRole.Slider, new() { Name = "Pointer slider" });
        var box = await slider.BoundingBoxAsync();

        await slider.DragToAsync(slider, new()
        {
            SourcePosition = new SourcePosition { X = 2, Y = box.Height / 2 },
            TargetPosition = new TargetPosition { X = box.Width / 2, Y = box.Height / 2 },
        });
        await Expect(slider).ToHaveAttributeAsync("aria-valuenow", new Regex("^(49|50|51)$"));

        var value = int.Parse(await slider.GetAttributeAsync("aria-valuenow"), CultureInfo.InvariantCulture);
        await slider.PressAsync("ArrowRight");
        await Expect(slider).ToHaveAttributeAsync("aria-valuenow", (value + 1).ToString(CultureInfo.InvariantCulture));
    }
```

**Watch for.**
- Accept a small range (`7[456]`, `49|50|51`): where a pointer lands in CSS
  pixels and how the page rounds it can differ by one.
- A custom slider should publish `aria-valuenow` and step with the arrow keys;
  the test uses both.
