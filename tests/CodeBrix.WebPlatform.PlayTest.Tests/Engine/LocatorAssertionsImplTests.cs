using System;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Tests.Support;
using SilverAssertions;
using Xunit;
using static CodeBrix.WebPlatform.PlayTest.Assertions;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Engine;

/// <summary>Every locator assertion: met at once, met after the page changes (the delayed fixtures), and failing at its time limit.</summary>
[Trait("Category", "Integration")]
public class LocatorAssertionsImplTests
{
    private static Task<(CodeBrix.WebPlatform.PlayTest.Engine.BrowserContextImpl Context, CodeBrix.WebPlatform.PlayTest.Engine.PageImpl Page)> LocatorsAsync(Browser browser)
        => BrowserTest.OpenAsync(browser, "/locators", "Locators");

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task Text_assertions_take_strings_regular_expressions_lists_and_options(Browser browser)
    {
        //Arrange
        var (context, page) = await LocatorsAsync(browser);
        await using var owner = context;
        var hello = page.GetByTestId("text-hello");
        var fruits = page.GetByRole(AriaRole.List, new() { Name = "Fruits" }).GetByRole(AriaRole.Listitem);

        //Act
        await Expect(hello).ToHaveTextAsync("Hello, PlayTest");
        await Expect(hello).ToHaveTextAsync("  Hello,   PlayTest ");
        await Expect(hello).ToHaveTextAsync(new Regex("^Hello, \\w+$"));
        await Expect(hello).ToHaveTextAsync("HELLO, PLAYTEST", new() { IgnoreCase = true });
        await Expect(hello).ToHaveTextAsync(new Regex("^hello"), new() { IgnoreCase = true });
        await Expect(hello).ToContainTextAsync("PlayTest");
        await Expect(hello).ToContainTextAsync(new Regex("Play[Tt]est"));
        await Expect(hello).ToContainTextAsync("hello", new() { IgnoreCase = true, UseInnerText = true });
        await Expect(hello).Not.ToHaveTextAsync("Hello");
        await Expect(hello).Not.ToContainTextAsync("Goodbye");
        await Expect(fruits).ToHaveTextAsync(new[] { "Apple", "Banana", "Cherry" });
        await Expect(fruits).ToHaveTextAsync(new[] { new Regex("^A"), new Regex("^B"), new Regex("^C") });
        await Expect(fruits).ToContainTextAsync(new[] { "Ban", "Che" });
        await Expect(fruits).ToContainTextAsync(new[] { new Regex("pp"), new Regex("err") });
        await Expect(fruits).Not.ToHaveTextAsync(new[] { "Apple", "Banana" });
        await Expect(fruits).Not.ToContainTextAsync(new[] { "Che", "Ban" });
        await Expect(page.GetByTestId("text-nested")).ToHaveTextAsync("Nested bold text", new() { UseInnerText = true });

        //Assert
        (await hello.TextContentAsync()).Should().Be("Hello, PlayTest");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task Attribute_class_id_and_css_assertions_take_regular_expressions_and_lists(Browser browser)
    {
        //Arrange
        var (context, page) = await LocatorsAsync(browser);
        await using var owner = context;
        var target = page.Locator(".css-target");
        var save = page.GetByTestId("save-exact");

        //Act
        await Expect(target).ToHaveIdAsync("css-target-id");
        await Expect(target).ToHaveIdAsync(new Regex("^css-target"));
        await Expect(target).ToHaveClassAsync("css-target");
        await Expect(target).ToHaveClassAsync(new Regex("css-"));
        await Expect(page.Locator("#css-target-id, [data-testid='by-test-id']")).ToHaveClassAsync(new[] { "", "css-target" });
        await Expect(save).ToContainClassAsync("rounded-md");
        await Expect(save).ToContainClassAsync("text-sm rounded-md");
        await Expect(page.Locator("[data-testid='save-exact'], [data-testid='save-as']")).ToContainClassAsync(new[] { "rounded-md", "bg-sky-700" });
        await Expect(save).Not.ToContainClassAsync("hidden");
        await Expect(save).Not.ToHaveClassAsync("rounded-md");
        await Expect(save).ToHaveAttributeAsync("data-testid", "save-exact");
        await Expect(save).ToHaveAttributeAsync("data-testid", new Regex("^save-"));
        await Expect(save).ToHaveAttributeAsync("data-testid", "SAVE-EXACT", new() { IgnoreCase = true });
        await Expect(save).Not.ToHaveAttributeAsync("data-testid", "save-as");
        await Expect(save).ToHaveCSSAsync("cursor", new Regex("^(default|pointer)$"));
        await Expect(page.GetByTestId("hidden-display")).ToHaveCSSAsync("display", "none");

        //Assert
        (await save.GetAttributeAsync("class")).Should().Contain("rounded-md");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task State_and_count_assertions_take_their_options_and_Not(Browser browser)
    {
        //Arrange
        var (context, page) = await LocatorsAsync(browser);
        await using var owner = context;

        //Act
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Duplicate" })).ToHaveCountAsync(3);
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Duplicate" })).Not.ToHaveCountAsync(2);
        await Expect(page.GetByTestId("disabled-button")).ToBeDisabledAsync();
        await Expect(page.GetByTestId("disabled-button")).Not.ToBeEnabledAsync();
        await Expect(page.GetByTestId("disabled-button")).ToBeEnabledAsync(new() { Enabled = false });
        await Expect(page.GetByTestId("save-exact")).ToBeEnabledAsync();
        await Expect(page.GetByTestId("readonly-input")).ToBeEditableAsync(new() { Editable = false });
        await Expect(page.GetByTestId("label-for")).ToBeEditableAsync();
        await Expect(page.GetByTestId("hidden-display")).ToBeVisibleAsync(new() { Visible = false });
        await Expect(page.GetByTestId("hidden-display")).ToBeHiddenAsync();
        await Expect(page.GetByTestId("hidden-display")).ToBeAttachedAsync();
        await Expect(page.GetByTestId("hidden-visibility")).Not.ToBeVisibleAsync();
        await Expect(page.GetByTestId("no-such-element")).ToBeAttachedAsync(new() { Attached = false });
        await Expect(page.GetByTestId("no-such-element")).Not.ToBeAttachedAsync();
        await Expect(page.GetByTestId("no-such-element")).ToBeHiddenAsync();
        await Expect(page.GetByTestId("no-such-element")).Not.ToBeVisibleAsync();
        await Expect(page.GetByTestId("label-for")).ToBeEmptyAsync();
        await Expect(page.GetByTestId("text-hello")).Not.ToBeEmptyAsync();
        await Expect(page.GetByTestId("text-hello")).ToBeInViewportAsync(new() { Ratio = 1 });
        await Expect(page.GetByTestId("text-hello")).ToBeVisibleAsync();

        //Assert
        (await page.GetByTestId("text-hello").IsVisibleAsync()).Should().BeTrue();
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task Value_checked_focus_and_property_assertions_follow_the_controls(Browser browser)
    {
        //Arrange
        var (context, page) = await BrowserTest.OpenAsync(browser, "/forms", "Forms");
        await using var owner = context;
        var subscribe = page.GetByTestId("subscribe");
        var country = page.GetByTestId("country");

        //Act
        await Expect(subscribe).Not.ToBeCheckedAsync();
        await Expect(subscribe).ToBeCheckedAsync(new() { Checked = false });
        await subscribe.CheckAsync();
        await Expect(subscribe).ToBeCheckedAsync();
        await Expect(subscribe).ToHaveJSPropertyAsync("checked", true);
        await Expect(subscribe).Not.ToHaveJSPropertyAsync("checked", false);
        await page.GetByRole(AriaRole.Button, new() { Name = "Make indeterminate" }).ClickAsync();
        await Expect(page.GetByTestId("terms")).ToBeCheckedAsync(new() { Indeterminate = true });
        await Expect(country).ToHaveValueAsync("no");
        await country.SelectOptionAsync("se");
        await Expect(country).ToHaveValueAsync(new Regex("^s"));
        await Expect(country).ToHaveJSPropertyAsync("value", "se");
        await page.GetByTestId("toppings").SelectOptionAsync(new[] { "cheese", "olives" });
        await Expect(page.GetByTestId("toppings")).ToHaveValuesAsync(new[] { "cheese", "olives" });
        await Expect(page.GetByTestId("toppings")).ToHaveValuesAsync(new[] { new Regex("^ch"), new Regex("^ol") });
        await Expect(page.GetByTestId("toppings")).Not.ToHaveValuesAsync(new[] { "cheese" });
        await page.GetByTestId("email").FocusAsync();
        await Expect(page.GetByTestId("email")).ToBeFocusedAsync();
        await Expect(page.GetByTestId("full-name")).Not.ToBeFocusedAsync();

        //Assert
        (await country.InputValueAsync()).Should().Be("se");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task Accessibility_assertions_read_the_browsers_name_role_and_description(Browser browser)
    {
        //Arrange
        var (context, page) = await LocatorsAsync(browser);
        await using var owner = context;
        var icon = page.GetByTestId("icon-button");

        //Act
        await Expect(icon).ToHaveRoleAsync(AriaRole.Button);
        await Expect(icon).Not.ToHaveRoleAsync(AriaRole.Link);
        await Expect(page.GetByTestId("heading-3")).ToHaveRoleAsync(AriaRole.Heading);
        await Expect(icon).ToHaveAccessibleNameAsync("Close panel");
        await Expect(page.GetByTestId("spaced-name")).ToHaveAccessibleNameAsync("Extra spaces");
        await Expect(icon).Not.ToHaveAccessibleNameAsync("X");
        Func<Task> regexName = () => Expect(icon).ToHaveAccessibleNameAsync(new Regex("close", RegexOptions.IgnoreCase));
        Func<Task> anyCase = () => Expect(icon).ToHaveAccessibleNameAsync("CLOSE PANEL", new() { IgnoreCase = true });
        Func<Task> description = () => Expect(page.GetByTestId("title-span")).ToHaveAccessibleDescriptionAsync("A title attribute");

        //Assert
        if (browser == Browser.Firefox)
        {
            const string message = "Reading an element's accessible name, description or role is not supported on Firefox; this test cannot pass on Firefox.";
            await regexName.Should().ThrowAsync<PlayTestNotSupportedException>().WithMessage(message);
            await anyCase.Should().ThrowAsync<PlayTestNotSupportedException>().WithMessage(message);
            await description.Should().ThrowAsync<PlayTestNotSupportedException>().WithMessage(message);
        }
        else
        {
            await regexName();
            await anyCase();
            await description();
        }
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task ToHaveAccessibleErrorMessageAsync_reads_the_invalid_fields_message(Browser browser)
    {
        //Arrange
        var (context, page) = await BrowserTest.OpenAsync(browser, "/forms", "Forms");
        await using var owner = context;
        var fullName = page.GetByLabel("Full name");
        await Expect(fullName).ToHaveAccessibleErrorMessageAsync("");

        //Act
        await page.GetByRole(AriaRole.Button, new() { Name = "Submit" }).ClickAsync();

        //Assert
        await Expect(fullName).ToHaveAccessibleErrorMessageAsync("Enter your full name.");
        await Expect(fullName).ToHaveAccessibleErrorMessageAsync(new Regex("full name"));
        await Expect(fullName).ToHaveAccessibleErrorMessageAsync("ENTER YOUR FULL NAME.", new() { IgnoreCase = true });
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task Assertions_retry_until_the_page_catches_up(Browser browser)
    {
        //Arrange
        var (context, page) = await BrowserTest.OpenAsync(browser, "/actions", "Actions");
        await using var owner = context;

        //Act
        await Expect(page.GetByTestId("appears-later")).ToBeVisibleAsync();
        await Expect(page.GetByTestId("enabled-later")).ToBeEnabledAsync();
        await Expect(page.GetByTestId("overlay")).Not.ToBeAttachedAsync();
        await Expect(page.GetByTestId("actions-log")).ToContainTextAsync("Timers done");
        await Expect(page.GetByTestId("moving-button")).ToBeInViewportAsync();

        //Assert
        (await page.GetByTestId("overlay").CountAsync()).Should().Be(0);
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task A_failed_assertion_says_what_it_expected_what_it_saw_and_how_long_it_waited(Browser browser)
    {
        //Arrange
        var (context, page) = await LocatorsAsync(browser);
        await using var owner = context;
        var hello = page.GetByTestId("text-hello");
        var clock = System.Diagnostics.Stopwatch.StartNew();

        //Act
        Func<Task> wrongText = () => Expect(hello, "The greeting is wrong").ToHaveTextAsync("Goodbye", new() { Timeout = 2000 });
        var thrown = await wrongText.Should().ThrowAsync<PlayTestAssertionException>();
        var elapsed = clock.Elapsed;
        Func<Task> missing = () => Expect(page.GetByTestId("no-such-element")).Not.ToHaveTextAsync("x", new() { Timeout = 300 });
        Func<Task> notVisible = () => Expect(hello).Not.ToBeVisibleAsync(new() { Timeout = 300 });

        //Assert
        thrown.Which.Message.Should().StartWith("The greeting is wrong");
        thrown.Which.Message.Should().Contain("Locator expected to have text \"Goodbye\"");
        thrown.Which.Message.Should().Contain("Locator: GetByTestId(\"text-hello\")");
        thrown.Which.Message.Should().Contain("Last seen: \"Hello, PlayTest\"");
        thrown.Which.Message.Should().Contain("Timeout: 2000 ms");
        thrown.Which.Message.Should().Contain("Call log:");
        thrown.Which.Message.Should().Contain("Expect \"ToHaveTextAsync\" with timeout 2000ms");
        elapsed.Should().BeGreaterThanOrEqualTo(TimeSpan.FromMilliseconds(1950));
        (await missing.Should().ThrowAsync<PlayTestAssertionException>()).Which.Message.Should().Contain("expected not to have text");
        (await notVisible.Should().ThrowAsync<PlayTestAssertionException>()).Which.Message.Should().Contain("Locator expected not to be visible");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task An_assertion_on_several_elements_breaks_strict_mode_at_once(Browser browser)
    {
        //Arrange
        var (context, page) = await LocatorsAsync(browser);
        await using var owner = context;
        var clock = System.Diagnostics.Stopwatch.StartNew();

        //Act
        Func<Task> several = () => Expect(page.GetByRole(AriaRole.Button, new() { Name = "Duplicate" })).ToHaveTextAsync("Duplicate", new() { Timeout = 10000 });

        //Assert
        var thrown = await several.Should().ThrowAsync<PlayTestException>();
        thrown.Which.Should().NotBeOfType<PlayTestAssertionException>();
        thrown.Which.Message.Should().Contain("strict mode violation");
        clock.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(8));
    }
}

/// <summary>The page assertions: title and address.</summary>
[Trait("Category", "Integration")]
public class PageAssertionsImplTests
{
    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task Page_assertions_take_strings_regular_expressions_options_and_Not(Browser browser)
    {
        //Arrange
        var (context, page) = await BrowserTest.OpenAsync(browser, "/locators", "Locators");
        await using var owner = context;
        var url = await BrowserTest.SiteUrlAsync("/locators");

        //Act
        await Expect(page).ToHaveTitleAsync("Locators - PlayTest Site");
        await Expect(page).ToHaveTitleAsync(new Regex("^Locators - "));
        await Expect(page).Not.ToHaveTitleAsync("Home - PlayTest Site");
        await Expect(page).ToHaveURLAsync(url);
        await Expect(page).ToHaveURLAsync(new Regex("/locators$"));
        await Expect(page).ToHaveURLAsync(url.ToUpperInvariant(), new() { IgnoreCase = true });
        await Expect(page).Not.ToHaveURLAsync(new Regex("/forms$"));

        //Assert
        (await page.TitleAsync()).Should().Be("Locators - PlayTest Site");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task Page_assertions_wait_for_a_redirect_and_fail_with_a_message(Browser browser)
    {
        //Arrange
        var (context, page) = await BrowserTest.NewPageAsync(browser, new BrowserNewContextOptions { BaseURL = await BrowserTest.SiteUrlAsync("") });
        await using var owner = context;

        //Act
        await page.GotoAsync("/redirect");
        await Expect(page).ToHaveURLAsync("/redirected");
        await Expect(page).ToHaveTitleAsync("Redirected - PlayTest Site");
        Func<Task> wrong = () => Expect(page, "Still redirecting?").ToHaveURLAsync("/nowhere", new() { Timeout = 300 });

        //Assert
        var thrown = await wrong.Should().ThrowAsync<PlayTestAssertionException>();
        thrown.Which.Message.Should().StartWith("Still redirecting?");
        thrown.Which.Message.Should().Contain("Page expected to have URL");
        thrown.Which.Message.Should().Contain("/redirected");
    }
}
