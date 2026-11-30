using System;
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
/// The Locators page: every locator kind (role and name, text, label, placeholder, alternative text, title, test id
/// and CSS), filtering and chaining, first / last / nth, and / or, counting, strict mode, hidden and disabled
/// elements, headings, a list, a table and an open shadow root.
/// </summary>
[Collection(GalleryCollection.Name)]
public sealed class LocatorTests(GalleryFixture fixture) : ApplicationTests(fixture)
{
    private ILocator Status => Id("locators-status");

    [Fact]
    public async Task GetByRole_name_matches_a_case_insensitive_substring_unless_exact()
    {
        await Page.GotoAsync("/locators");

        await Expect(Page.GetByRole(AriaRole.Button, new() { Name = "Save" })).ToHaveCountAsync(3);
        await Expect(Page.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true })).ToHaveAttributeAsync("data-testid", "save-exact");
        await Expect(Page.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^save$", RegexOptions.IgnoreCase) })).ToHaveCountAsync(2);

        await Page.GetByRole(AriaRole.Button, new() { Name = "Save as" }).ClickAsync();
        await Expect(Status).ToHaveTextAsync("Clicked: Save as");
    }

    [Fact]
    public async Task GetByRole_uses_the_accessible_name_with_white_space_collapsed_and_aria_label()
    {
        await Page.GotoAsync("/locators");

        var spaced = Page.GetByRole(AriaRole.Button, new() { Name = "Extra spaces", Exact = true });
        await Expect(spaced).ToHaveAccessibleNameAsync("Extra spaces");
        await Expect(spaced).ToHaveTextAsync("Extra spaces");

        var icon = Page.GetByRole(AriaRole.Button, new() { Name = "Close panel" });
        await Expect(icon).ToHaveTextAsync("X");
        await icon.ClickAsync();
        await Expect(Status).ToHaveTextAsync("Clicked: Close panel");
    }

    [Fact]
    public async Task GetByRole_pressed_finds_a_toggle_button_by_its_state()
    {
        await Page.GotoAsync("/locators");
        var bold = Page.GetByRole(AriaRole.Button, new() { Name = "Bold" });
        await Expect(bold).ToHaveAttributeAsync("aria-pressed", "false");

        await bold.ClickAsync();

        await Expect(Page.GetByRole(AriaRole.Button, new() { Name = "Bold", Pressed = true })).ToBeVisibleAsync();
        await Expect(Page.GetByRole(AriaRole.Button, new() { Name = "Bold", Pressed = false })).ToHaveCountAsync(0);
        await Expect(Status).ToHaveTextAsync("Bold: true");
    }

    [Fact]
    public async Task GetByText_matches_substrings_exact_text_and_regular_expressions()
    {
        await Page.GotoAsync("/locators");

        await Expect(Page.GetByText("Hello, gallery")).ToBeVisibleAsync();
        await Expect(Page.GetByText("hello, GALLERY")).ToBeVisibleAsync();
        await Expect(Page.GetByText("hello, GALLERY", new() { Exact = true })).ToHaveCountAsync(0);
        await Expect(Page.GetByText(new Regex(@"Unique text \d+"))).ToHaveTextAsync("Unique text 42");
        await Expect(Page.GetByText("Nested bold text")).ToHaveAttributeAsync("data-testid", "text-nested");
    }

    [Fact]
    public async Task GetByLabel_finds_inputs_labelled_four_ways()
    {
        await Page.GotoAsync("/locators");

        await Page.GetByLabel("First name").FillAsync("Ada");
        await Page.GetByLabel("Last name").FillAsync("Lovelace");
        await Page.GetByLabel("Search query").FillAsync("engines");
        await Page.GetByLabel("City").FillAsync("London");

        await Expect(Id("label-for")).ToHaveValueAsync("Ada");
        await Expect(Id("label-wrapping")).ToHaveValueAsync("Lovelace");
        await Expect(Page.GetByRole(AriaRole.Searchbox, new() { Name = "Search query" })).ToHaveValueAsync("engines");
        await Expect(Id("label-labelledby")).ToHaveValueAsync("London");
    }

    [Fact]
    public async Task GetByPlaceholder_GetByAltText_and_GetByTitle_find_their_elements()
    {
        await Page.GotoAsync("/locators");

        await Page.GetByPlaceholder("Type a nickname").FillAsync("Countess");
        await Expect(Id("placeholder-input")).ToHaveValueAsync("Countess");

        var picture = Page.GetByAltText("Gallery picture: a blue square");
        await Expect(picture).ToHaveAttributeAsync("width", "64");
        await Expect(Page.GetByRole(AriaRole.Img, new() { Name = "Gallery picture: a blue square with an orange circle" })).ToBeVisibleAsync();

        await Expect(Page.GetByTitle("A title attribute")).ToHaveTextAsync("Text with a title");
    }

    [Fact]
    public async Task GetByTestId_and_css_locators_find_their_elements()
    {
        await Page.GotoAsync("/locators");

        await Expect(Page.GetByTestId("by-test-id")).ToHaveTextAsync("Found by test id");
        await Expect(Page.GetByTestId(new Regex("^by-test"))).ToHaveCountAsync(1);
        await Expect(Page.Locator("#css-target-id")).ToHaveTextAsync("Found by CSS");
        await Expect(Page.Locator(".css-target")).ToHaveIdAsync("css-target-id");
        await Expect(Page.Locator("css=div.css-target")).ToHaveClassAsync("css-target");
        await Expect(Page.Locator("[data-testid='names-section'] button")).ToHaveCountAsync(6);
    }

    [Fact]
    public async Task Several_matches_break_strict_mode_until_first_last_or_nth_picks_one()
    {
        await Page.GotoAsync("/locators");
        var duplicates = Page.GetByRole(AriaRole.Button, new() { Name = "Duplicate" });
        await Expect(duplicates).ToHaveCountAsync(3);
        (await duplicates.CountAsync()).Should().Be(3);

        Func<Task> click = () => duplicates.ClickAsync();
        await click.Should().ThrowAsync<PlayTestException>().WithMessage("*strict mode violation*");

        await duplicates.First.ClickAsync();
        await Expect(Status).ToHaveTextAsync("Clicked: Duplicate 1");
        await duplicates.Last.ClickAsync();
        await Expect(Status).ToHaveTextAsync("Clicked: Duplicate 3");
        await duplicates.Nth(1).ClickAsync();
        await Expect(Status).ToHaveTextAsync("Clicked: Duplicate 2");
    }

    [Fact]
    public async Task Filter_by_text_and_by_child_picks_one_card()
    {
        await Page.GotoAsync("/locators");
        var cards = Page.GetByRole(AriaRole.List, new() { Name = "Products" }).GetByRole(AriaRole.Listitem);
        await Expect(cards).ToHaveCountAsync(3);

        await cards.Filter(new() { HasText = "Banana" }).GetByRole(AriaRole.Button, new() { Name = "Add to cart" }).ClickAsync();
        await Expect(Status).ToHaveTextAsync("Clicked: Add to cart (Banana)");

        await cards.Filter(new() { Has = Page.GetByRole(AriaRole.Heading, new() { Name = "Cherry" }) }).GetByRole(AriaRole.Button).ClickAsync();
        await Expect(Status).ToHaveTextAsync("Clicked: Add to cart (Cherry)");

        await Expect(cards.Filter(new() { HasTextRegex = new Regex(@"Price [13]\.00") })).ToHaveCountAsync(2);
        await Expect(cards.Filter(new() { HasNotText = "Apple" })).ToHaveCountAsync(2);
        await Expect(cards.Filter(new() { HasNot = Page.GetByText("Price 0.50") })).ToHaveCountAsync(2);
        await Expect(Page.GetByTestId("product-card").Filter(new() { HasText = "Apple" }).GetByRole(AriaRole.Heading)).ToHaveTextAsync("Apple");
    }

    [Fact]
    public async Task And_Or_and_chained_locators_combine()
    {
        await Page.GotoAsync("/locators");

        await Expect(Page.GetByRole(AriaRole.Button).And(Page.GetByTestId("save-as"))).ToHaveTextAsync("Save as");
        await Expect(Page.GetByTestId("no-such-element").Or(Page.GetByTestId("save-exact"))).ToHaveTextAsync("Save");
        await Expect(Id("css-section").Locator(Page.GetByText("Found by CSS"))).ToBeVisibleAsync();
        await Expect(Id("css-section").GetByTestId("by-test-id")).ToHaveTextAsync("Found by test id");
        await Expect(Id("names-section").GetByRole(AriaRole.Button)).ToHaveCountAsync(6);
    }

    [Fact]
    public async Task Hidden_elements_are_hidden_and_left_out_of_role_queries_unless_asked_for()
    {
        await Page.GotoAsync("/locators");

        await Expect(Id("hidden-display")).ToBeHiddenAsync();
        await Expect(Id("hidden-display")).ToBeAttachedAsync();
        await Expect(Id("hidden-visibility")).Not.ToBeVisibleAsync();
        (await Id("hidden-visibility").IsHiddenAsync()).Should().BeTrue();
        await Expect(Page.GetByRole(AriaRole.Button, new() { Name = "Hidden by display" })).ToHaveCountAsync(0);
        await Expect(Page.GetByRole(AriaRole.Button, new() { Name = "Hidden by display", IncludeHidden = true })).ToHaveCountAsync(1);
        await Expect(Page.Locator("button").Filter(new() { HasText = "Hidden by" })).ToHaveCountAsync(2);
        await Expect(Page.Locator("button").Filter(new() { HasText = "Hidden by", Visible = true })).ToHaveCountAsync(0);
        await Expect(Page.GetByText("Hidden from assistive technology")).ToBeVisibleAsync();
        await Expect(Page.GetByTestId("no-such-element")).Not.ToBeAttachedAsync();
    }

    [Fact]
    public async Task Disabled_and_read_only_controls_report_their_state()
    {
        await Page.GotoAsync("/locators");

        var disabled = Page.GetByRole(AriaRole.Button, new() { Name = "Disabled action", Disabled = true });
        await Expect(disabled).ToBeDisabledAsync();
        (await disabled.IsEnabledAsync()).Should().BeFalse();
        (await disabled.IsDisabledAsync()).Should().BeTrue();

        var readOnly = Page.GetByRole(AriaRole.Textbox, new() { Name = "Read only field" });
        await Expect(readOnly).ToBeEnabledAsync();
        await Expect(readOnly).Not.ToBeEditableAsync();
        (await readOnly.IsEditableAsync()).Should().BeFalse();
        await Expect(readOnly).ToHaveValueAsync("Read only value");
        (await readOnly.InputValueAsync()).Should().Be("Read only value");
    }

    [Fact]
    public async Task GetByRole_level_finds_headings_of_each_level()
    {
        await Page.GotoAsync("/locators");

        await Expect(Page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Locators");
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Level = 2, Name = "Level two heading" })).ToHaveAttributeAsync("data-testid", "heading-2");
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Level = 3, Name = "Level three heading" })).ToBeVisibleAsync();
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Level = 4 })).ToHaveTextAsync("Level four heading");
        await Expect(Id("heading-3")).ToHaveRoleAsync(AriaRole.Heading);
    }

    [Fact]
    public async Task List_items_read_as_a_list_of_texts()
    {
        await Page.GotoAsync("/locators");
        var fruits = Page.GetByRole(AriaRole.List, new() { Name = "Fruits" }).GetByRole(AriaRole.Listitem);

        await Expect(fruits).ToHaveTextAsync(new[] { "Apple", "Banana", "Cherry" });
        await Expect(fruits).ToContainTextAsync(new[] { "Ban", "Che" });
        (await fruits.AllTextContentsAsync()).Should().Equal("Apple", "Banana", "Cherry");
        (await fruits.AllInnerTextsAsync()).Should().Equal("Apple", "Banana", "Cherry");
        (await fruits.AllAsync()).Should().HaveCount(3);
    }

    [Fact]
    public async Task Table_rows_cells_and_column_headers_are_found_by_role()
    {
        await Page.GotoAsync("/locators");
        var table = Page.GetByRole(AriaRole.Table, new() { Name = "Scores" });

        await Expect(table.GetByRole(AriaRole.Row)).ToHaveCountAsync(4);
        await Expect(table.GetByRole(AriaRole.Columnheader)).ToHaveTextAsync(new[] { "Name", "Score" });
        await Expect(table.GetByRole(AriaRole.Row).Filter(new() { HasText = "Grace" }).GetByRole(AriaRole.Cell).Nth(1)).ToHaveTextAsync("9");
        await Expect(table.GetByRole(AriaRole.Cell, new() { Name = "Linus" })).ToBeVisibleAsync();
    }

    [Fact]
    public async Task Locators_reach_into_an_open_shadow_root()
    {
        await Page.GotoAsync("/locators");

        await Page.GetByRole(AriaRole.Button, new() { Name = "Shadow button" }).ClickAsync();
        await Expect(Status).ToHaveTextAsync("Clicked: Shadow button");
        await Expect(Page.Locator("[data-testid='shadow-text']")).ToContainTextAsync("Text inside the shadow root");
        await Expect(Page.GetByTestId("shadow-button")).ToHaveTextAsync("Shadow button");
    }

    [Fact]
    public async Task Read_methods_return_text_attributes_and_markup()
    {
        await Page.GotoAsync("/locators");
        var nested = Id("text-nested");

        (await nested.TextContentAsync()).Should().Be("Nested bold text");
        (await nested.InnerTextAsync()).Should().Be("Nested bold text");
        (await nested.InnerHTMLAsync()).Should().Contain("<strong>bold</strong>");
        (await Id("gallery-picture").GetAttributeAsync("alt")).Should().Be("Gallery picture: a blue square with an orange circle");
        (await Id("gallery-picture").GetAttributeAsync("no-such-attribute")).Should().BeNull();
        (await nested.IsVisibleAsync()).Should().BeTrue();
        (await Id("hidden-display").IsVisibleAsync()).Should().BeFalse();
    }
}
