using System.Text.RegularExpressions;
using System.Threading.Tasks;
#if PLAYWRIGHT
using Microsoft.Playwright;
using PlayTestException = Microsoft.Playwright.PlaywrightException;
#else
using CodeBrix.WebPlatform.PlayTest;
#endif
using SilverAssertions;
using Xunit;

namespace ControlGallery.Tests;

/// <summary>
/// The Forms page: filling and clearing text controls, checkboxes (with the indeterminate state), radio buttons,
/// single and multiple select lists, a slider, date, time and colour, editable text, posting the form to the backend,
/// the required field's error message, resetting the form, the key and input events of a field, and the page's
/// selector-string shortcuts.
/// </summary>
[Collection(GalleryCollection.Name)]
public sealed class FormTests(GalleryFixture fixture) : ApplicationTests(fixture)
{
    private ILocator Log => Id("forms-log");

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
}
