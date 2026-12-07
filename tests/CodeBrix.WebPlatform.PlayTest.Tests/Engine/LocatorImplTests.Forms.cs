using System;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Tests.Support;
using SilverAssertions;
using Xunit;
using static CodeBrix.WebPlatform.PlayTest.Assertions;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Engine;

public partial class LocatorImplTests
{
    private static Task<(CodeBrix.WebPlatform.PlayTest.Engine.BrowserContextImpl Context, CodeBrix.WebPlatform.PlayTest.Engine.PageImpl Page)> FormsAsync(Browser browser)
        => BrowserTest.OpenAsync(browser, "/forms", "Forms");

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task FillAsync_types_into_text_email_password_number_and_multi_line_fields(Browser browser)
    {
        //Arrange
        var (context, page) = await FormsAsync(browser);
        await using var owner = context;
        var log = page.GetByTestId("forms-log");

        //Act
        await page.GetByLabel("Full name").FillAsync("Ada Lovelace");
        await page.GetByRole(AriaRole.Textbox, new() { Name = "Email" }).FillAsync("ada@example.org");
        await page.GetByLabel("Password").FillAsync("difference-engine");
        await page.GetByRole(AriaRole.Spinbutton, new() { Name = "Quantity" }).FillAsync("7");
        await page.GetByLabel("Comments").FillAsync("First line\nSecond line");
        await page.GetByLabel("Full name").FillAsync("Grace Hopper");

        //Assert
        (await page.GetByTestId("full-name").InputValueAsync()).Should().Be("Grace Hopper");
        (await page.GetByTestId("email").InputValueAsync()).Should().Be("ada@example.org");
        (await page.GetByTestId("password").InputValueAsync()).Should().Be("difference-engine");
        (await page.GetByTestId("quantity").InputValueAsync()).Should().Be("7");
        (await page.GetByTestId("comments").InputValueAsync()).Should().Be("First line\nSecond line");
        await Expect(log).ToContainTextAsync("input fullName=Ada Lovelace");
        await Expect(log).ToContainTextAsync("input password (17 characters)");
        await Expect(log).ToContainTextAsync("input fullName=Grace Hopper");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task FillAsync_refuses_what_cannot_be_filled(Browser browser)
    {
        //Arrange
        var (context, page) = await FormsAsync(browser);
        await using var owner = context;

        //Act
        Func<Task> checkbox = () => page.GetByTestId("subscribe").FillAsync("x");
        Func<Task> number = () => page.GetByTestId("quantity").FillAsync("seven");
        Func<Task> button = () => page.GetByTestId("submit").FillAsync("x");
        Func<Task> readOnly = () => BrowserTest.OpenAsync(browser, "/locators", "Locators").ContinueWith(async t =>
        {
            await using var other = t.Result.Context;
            await t.Result.Page.GetByTestId("readonly-input").FillAsync("x", new() { Timeout = 400 });
        }).Unwrap();

        //Assert
        await checkbox.Should().ThrowAsync<PlayTestException>().WithMessage("Input of type \"checkbox\" cannot be filled*");
        await number.Should().ThrowAsync<PlayTestException>().WithMessage("Cannot type text into input[type=number]*");
        await button.Should().ThrowAsync<PlayTestException>().WithMessage("Element is not an <input>, <textarea>, <select> or [contenteditable] and does not have a role allowing [aria-readonly]*");
        (await readOnly.Should().ThrowAsync<TimeoutException>()).Which.Message.Should().Contain("element is not editable");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task ClearAsync_empties_a_field(Browser browser)
    {
        //Arrange
        var (context, page) = await FormsAsync(browser);
        await using var owner = context;
        var email = page.GetByLabel("Email");
        await email.FillAsync("someone@example.org");

        //Act
        await email.ClearAsync();

        //Assert
        (await email.InputValueAsync()).Should().Be("");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task CheckAsync_UncheckAsync_and_SetCheckedAsync_change_a_checkbox(Browser browser)
    {
        //Arrange
        var (context, page) = await FormsAsync(browser);
        await using var owner = context;
        var subscribe = page.GetByRole(AriaRole.Checkbox, new() { Name = "Subscribe to the newsletter" });
        var before = await subscribe.IsCheckedAsync();

        //Act
        await subscribe.CheckAsync();
        var afterCheck = await subscribe.IsCheckedAsync();
        await subscribe.CheckAsync();
        await subscribe.UncheckAsync();
        var afterUncheck = await subscribe.IsCheckedAsync();
        await subscribe.SetCheckedAsync(true);
        await page.GetByText("Subscribe to the newsletter").UncheckAsync();
        var throughLabel = await subscribe.IsCheckedAsync();
        Func<Task> notCheckable = () => page.GetByTestId("full-name").CheckAsync();

        //Assert
        before.Should().BeFalse();
        afterCheck.Should().BeTrue();
        afterUncheck.Should().BeFalse();
        throughLabel.Should().BeFalse();
        await Expect(page.GetByTestId("forms-log")).ToContainTextAsync("change subscribe=true");
        await notCheckable.Should().ThrowAsync<PlayTestException>().WithMessage("Not a checkbox or radio button*");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task A_checkbox_can_be_indeterminate_and_CheckAsync_checks_it(Browser browser)
    {
        //Arrange
        var (context, page) = await FormsAsync(browser);
        await using var owner = context;
        var terms = page.GetByRole(AriaRole.Checkbox, new() { Name = "Accept the terms" });

        //Act
        await page.GetByRole(AriaRole.Button, new() { Name = "Make indeterminate" }).ClickAsync();
        await Expect(page.GetByTestId("terms-state")).ToHaveTextAsync("Terms: indeterminate");
        var whileMixed = await terms.IsCheckedAsync();
        await terms.CheckAsync();

        //Assert
        whileMixed.Should().BeFalse();
        await Expect(page.GetByTestId("terms-state")).ToHaveTextAsync("Terms: checked");
        (await terms.IsCheckedAsync()).Should().BeTrue();
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task Radio_buttons_of_a_group_check_one_at_a_time(Browser browser)
    {
        //Arrange
        var (context, page) = await FormsAsync(browser);
        await using var owner = context;
        var plan = page.GetByRole(AriaRole.Group, new() { Name = "Plan" });

        //Act
        await plan.GetByRole(AriaRole.Radio, new() { Name = "Standard" }).CheckAsync();
        var standard = await plan.GetByRole(AriaRole.Radio, new() { Checked = true }).GetAttributeAsync("data-testid");
        await plan.GetByLabel("Premium").CheckAsync();
        Func<Task> uncheckRadio = () => plan.GetByLabel("Premium").UncheckAsync();

        //Assert
        standard.Should().Be("plan-standard");
        (await plan.GetByRole(AriaRole.Radio, new() { Name = "Premium" }).IsCheckedAsync()).Should().BeTrue();
        (await plan.GetByRole(AriaRole.Radio, new() { Name = "Standard" }).IsCheckedAsync()).Should().BeFalse();
        await uncheckRadio.Should().ThrowAsync<PlayTestException>().WithMessage("Clicking the checkbox did not change its state*");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task SelectOptionAsync_chooses_by_value_label_and_index(Browser browser)
    {
        //Arrange
        var (context, page) = await FormsAsync(browser);
        await using var owner = context;
        var country = page.GetByRole(AriaRole.Combobox, new() { Name = "Country" });
        var initial = await country.InputValueAsync();

        //Act
        var byValue = await country.SelectOptionAsync("se");
        var afterValue = await country.InputValueAsync();
        var byLabelText = await country.SelectOptionAsync("Denmark");
        await country.SelectOptionAsync(new SelectOptionValue { Label = "Finland" });
        var afterLabel = await country.InputValueAsync();
        await country.SelectOptionAsync(new SelectOptionValue { Index = 2 });
        var afterIndex = await country.InputValueAsync();
        Func<Task> missing = () => country.SelectOptionAsync("xx", new() { Timeout = 400 });
        Func<Task> notSelect = () => page.GetByTestId("full-name").SelectOptionAsync("x");

        //Assert
        initial.Should().Be("no");
        byValue.Should().Equal("se");
        afterValue.Should().Be("se");
        byLabelText.Should().Equal("dk");
        afterLabel.Should().Be("fi");
        afterIndex.Should().Be("dk");
        await Expect(page.GetByTestId("forms-log")).ToContainTextAsync("change country=dk");
        (await missing.Should().ThrowAsync<TimeoutException>()).Which.Message.Should().Contain("did not find some options");
        await notSelect.Should().ThrowAsync<PlayTestException>().WithMessage("Element is not a <select> element*");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task SelectOptionAsync_chooses_several_options_of_a_multiple_list(Browser browser)
    {
        //Arrange
        var (context, page) = await FormsAsync(browser);
        await using var owner = context;
        var toppings = page.GetByRole(AriaRole.Listbox, new() { Name = "Toppings" });

        //Act
        var chosen = await toppings.SelectOptionAsync(new[] { "cheese", "olives" });
        var selected = await toppings.GetByRole(AriaRole.Option, new() { Selected = true }).AllTextContentsAsync();
        var none = await toppings.SelectOptionAsync(Array.Empty<string>());

        //Assert
        chosen.Should().Equal("cheese", "olives");
        selected.Should().Equal("Cheese", "Olives");
        none.Should().BeEmpty();
        await Expect(page.GetByTestId("forms-log")).ToContainTextAsync("change toppings=cheese,olives");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task A_slider_is_set_by_FillAsync_and_moved_by_the_arrow_keys(Browser browser)
    {
        //Arrange
        var (context, page) = await FormsAsync(browser);
        await using var owner = context;
        var volume = page.GetByRole(AriaRole.Slider, new() { Name = "Volume" });

        //Act
        await volume.FillAsync("75");
        await Expect(page.GetByTestId("volume-value")).ToHaveTextAsync("75");
        await volume.PressAsync("ArrowRight");

        //Assert
        (await volume.InputValueAsync()).Should().Be("76");
        await Expect(page.GetByTestId("volume-value")).ToHaveTextAsync("76");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task FillAsync_sets_date_time_and_colour_inputs(Browser browser)
    {
        //Arrange
        var (context, page) = await FormsAsync(browser);
        await using var owner = context;

        //Act
        await page.GetByLabel("Date").FillAsync("2026-03-15");
        await page.GetByLabel("Time").FillAsync("13:45");
        await page.GetByLabel("Colour").FillAsync("#ff8800");
        Func<Task> malformed = () => page.GetByLabel("Date").FillAsync("not a date");

        //Assert
        (await page.GetByTestId("date").InputValueAsync()).Should().Be("2026-03-15");
        (await page.GetByTestId("time").InputValueAsync()).Should().Be("13:45");
        (await page.GetByTestId("colour").InputValueAsync()).Should().Be("#ff8800");
        await Expect(page.GetByTestId("forms-log")).ToContainTextAsync("input date=2026-03-15");
        await malformed.Should().ThrowAsync<PlayTestException>().WithMessage("Malformed value*");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task FillAsync_writes_into_editable_text(Browser browser)
    {
        //Arrange
        var (context, page) = await FormsAsync(browser);
        await using var owner = context;
        var notes = page.GetByRole(AriaRole.Textbox, new() { Name = "Editable notes" });

        //Act
        await notes.FillAsync("Notes for the engine");
        await notes.FillAsync("Second notes");

        //Assert
        (await notes.TextContentAsync()).Should().Be("Second notes");
        await Expect(page.GetByTestId("editable-value")).ToHaveTextAsync("Editable: Second notes");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task Submitting_the_form_posts_it_to_the_backend_and_shows_the_answer(Browser browser)
    {
        //Arrange
        var (context, page) = await FormsAsync(browser);
        await using var owner = context;
        var form = page.GetByRole(AriaRole.Form, new() { Name = "Fixture form" });
        var name = "Ada " + browser;
        await form.GetByLabel("Full name").FillAsync(name);
        await form.GetByLabel("Email").FillAsync("ada@example.org");
        await form.GetByLabel("Subscribe to the newsletter").CheckAsync();
        await form.GetByLabel("Basic").CheckAsync();
        await form.GetByLabel("Country").SelectOptionAsync("dk");
        await form.GetByLabel("Toppings").SelectOptionAsync(new[] { "ham" });

        //Act
        await form.GetByRole(AriaRole.Button, new() { Name = "Submit" }).ClickAsync();

        //Assert
        await Expect(page.GetByTestId("form-result")).ToHaveTextAsync(new Regex(
            "^Received #\\d+ from " + name + " \\| colour=#336699; comments=; country=dk; date=; email=ada@example.org; fullName=" + name
            + "; plan=basic; quantity=1; subscribe=true; .*toppings=ham; volume=50$"));
        using var http = new HttpClient();
        var state = await http.GetStringAsync(await BrowserTest.SiteUrlAsync("/api/test/state"), TestContext.Current.CancellationToken);
        state.Should().Contain(name);
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task Submitting_without_a_name_shows_the_required_field_message(Browser browser)
    {
        //Arrange
        var (context, page) = await FormsAsync(browser);
        await using var owner = context;
        var fullName = page.GetByLabel("Full name");

        //Act
        await page.GetByRole(AriaRole.Button, new() { Name = "Submit" }).ClickAsync();

        //Assert
        await Expect(page.GetByRole(AriaRole.Alert)).ToHaveTextAsync("Enter your full name.");
        await Expect(fullName).ToHaveAttributeAsync("aria-invalid", "true");
        await Expect(fullName).ToHaveAccessibleErrorMessageAsync("Enter your full name.");
        await Expect(page.GetByTestId("form-result")).ToBeEmptyAsync();
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task Reset_puts_every_control_back(Browser browser)
    {
        //Arrange
        var (context, page) = await FormsAsync(browser);
        await using var owner = context;
        await page.GetByLabel("Full name").FillAsync("Grace Hopper");
        await page.GetByLabel("Quantity").FillAsync("12");
        await page.GetByLabel("Country").SelectOptionAsync("se");
        await page.GetByLabel("Volume").FillAsync("10");

        //Act
        await page.GetByRole(AriaRole.Button, new() { Name = "Reset" }).ClickAsync();

        //Assert
        await Expect(page.GetByTestId("forms-status")).ToHaveTextAsync("reset");
        await Expect(page.GetByLabel("Full name")).ToBeEmptyAsync();
        await Expect(page.GetByLabel("Quantity")).ToHaveValueAsync("1");
        await Expect(page.GetByLabel("Country")).ToHaveValueAsync("no");
        await Expect(page.GetByLabel("Volume")).ToHaveValueAsync("50");
    }

    /// <summary>
    /// The chords themselves are asserted on every browser. <paramref name="assertCommitOnBlur"/> says whether
    /// the change event a text field fires WHEN IT LOSES FOCUS can be asserted here too: it is false for
    /// Firefox, and <see cref="AllBrowsers.EachWithCommitOnBlur"/> carries the reason and what would have to
    /// change to turn it true.
    /// </summary>
    /// <param name="browser">The browser.</param>
    /// <param name="assertCommitOnBlur">Whether to assert the change event (false on Firefox, for now).</param>
    /// <returns>The work.</returns>
    [Theory]
    [MemberData(nameof(AllBrowsers.EachWithCommitOnBlur), MemberType = typeof(AllBrowsers))]
    public async Task PressSequentiallyAsync_and_PressAsync_send_keys_with_their_chords(Browser browser, bool assertCommitOnBlur)
    {
        //Arrange
        var (context, page) = await FormsAsync(browser);
        await using var owner = context;
        var field = page.GetByLabel("Events field");
        var log = page.GetByTestId("forms-log");

        //Act
        await field.PressSequentiallyAsync("ab");
        await Expect(field).ToHaveValueAsync("ab");
        await field.PressAsync("Shift+ArrowLeft");
        await field.PressAsync("ControlOrMeta+a");
        await field.PressAsync("Backspace");
        await Expect(field).ToBeEmptyAsync();
        await field.PressSequentiallyAsync("xyz", new() { Delay = 20 });
        await page.Keyboard.PressAsync("Tab");

        //Assert
        await Expect(log).ToContainTextAsync("keydown: a (KeyA)");
        await Expect(log).ToContainTextAsync("keyup: b (KeyB)");
        await Expect(log).ToContainTextAsync("input: ab");
        await Expect(log).ToContainTextAsync("keydown: Shift+ArrowLeft (ArrowLeft)");
        await Expect(log).ToContainTextAsync("keydown: Tab (Tab)");
        if (assertCommitOnBlur)
        {
            // Read from the LOG, never from the forms-status readout, which shows only the LAST event: WHEN a
            // field commits its value differs between browsers. Chrome and Edge commit it as Tab moves the
            // focus, so the change is last there; where a window deactivation commits it instead, Tab's keydown
            // lands after it and the readout would show the keydown. Both orders are correct, and what is being
            // asserted is that the change fired with the typed value. False on Firefox - see the parameter.
            await Expect(log).ToContainTextAsync("change: xyz");
        }
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task Page_selector_shortcuts_fill_check_select_and_read(Browser browser)
    {
        //Arrange
        var (context, page) = await FormsAsync(browser);
        await using var owner = context;

        //Act
        await page.FillAsync("[data-testid='full-name']", "Ada");
        await page.CheckAsync("[data-testid='subscribe']");
        await page.SelectOptionAsync("[data-testid='country']", "dk");
        await page.ClickAsync("[data-testid='plan-premium']");
        await page.PressAsync("[data-testid='events-field']", "z");
        await page.SetCheckedAsync("[data-testid='terms']", true);
        await page.UncheckAsync("[data-testid='terms']");
        await page.FocusAsync("[data-testid='email']");

        //Assert
        (await page.InputValueAsync("[data-testid='full-name']")).Should().Be("Ada");
        (await page.IsCheckedAsync("[data-testid='subscribe']")).Should().BeTrue();
        (await page.IsCheckedAsync("[data-testid='plan-premium']")).Should().BeTrue();
        (await page.InputValueAsync("[data-testid='country']")).Should().Be("dk");
        (await page.InputValueAsync("[data-testid='events-field']")).Should().Be("z");
        (await page.IsEditableAsync("[data-testid='email']")).Should().BeTrue();
        (await page.IsEnabledAsync("[data-testid='email']")).Should().BeTrue();
        (await page.IsDisabledAsync("[data-testid='email']")).Should().BeFalse();
        (await page.IsHiddenAsync("[data-testid='fixture-form']")).Should().BeFalse();
        (await page.TextContentAsync("[data-testid='terms-state']")).Should().Be("Terms: unchecked");
        (await page.InnerTextAsync("[data-testid='terms-state']")).Should().Be("Terms: unchecked");
        (await page.InnerHTMLAsync("[data-testid='terms-state']")).Should().Contain("unchecked");
        (await page.GetAttributeAsync("[data-testid='quantity']", "max")).Should().Be("99");
        await Expect(page.Locator("[data-testid='email']")).ToBeFocusedAsync();
    }
}
