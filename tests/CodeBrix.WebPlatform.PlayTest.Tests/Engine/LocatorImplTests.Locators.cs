using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Tests.Support;
using SilverAssertions;
using Xunit;
using static CodeBrix.WebPlatform.PlayTest.Assertions;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Engine;

[Trait("Category", "Integration")]
public partial class LocatorImplTests
{
    private static Task<(CodeBrix.WebPlatform.PlayTest.Engine.BrowserContextImpl Context, CodeBrix.WebPlatform.PlayTest.Engine.PageImpl Page)> LocatorsAsync(Browser browser) => BrowserTest.OpenAsync(browser, "/locators", "Locators");

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task GetByRole_name_is_a_case_insensitive_substring_unless_exact(Browser browser)
    {
        //Arrange
        var (context, page) = await LocatorsAsync(browser);
        await using var owner = context;

        //Act
        var save = await page.GetByRole(AriaRole.Button, new() { Name = "Save" }).CountAsync();
        var exact = await page.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).GetAttributeAsync("data-testid");
        var regex = await page.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^save$", RegexOptions.IgnoreCase) }).CountAsync();
        var lower = await page.GetByRole(AriaRole.Button, new() { Name = "save", Exact = true }).GetAttributeAsync("data-testid");

        //Assert
        save.Should().Be(3);
        exact.Should().Be("save-exact");
        regex.Should().Be(2);
        lower.Should().Be("save-lower");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task GetByRole_name_collapses_white_space_and_uses_aria_label(Browser browser)
    {
        //Arrange
        var (context, page) = await LocatorsAsync(browser);
        await using var owner = context;

        //Act
        var spaced = await page.GetByRole(AriaRole.Button, new() { Name = "Extra spaces", Exact = true }).GetAttributeAsync("data-testid");
        var spacedQuery = await page.GetByRole(AriaRole.Button, new() { Name = "  extra   SPACES " }).CountAsync();
        var icon = await page.GetByRole(AriaRole.Button, new() { Name = "Close panel" }).TextContentAsync();
        var byContent = await page.GetByRole(AriaRole.Button, new() { Name = "X", Exact = true }).CountAsync();

        //Assert
        spaced.Should().Be("spaced-name");
        spacedQuery.Should().Be(1);
        icon.Should().Be("X");
        byContent.Should().Be(0);
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task GetByRole_finds_headings_by_level_lists_tables_and_images(Browser browser)
    {
        //Arrange
        var (context, page) = await LocatorsAsync(browser);
        await using var owner = context;

        //Act
        var level1 = await page.GetByRole(AriaRole.Heading, new() { Level = 1 }).TextContentAsync();
        var level2 = await page.GetByRole(AriaRole.Heading, new() { Level = 2, Name = "Level two heading" }).GetAttributeAsync("data-testid");
        var level4 = await page.GetByRole(AriaRole.Heading, new() { Level = 4 }).TextContentAsync();
        var fruits = await page.GetByRole(AriaRole.List, new() { Name = "Fruits" }).GetByRole(AriaRole.Listitem).AllTextContentsAsync();
        var rows = await page.GetByRole(AriaRole.Table, new() { Name = "Scores" }).GetByRole(AriaRole.Row).CountAsync();
        var headers = await page.GetByRole(AriaRole.Table, new() { Name = "Scores" }).GetByRole(AriaRole.Columnheader).AllTextContentsAsync();
        var cell = await page.GetByRole(AriaRole.Row).Filter(new() { HasText = "Grace" }).GetByRole(AriaRole.Cell).Nth(1).TextContentAsync();
        var picture = await page.GetByRole(AriaRole.Img, new() { Name = "a blue square" }).GetAttributeAsync("data-testid");

        //Assert
        level1.Should().Be("Locators");
        level2.Should().Be("heading-2");
        level4.Should().Be("Level four heading");
        fruits.Should().Equal("Apple", "Banana", "Cherry");
        rows.Should().Be(4);
        headers.Should().Equal("Name", "Score");
        cell.Should().Be("9");
        picture.Should().Be("fixture-picture");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task GetByRole_leaves_hidden_elements_out_and_reports_disabled_ones(Browser browser)
    {
        //Arrange
        var (context, page) = await LocatorsAsync(browser);
        await using var owner = context;

        //Act
        var hidden = await page.GetByRole(AriaRole.Button, new() { Name = "Hidden by display" }).CountAsync();
        var invisible = await page.GetByRole(AriaRole.Button, new() { Name = "Hidden by visibility" }).CountAsync();
        var ariaHidden = await page.GetByRole(AriaRole.Paragraph).Filter(new() { HasText = "Hidden from assistive technology" }).CountAsync();
        var disabled = await page.GetByRole(AriaRole.Button, new() { Name = "Disabled action", Disabled = true }).CountAsync();
        var notDisabled = await page.GetByRole(AriaRole.Button, new() { Name = "Disabled action", Disabled = false }).CountAsync();
        var readOnly = await page.GetByRole(AriaRole.Textbox, new() { Name = "Read only field" }).GetAttributeAsync("data-testid");

        //Assert
        hidden.Should().Be(0);
        invisible.Should().Be(0);
        ariaHidden.Should().Be(0);
        disabled.Should().Be(1);
        notDisabled.Should().Be(0);
        readOnly.Should().Be("readonly-input");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task GetByRole_with_IncludeHidden_also_finds_hidden_elements(Browser browser)
    {
        //Arrange
        var (context, page) = await LocatorsAsync(browser);
        await using var owner = context;
        var hidden = page.GetByRole(AriaRole.Button, new() { Name = "Hidden by display", IncludeHidden = true });

        //Act
        Func<Task<int>> count = hidden.CountAsync;

        //Assert
        if (browser == Browser.Firefox)
        {
            await count.Should().ThrowAsync<PlayTestNotSupportedException>()
                .WithMessage("Finding elements by role including hidden ones is not supported on Firefox; this test cannot pass on Firefox.");
        }
        else
        {
            (await count()).Should().Be(1);
            (await page.GetByRole(AriaRole.Button, new() { Name = "Hidden by", IncludeHidden = true }).CountAsync()).Should().Be(2);
        }
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task GetByRole_states_follow_the_page(Browser browser)
    {
        //Arrange
        var (context, page) = await BrowserTest.OpenAsync(browser, "/forms", "Forms");
        await using var owner = context;
        var subscribe = page.GetByRole(AriaRole.Checkbox, new() { Name = "Subscribe to the newsletter" });

        //Act
        var uncheckedBefore = await page.GetByRole(AriaRole.Checkbox, new() { Name = "Subscribe to the newsletter", Checked = false }).CountAsync();
        await subscribe.CheckAsync();
        var checkedAfter = await page.GetByRole(AriaRole.Checkbox, new() { Name = "Subscribe to the newsletter", Checked = true }).CountAsync();
        var radios = await page.GetByRole(AriaRole.Group, new() { Name = "Plan" }).GetByRole(AriaRole.Radio).CountAsync();
        var password = await page.GetByRole(AriaRole.Textbox, new() { Name = "Password" }).GetAttributeAsync("data-testid");

        //Assert
        uncheckedBefore.Should().Be(1);
        checkedAfter.Should().Be(1);
        radios.Should().Be(3);
        password.Should().Be("password");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task GetByText_matches_substrings_exact_text_and_regular_expressions(Browser browser)
    {
        //Arrange
        var (context, page) = await LocatorsAsync(browser);
        await using var owner = context;

        //Act
        var substring = await page.GetByText("hello, PLAYTEST").GetAttributeAsync("data-testid");
        var exactMiss = await page.GetByText("hello, PLAYTEST", new() { Exact = true }).CountAsync();
        var exactHit = await page.GetByText("Hello, PlayTest", new() { Exact = true }).CountAsync();
        var regex = await page.GetByText(new Regex(@"Unique text \d+")).TextContentAsync();
        var nested = await page.GetByText("Nested bold text").GetAttributeAsync("data-testid");
        var inner = await page.GetByText("bold", new() { Exact = true }).EvaluateAsync<string>("e => e.tagName");
        var hiddenText = await page.GetByText("Hidden from assistive technology").CountAsync();

        //Assert
        substring.Should().Be("text-hello");
        exactMiss.Should().Be(0);
        exactHit.Should().Be(1);
        regex.Should().Be("Unique text 42");
        nested.Should().Be("text-nested");
        inner.Should().Be("STRONG");
        hiddenText.Should().Be(1);
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task GetByLabel_finds_inputs_labelled_four_ways(Browser browser)
    {
        //Arrange
        var (context, page) = await LocatorsAsync(browser);
        await using var owner = context;

        //Act
        var labelFor = await page.GetByLabel("First name").GetAttributeAsync("data-testid");
        var wrapping = await page.GetByLabel("Last name").GetAttributeAsync("data-testid");
        var ariaLabel = await page.GetByLabel("Search query").GetAttributeAsync("data-testid");
        var labelledBy = await page.GetByLabel("City").GetAttributeAsync("data-testid");
        var nonInput = await page.GetByLabel("Fruits").GetAttributeAsync("data-testid");
        var exact = await page.GetByLabel("first", new() { Exact = true }).CountAsync();
        var regex = await page.GetByLabel(new Regex("^Last")).CountAsync();

        //Assert
        labelFor.Should().Be("label-for");
        wrapping.Should().Be("label-wrapping");
        ariaLabel.Should().Be("label-aria");
        labelledBy.Should().Be("label-labelledby");
        nonInput.Should().Be("fruit-list");
        exact.Should().Be(0);
        regex.Should().Be(1);
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task GetByPlaceholder_GetByAltText_GetByTitle_and_GetByTestId_match_their_attributes(Browser browser)
    {
        //Arrange
        var (context, page) = await LocatorsAsync(browser);
        await using var owner = context;

        //Act
        var placeholder = await page.GetByPlaceholder("type a NICKNAME").GetAttributeAsync("data-testid");
        var placeholderExact = await page.GetByPlaceholder("type a nickname", new() { Exact = true }).CountAsync();
        var alt = await page.GetByAltText("a blue square").GetAttributeAsync("width");
        var altRegex = await page.GetByAltText(new Regex("orange circle$")).CountAsync();
        var title = await page.GetByTitle("A title attribute").TextContentAsync();
        var testId = await page.GetByTestId("by-test-id").TextContentAsync();
        var testIdCase = await page.GetByTestId("BY-TEST-ID").CountAsync();
        var testIdRegex = await page.GetByTestId(new Regex("^by-test")).CountAsync();

        //Assert
        placeholder.Should().Be("placeholder-input");
        placeholderExact.Should().Be(0);
        alt.Should().Be("64");
        altRegex.Should().Be(1);
        title.Should().Be("Text with a title");
        testId.Should().Be("Found by test id");
        testIdCase.Should().Be(0);
        testIdRegex.Should().Be(1);
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task Locator_takes_css_selectors_with_or_without_the_css_prefix(Browser browser)
    {
        //Arrange
        var (context, page) = await LocatorsAsync(browser);
        await using var owner = context;

        //Act
        var byId = await page.Locator("#css-target-id").TextContentAsync();
        var byClass = await page.Locator("css=div.css-target").GetAttributeAsync("id");
        var descendants = await page.Locator("[data-testid='names-section'] button").CountAsync();
        var list = await page.Locator("#css-target-id, [data-testid='by-test-id']").EvaluateAllAsync<string[]>("elements => elements.map(e => e.textContent)");
        Func<Task> otherEngine = () => page.Locator("text=Hello").CountAsync();
        Func<Task> invalid = () => page.Locator("div[").CountAsync();

        //Assert
        byId.Should().Be("Found by CSS");
        byClass.Should().Be("css-target-id");
        descendants.Should().Be(5);
        list.Should().Equal("Found by test id", "Found by CSS");
        await otherEngine.Should().ThrowAsync<PlayTestException>().WithMessage("*not a CSS selector*");
        await invalid.Should().ThrowAsync<PlayTestException>().WithMessage("*not a valid CSS selector*");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task Several_matches_break_strict_mode_at_once_until_First_Last_or_Nth_picks_one(Browser browser)
    {
        //Arrange
        var (context, page) = await LocatorsAsync(browser);
        await using var owner = context;
        var duplicates = page.GetByRole(AriaRole.Button, new() { Name = "Duplicate" });
        var clock = System.Diagnostics.Stopwatch.StartNew();

        //Act
        Func<Task> click = () => duplicates.ClickAsync(new() { Timeout = 10000 });
        var thrown = await click.Should().ThrowAsync<PlayTestException>();
        var elapsed = clock.Elapsed;
        var first = await duplicates.First.GetAttributeAsync("data-testid");
        var last = await duplicates.Last.GetAttributeAsync("data-testid");
        var second = await duplicates.Nth(1).GetAttributeAsync("data-testid");
        var fromEnd = await duplicates.Nth(-2).GetAttributeAsync("data-testid");
        var none = await duplicates.Nth(7).CountAsync();

        //Assert
        thrown.Which.Message.Should().Contain("strict mode violation");
        thrown.Which.Message.Should().Contain("GetByRole(AriaRole.Button, new() { Name = \"Duplicate\" })");
        thrown.Which.Message.Should().Contain("3 elements");
        thrown.Which.Message.Should().Contain("1) <button data-testid=\"duplicate-1\"");
        thrown.Which.Message.Should().Contain("3) <button data-testid=\"duplicate-3\"");
        elapsed.Should().BeLessThan(TimeSpan.FromSeconds(8));
        first.Should().Be("duplicate-1");
        last.Should().Be("duplicate-3");
        second.Should().Be("duplicate-2");
        fromEnd.Should().Be("duplicate-2");
        none.Should().Be(0);
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task Filter_by_text_child_and_visibility_picks_elements(Browser browser)
    {
        //Arrange
        var (context, page) = await LocatorsAsync(browser);
        await using var owner = context;
        var cards = page.GetByRole(AriaRole.List, new() { Name = "Products" }).GetByRole(AriaRole.Listitem);

        //Act
        var all = await cards.CountAsync();
        var banana = await cards.Filter(new() { HasText = "banana" }).GetByRole(AriaRole.Heading).TextContentAsync();
        var cherry = await cards.Filter(new() { Has = page.GetByRole(AriaRole.Heading, new() { Name = "Cherry" }) }).GetByRole(AriaRole.Paragraph).TextContentAsync();
        var prices = await cards.Filter(new() { HasTextRegex = new Regex(@"Price [13]\.00") }).CountAsync();
        var notApple = await cards.Filter(new() { HasNotText = "Apple" }).CountAsync();
        var notCheap = await cards.Filter(new() { HasNot = page.GetByText("Price 0.50") }).CountAsync();
        var hiddenButtons = await page.Locator("button").Filter(new() { HasText = "Hidden by" }).CountAsync();
        var visibleHidden = await page.Locator("button").Filter(new() { HasText = "Hidden by", Visible = true }).CountAsync();
        var visibleProperty = await page.Locator("button").Filter(new() { HasText = "Hidden by" }).Visible.CountAsync();
        var invisible = await page.Locator("button").Filter(new() { HasText = "Hidden by", Visible = false }).CountAsync();

        //Assert
        all.Should().Be(3);
        banana.Should().Be("Banana");
        cherry.Should().Be("Price 3.00");
        prices.Should().Be(2);
        notApple.Should().Be(2);
        notCheap.Should().Be(2);
        hiddenButtons.Should().Be(2);
        visibleHidden.Should().Be(0);
        visibleProperty.Should().Be(0);
        invisible.Should().Be(2);
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task And_Or_chaining_and_Within_combine_locators(Browser browser)
    {
        //Arrange
        var (context, page) = await LocatorsAsync(browser);
        await using var owner = context;

        //Act
        var and = await page.GetByRole(AriaRole.Button).And(page.GetByTestId("save-as")).TextContentAsync();
        var or = await page.GetByTestId("no-such-element").Or(page.GetByTestId("save-exact")).TextContentAsync();
        var orBoth = await page.GetByTestId("save-as").Or(page.GetByTestId("save-exact")).AllTextContentsAsync();
        var chained = await page.GetByTestId("css-section").Locator(page.GetByText("Found by CSS")).CountAsync();
        var scoped = await page.GetByTestId("css-section").GetByTestId("by-test-id").TextContentAsync();
        var outOfScope = await page.GetByTestId("names-section").GetByTestId("by-test-id").CountAsync();
        var cssChain = await page.Locator("[data-testid='duplicates-section']").Locator("button").CountAsync();
        var secondCells = await page.GetByRole(AriaRole.Cell).Nth(1).Within(page.GetByRole(AriaRole.Row)).AllTextContentsAsync();

        //Assert
        and.Should().Be("Save as");
        or.Should().Be("Save");
        orBoth.Should().Equal("Save", "Save as");
        chained.Should().Be(1);
        scoped.Should().Be("Found by test id");
        outOfScope.Should().Be(0);
        cssChain.Should().Be(6);
        secondCells.Should().Equal("10", "9", "8");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task Locators_reach_into_an_open_shadow_root(Browser browser)
    {
        //Arrange
        var (context, page) = await LocatorsAsync(browser);
        await using var owner = context;

        //Act
        await page.GetByRole(AriaRole.Button, new() { Name = "Shadow button" }).ClickAsync();
        var byTestId = await page.GetByTestId("shadow-button").TextContentAsync();
        var byCss = await page.Locator("[data-testid='shadow-text']").TextContentAsync();
        var byText = await page.GetByText("Text inside the shadow root").GetAttributeAsync("data-testid");
        var fromHost = await page.GetByTestId("shadow-host").Locator("button").CountAsync();

        //Assert
        await Expect(page.GetByTestId("locators-status")).ToHaveTextAsync("Clicked: Shadow button");
        byTestId.Should().Be("Shadow button");
        byCss.Should().Be(" Text inside the shadow root");
        byText.Should().Be("shadow-text");
        fromHost.Should().Be(1);
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task Locators_are_lazy_and_resolve_again_on_every_use(Browser browser)
    {
        //Arrange
        var (context, page) = await BrowserTest.OpenAsync(browser, "/actions", "Actions");
        await using var owner = context;
        var later = page.GetByRole(AriaRole.Button, new() { Name = "Appeared later" });
        var countBefore = await later.CountAsync();

        //Act
        await Expect(later).ToBeVisibleAsync();
        var countAfter = await later.CountAsync();

        //Assert
        countBefore.Should().Be(0);
        countAfter.Should().Be(1);
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task Describe_names_the_locator_in_messages_and_keeps_its_query(Browser browser)
    {
        //Arrange
        var (context, page) = await LocatorsAsync(browser);
        await using var owner = context;
        var save = page.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).Describe("the Save button");

        //Act
        var testId = await save.GetAttributeAsync("data-testid");
        Func<Task> missing = () => page.GetByTestId("no-such-element").Describe("the missing thing").ClickAsync(new() { Timeout = 300 });

        //Assert
        save.Description.Should().Be("the Save button");
        page.GetByTestId("x").Description.Should().BeNull();
        testId.Should().Be("save-exact");
        (await missing.Should().ThrowAsync<TimeoutException>()).Which.Message.Should().Contain("the missing thing");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task Counts_and_lists_read_every_match(Browser browser)
    {
        //Arrange
        var (context, page) = await LocatorsAsync(browser);
        await using var owner = context;
        var fruits = page.GetByTestId("fruit-list").GetByRole(AriaRole.Listitem);

        //Act
        var all = await fruits.AllAsync();
        var texts = await fruits.AllTextContentsAsync();
        var innerTexts = await fruits.AllInnerTextsAsync();
        var secondText = await all[1].TextContentAsync();
        var none = await page.GetByTestId("no-such-element").AllTextContentsAsync();

        //Assert
        all.Count.Should().Be(3);
        texts.Should().Equal("Apple", "Banana", "Cherry");
        innerTexts.Should().Equal("Apple", "Banana", "Cherry");
        secondText.Should().Be("Banana");
        none.Should().BeEmpty();
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task Read_methods_return_text_markup_attributes_and_states(Browser browser)
    {
        //Arrange
        var (context, page) = await LocatorsAsync(browser);
        await using var owner = context;
        var nested = page.GetByTestId("text-nested");

        //Act
        var text = await nested.TextContentAsync();
        var inner = await nested.InnerTextAsync();
        var html = await nested.InnerHTMLAsync();
        var alt = await page.GetByTestId("fixture-picture").GetAttributeAsync("alt");
        var absent = await page.GetByTestId("fixture-picture").GetAttributeAsync("no-such-attribute");
        var visible = await nested.IsVisibleAsync();
        var hiddenVisible = await page.GetByTestId("hidden-display").IsVisibleAsync();
        var invisibleHidden = await page.GetByTestId("hidden-visibility").IsHiddenAsync();
        var missingHidden = await page.GetByTestId("no-such-element").IsHiddenAsync();
        var zeroSize = await page.GetByTestId("zero-size").IsVisibleAsync();
        var disabled = await page.GetByTestId("disabled-button").IsDisabledAsync();
        var enabled = await page.GetByTestId("save-exact").IsEnabledAsync();
        var readOnly = await page.GetByTestId("readonly-input").IsEditableAsync();
        var value = await page.GetByTestId("readonly-input").InputValueAsync();
        var editable = await page.GetByTestId("label-for").IsEditableAsync();
        Func<Task> notInput = () => nested.InputValueAsync();

        //Assert
        text.Should().Be("Nested bold text");
        inner.Should().Be("Nested bold text");
        html.Should().Contain("<strong>bold</strong>");
        alt.Should().Be("Fixture picture: a blue square with an orange circle");
        absent.Should().BeNull();
        visible.Should().BeTrue();
        hiddenVisible.Should().BeFalse();
        invisibleHidden.Should().BeTrue();
        missingHidden.Should().BeTrue();
        zeroSize.Should().BeTrue();
        disabled.Should().BeTrue();
        enabled.Should().BeTrue();
        readOnly.Should().BeFalse();
        value.Should().Be("Read only value");
        editable.Should().BeTrue();
        await notInput.Should().ThrowAsync<PlayTestException>().WithMessage("Not an <input>*");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task A_read_waits_for_its_element_and_times_out_with_a_call_log(Browser browser)
    {
        //Arrange
        var (context, page) = await BrowserTest.OpenAsync(browser, "/actions", "Actions");
        await using var owner = context;

        //Act
        var later = await page.GetByTestId("appears-later").TextContentAsync();
        Func<Task> missing = () => page.GetByTestId("no-such-element").TextContentAsync(new() { Timeout = 400 });

        //Assert
        later.Should().Be("Appeared later");
        var thrown = await missing.Should().ThrowAsync<TimeoutException>();
        thrown.Which.Message.Should().Contain("Timeout 400ms exceeded.");
        thrown.Which.Message.Should().Contain("Call log:");
        thrown.Which.Message.Should().Contain("waiting for GetByTestId(\"no-such-element\")");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task EvaluateAsync_and_EvaluateAllAsync_pass_the_elements_to_the_authors_function(Browser browser)
    {
        //Arrange
        var (context, page) = await LocatorsAsync(browser);
        await using var owner = context;

        //Act
        var tag = await page.GetByTestId("text-hello").EvaluateAsync<string>("element => element.tagName");
        var withArgument = await page.GetByTestId("text-hello").EvaluateAsync<string>("(element, suffix) => element.textContent + suffix", "!");
        var json = await page.GetByTestId("text-hello").EvaluateAsync("element => ({ id: element.dataset.testid })");
        var count = await page.GetByRole(AriaRole.Button, new() { Name = "Duplicate" }).EvaluateAllAsync<int>("elements => elements.length");
        var empty = await page.GetByTestId("no-such-element").EvaluateAllAsync<int>("elements => elements.length");
        var texts = await page.GetByTestId("fruit-list").GetByRole(AriaRole.Listitem).EvaluateAllAsync<string[]>("(items, prefix) => items.map(i => prefix + i.textContent)", "-");

        //Assert
        tag.Should().Be("P");
        withArgument.Should().Be("Hello, PlayTest!");
        json.Value.GetProperty("id").GetString().Should().Be("text-hello");
        count.Should().Be(3);
        empty.Should().Be(0);
        texts.Should().Equal("-Apple", "-Banana", "-Cherry");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task WaitForAsync_waits_for_each_state(Browser browser)
    {
        //Arrange
        var (context, page) = await BrowserTest.OpenAsync(browser, "/actions", "Actions");
        await using var owner = context;

        //Act
        await page.GetByTestId("appears-later").WaitForAsync();
        await page.GetByTestId("overlay").WaitForAsync(new() { State = WaitForSelectorState.Detached });
        await page.GetByTestId("no-such-element").WaitForAsync(new() { State = WaitForSelectorState.Hidden });
        await page.GetByTestId("far-button").WaitForAsync(new() { State = WaitForSelectorState.Attached });
        Func<Task> neverVisible = () => page.GetByTestId("no-such-element").WaitForAsync(new() { Timeout = 300 });

        //Assert
        (await page.GetByTestId("overlay").CountAsync()).Should().Be(0);
        await neverVisible.Should().ThrowAsync<TimeoutException>();
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task WaitForFunctionAsync_waits_until_the_authors_function_is_truthy(Browser browser)
    {
        //Arrange
        var (context, page) = await BrowserTest.OpenAsync(browser, "/actions", "Actions");
        await using var owner = context;

        //Act
        await page.GetByTestId("enabled-later").WaitForFunctionAsync("button => !button.disabled");
        Func<Task> never = () => page.GetByTestId("click-button").WaitForFunctionAsync("button => button.disabled", null, new() { Timeout = 300 });

        //Assert
        (await page.GetByTestId("enabled-later").IsEnabledAsync()).Should().BeTrue();
        await never.Should().ThrowAsync<TimeoutException>();
    }

    [Fact]
    public async Task SetTestIdAttribute_changes_the_attribute_of_new_locators()
    {
        //Arrange
        using var playTest = await PlayTest.CreateAsync();
        await using var browser = await playTest.Chromium.LaunchAsync(SharedBrowsers.LaunchOptions(Browser.Chrome));
        var page = await browser.NewPageAsync();
        await page.GotoAsync(await BrowserTest.SiteUrlAsync("/locators"));
        await BrowserTest.WaitForTitleAsync(page, "Locators - PlayTest Site");
        var before = page.GetByTestId("Close panel");

        //Act
        playTest.Selectors.SetTestIdAttribute("aria-label");
        var after = page.GetByTestId("Close panel");

        //Assert
        (await before.CountAsync()).Should().Be(0);
        (await after.TextContentAsync()).Should().Be("X");
    }
}
