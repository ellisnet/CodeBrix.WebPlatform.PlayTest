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
/// The retrying assertions in their less common forms - regular expressions, lists, options and Not - and waiting for
/// an element's state with WaitForAsync, on the Locators and Actions pages.
/// </summary>
[Collection(GalleryCollection.Name)]
public sealed class AssertionTests(GalleryFixture fixture) : ApplicationTests(fixture)
{
    [Fact]
    public async Task Text_assertions_take_strings_regular_expressions_lists_and_options()
    {
        await Page.GotoAsync("/locators");
        var hello = Id("text-hello");

        await Expect(hello).ToHaveTextAsync(new Regex("^Hello, \\w+$"));
        await Expect(hello).ToHaveTextAsync("HELLO, GALLERY", new() { IgnoreCase = true });
        await Expect(hello).ToContainTextAsync("gallery");
        await Expect(hello).ToContainTextAsync(new Regex("gal+ery"));
        await Expect(hello).ToContainTextAsync("Hello", new() { UseInnerText = true });
        await Expect(hello).Not.ToHaveTextAsync("Hello");
        await Expect(hello).Not.ToContainTextAsync("Goodbye");
        await Expect(Page.GetByRole(AriaRole.List, new() { Name = "Fruits" }).GetByRole(AriaRole.Listitem))
            .ToHaveTextAsync(new[] { new Regex("^A"), new Regex("^B"), new Regex("^C") });
        await Expect(Page.GetByRole(AriaRole.List, new() { Name = "Fruits" }).GetByRole(AriaRole.Listitem))
            .ToContainTextAsync(new[] { new Regex("pp"), new Regex("err") });
    }

    [Fact]
    public async Task Attribute_class_id_and_css_assertions_take_regular_expressions_and_lists()
    {
        await Page.GotoAsync("/locators");
        var target = Page.Locator(".css-target");
        var save = Id("save-exact");

        await Expect(target).ToHaveIdAsync(new Regex("^css-target"));
        await Expect(target).ToHaveClassAsync(new Regex("css-"));
        await Expect(Page.Locator("#css-target-id, [data-testid='by-test-id']")).ToHaveClassAsync(new[] { "", "css-target" });
        await Expect(save).ToContainClassAsync("rounded-md");
        await Expect(save).ToContainClassAsync("text-sm rounded-md");
        await Expect(Page.Locator("[data-testid='save-exact'], [data-testid='save-as']")).ToContainClassAsync(new[] { "rounded-md", "bg-sky-700" });
        await Expect(save).Not.ToContainClassAsync("hidden");
        await Expect(save).ToHaveAttributeAsync("data-testid", new Regex("^save-"));
        await Expect(save).Not.ToHaveAttributeAsync("data-testid", "save-as");
        await Expect(save).ToHaveCSSAsync("cursor", new Regex("^(default|pointer)$"));
        await Expect(Id("hidden-display")).ToHaveCSSAsync("display", "none");
    }

    [Fact]
    public async Task Role_name_count_and_state_assertions_take_options_and_Not()
    {
        await Page.GotoAsync("/locators");

        await Expect(Id("icon-button")).ToHaveRoleAsync(AriaRole.Button);
        await Expect(Id("icon-button")).ToHaveAccessibleNameAsync(new Regex("close", RegexOptions.IgnoreCase));
        await Expect(Id("icon-button")).ToHaveAccessibleNameAsync("CLOSE PANEL", new() { IgnoreCase = true });
        await Expect(Page.GetByRole(AriaRole.Button, new() { Name = "Duplicate" })).Not.ToHaveCountAsync(2);
        await Expect(Id("disabled-button")).Not.ToBeEnabledAsync();
        await Expect(Id("disabled-button")).ToBeEnabledAsync(new() { Enabled = false });
        await Expect(Id("readonly-input")).ToBeEditableAsync(new() { Editable = false });
        await Expect(Id("hidden-display")).ToBeVisibleAsync(new() { Visible = false });
        await Expect(Id("no-such-element")).ToBeAttachedAsync(new() { Attached = false });
        await Expect(Id("label-for")).ToBeEmptyAsync();
        await Expect(Id("text-hello")).Not.ToBeEmptyAsync();
        await Expect(Id("text-hello")).ToBeInViewportAsync(new() { Ratio = 1 });
    }

    [Fact]
    public async Task Page_assertions_take_regular_expressions_options_and_Not()
    {
        await Page.GotoAsync("/locators");

        await Expect(Page).ToHaveTitleAsync(new Regex("^Locators - "));
        await Expect(Page).Not.ToHaveTitleAsync("Home - Control Gallery");
        await Expect(Page).ToHaveURLAsync(new Regex("/locators$"));
        await Expect(Page).ToHaveURLAsync((BaseUrl + "/LOCATORS").ToUpperInvariant(), new() { IgnoreCase = true });
        await Expect(Page).Not.ToHaveURLAsync(new Regex("/forms$"));
        (await Page.TitleAsync()).Should().Be("Locators - Control Gallery");
    }

    [Fact]
    public async Task WaitForAsync_waits_for_an_element_to_appear_and_to_go()
    {
        await Page.GotoAsync("/actions");

        await Id("appears-later").WaitForAsync();
        (await Id("appears-later").IsVisibleAsync()).Should().BeTrue();

        await Id("overlay").WaitForAsync(new() { State = WaitForSelectorState.Detached });
        await Id("hidden-display-nowhere").WaitForAsync(new() { State = WaitForSelectorState.Hidden });
        await Id("far-button").WaitForAsync(new() { State = WaitForSelectorState.Attached });
        await Expect(Id("overlay")).Not.ToBeAttachedAsync();
    }

    [Fact]
    public async Task A_described_locator_keeps_its_description()
    {
        await Page.GotoAsync("/locators");

        var save = Page.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).Describe("the Save button");

        save.Description.Should().Be("the Save button");
        await save.ClickAsync();
        await Expect(Id("locators-status")).ToHaveTextAsync("Clicked: Save");
        await Expect(Id("locators-section-that-is-not-there").Or(save)).ToBeVisibleAsync();
    }
}
