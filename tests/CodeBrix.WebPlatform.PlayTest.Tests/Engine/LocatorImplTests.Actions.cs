using System;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Tests.Support;
using SilverAssertions;
using Xunit;
using static CodeBrix.WebPlatform.PlayTest.Assertions;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Engine;

public partial class LocatorImplTests
{
    private static Task<(CodeBrix.WebPlatform.PlayTest.Engine.BrowserContextImpl Context, CodeBrix.WebPlatform.PlayTest.Engine.PageImpl Page)> ActionsAsync(Browser browser)
        => BrowserTest.OpenAsync(browser, "/actions", "Actions");

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task ClickAsync_DblClickAsync_and_a_right_click_reach_their_buttons(Browser browser)
    {
        //Arrange
        var (context, page) = await ActionsAsync(browser);
        await using var owner = context;
        var status = page.GetByTestId("actions-status");

        //Act
        await page.GetByRole(AriaRole.Button, new() { Name = "Click me", Exact = true }).ClickAsync();
        await Expect(status).ToHaveTextAsync("Clicked: Click me");
        await page.GetByRole(AriaRole.Button, new() { Name = "Double-click me" }).DblClickAsync();
        await Expect(status).ToHaveTextAsync("Double-clicked");
        await page.GetByRole(AriaRole.Button, new() { Name = "Right-click me" }).ClickAsync(new() { Button = MouseButton.Right });

        //Assert
        await Expect(status).ToHaveTextAsync("Right-clicked");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task HoverAsync_shows_the_tooltip_and_moving_away_hides_it(Browser browser)
    {
        //Arrange
        var (context, page) = await ActionsAsync(browser);
        await using var owner = context;
        var status = page.GetByTestId("actions-status");

        //Act
        await page.GetByRole(AriaRole.Button, new() { Name = "Hover me" }).HoverAsync();
        await Expect(status).ToHaveTextAsync("Hovered");
        var tooltip = await page.GetByRole(AriaRole.Tooltip).TextContentAsync();
        await page.Mouse.MoveAsync(5, 5);

        //Assert
        tooltip.Should().Be("Tooltip text");
        await Expect(status).ToHaveTextAsync("Unhovered");
        await Expect(page.GetByRole(AriaRole.Tooltip)).ToHaveCountAsync(0);
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task FocusAsync_focuses_the_field_and_Tab_moves_the_focus_on(Browser browser)
    {
        //Arrange
        var (context, page) = await ActionsAsync(browser);
        await using var owner = context;
        var field = page.GetByLabel("Focus field");

        //Act
        await field.FocusAsync();
        await Expect(field).ToBeFocusedAsync();
        await Expect(page.GetByTestId("actions-status")).ToHaveTextAsync("Focused: Focus field");
        await page.Keyboard.PressAsync("Tab");

        //Assert
        await Expect(field).Not.ToBeFocusedAsync();
        await Expect(page.GetByTestId("actions-status")).ToHaveTextAsync("Blurred: Focus field");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task ClickAsync_waits_for_a_button_that_is_enabled_later(Browser browser)
    {
        //Arrange
        var (context, page) = await ActionsAsync(browser);
        await using var owner = context;
        var later = page.GetByRole(AriaRole.Button, new() { Name = "Enabled later" });
        var disabledAtFirst = await later.IsDisabledAsync();

        //Act
        await later.ClickAsync();

        //Assert
        disabledAtFirst.Should().BeTrue();
        await Expect(page.GetByTestId("actions-log")).ToContainTextAsync("Clicked: Enabled later");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task ClickAsync_waits_for_a_button_that_appears_later(Browser browser)
    {
        //Arrange
        var (context, page) = await ActionsAsync(browser);
        await using var owner = context;

        //Act
        await page.GetByRole(AriaRole.Button, new() { Name = "Appeared later" }).ClickAsync();

        //Assert
        await Expect(page.GetByTestId("actions-log")).ToContainTextAsync("Clicked: Appeared later");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task ClickAsync_waits_for_a_moving_button_to_stop(Browser browser)
    {
        //Arrange
        var (context, page) = await ActionsAsync(browser);
        await using var owner = context;

        //Act
        await page.GetByRole(AriaRole.Button, new() { Name = "Moving target" }).ClickAsync();

        //Assert
        await Expect(page.GetByTestId("actions-log")).ToContainTextAsync("Clicked: Moving target");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task ClickAsync_waits_until_nothing_covers_the_button(Browser browser)
    {
        //Arrange
        var (context, page) = await ActionsAsync(browser);
        await using var owner = context;

        //Act
        await page.GetByRole(AriaRole.Button, new() { Name = "Covered button" }).ClickAsync();

        //Assert
        await Expect(page.GetByTestId("actions-log")).ToContainTextAsync("Clicked: Covered button");
        await Expect(page.GetByTestId("actions-log")).Not.ToContainTextAsync("Clicked: Overlay");
        await Expect(page.GetByTestId("overlay")).ToHaveCountAsync(0);
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task ClickAsync_with_a_click_count_clicks_several_times(Browser browser)
    {
        //Arrange
        var (context, page) = await ActionsAsync(browser);
        await using var owner = context;
        var increment = page.GetByRole(AriaRole.Button, new() { Name = "Increment" });

        //Act
        await increment.ClickAsync();
        await increment.ClickAsync(new() { ClickCount = 3 });

        //Assert
        await Expect(page.GetByTestId("counter-value")).ToHaveTextAsync("Count: 4");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task ClickAsync_trial_checks_the_button_without_clicking_it(Browser browser)
    {
        //Arrange
        var (context, page) = await ActionsAsync(browser);
        await using var owner = context;
        await Expect(page.GetByTestId("actions-log")).ToContainTextAsync("Timers done");

        //Act
        await page.GetByRole(AriaRole.Button, new() { Name = "Click me", Exact = true }).ClickAsync(new() { Trial = true });
        await page.GetByRole(AriaRole.Button, new() { Name = "Increment" }).ClickAsync();

        //Assert
        await Expect(page.GetByTestId("counter-value")).ToHaveTextAsync("Count: 1");
        await Expect(page.GetByTestId("actions-log")).Not.ToContainTextAsync("Clicked: Click me");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task ClickAsync_force_skips_the_checks_that_would_make_it_wait(Browser browser)
    {
        //Arrange
        var (context, page) = await LocatorsAsync(browser);
        await using var owner = context;
        var disabled = page.GetByTestId("disabled-button");

        //Act
        Func<Task> waiting = () => disabled.ClickAsync(new() { Timeout = 400 });
        var thrown = await waiting.Should().ThrowAsync<TimeoutException>();
        await disabled.ClickAsync(new() { Force = true, Timeout = 2000 });

        //Assert
        thrown.Which.Message.Should().Contain("element is not enabled");
        thrown.Which.Message.Should().Contain("locator resolved to <button");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task ScrollIntoViewIfNeededAsync_brings_a_far_button_into_the_viewport(Browser browser)
    {
        //Arrange
        var (context, page) = await ActionsAsync(browser);
        await using var owner = context;
        var far = page.GetByRole(AriaRole.Button, new() { Name = "Far down button" });
        await Expect(far).Not.ToBeInViewportAsync();

        //Act
        await far.ScrollIntoViewIfNeededAsync();
        var box = await far.BoundingBoxAsync();

        //Assert
        await Expect(far).ToBeInViewportAsync();
        box.Should().NotBeNull();
        box.Width.Should().BeGreaterThan(0);
        (box.Y + box.Height).Should().BeLessThanOrEqualTo(1080);
        box.Y.Should().BeGreaterThanOrEqualTo(0);
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task ClickAsync_scrolls_the_page_and_a_scrolling_box_to_reach_its_button(Browser browser)
    {
        //Arrange
        var (context, page) = await ActionsAsync(browser);
        await using var owner = context;
        var inner = page.GetByRole(AriaRole.Region, new() { Name = "Scrolling box" }).GetByRole(AriaRole.Button, new() { Name = "Inner far button" });
        await Expect(inner).Not.ToBeInViewportAsync();

        //Act
        await inner.ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Far down button" }).ClickAsync();

        //Assert
        await Expect(page.GetByTestId("actions-log")).ToContainTextAsync("Clicked: Inner far button");
        await Expect(page.GetByTestId("actions-status")).ToHaveTextAsync("Clicked: Far down button");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task ClickAsync_without_scrolling_cannot_reach_a_button_out_of_view(Browser browser)
    {
        //Arrange
        var (context, page) = await ActionsAsync(browser);
        await using var owner = context;

        //Act
        Func<Task> click = () => page.GetByTestId("far-button").ClickAsync(new() { Scroll = ScrollMode.None, Timeout = 500 });

        //Assert
        (await click.Should().ThrowAsync<TimeoutException>()).Which.Message.Should().Contain("outside of the viewport");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task An_action_on_an_element_that_never_appears_times_out_with_a_readable_call_log(Browser browser)
    {
        //Arrange
        var (context, page) = await ActionsAsync(browser);
        await using var owner = context;

        //Act
        Func<Task> click = () => page.GetByTestId("no-such-element").ClickAsync(new() { Timeout = 500 });

        //Assert
        var thrown = await click.Should().ThrowAsync<TimeoutException>();
        thrown.Which.Message.Should().StartWith("Timeout 500ms exceeded.");
        thrown.Which.Message.Should().Contain("Waiting for GetByTestId(\"no-such-element\").");
        thrown.Which.Message.Should().Contain("Call log:");
        thrown.Which.Message.Should().Contain("  - waiting for GetByTestId(\"no-such-element\")");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task SetDefaultTimeout_shortens_the_wait_of_every_action(Browser browser)
    {
        //Arrange
        var (context, page) = await ActionsAsync(browser);
        await using var owner = context;
        page.SetDefaultTimeout(300);

        //Act
        Func<Task> click = () => page.GetByTestId("no-such-element").ClickAsync();

        //Assert
        (await click.Should().ThrowAsync<TimeoutException>()).Which.Message.Should().StartWith("Timeout 300ms exceeded.");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task Mouse_ClickAsync_with_a_click_count_double_clicks(Browser browser)
    {
        //Arrange
        var (context, page) = await ActionsAsync(browser);
        await using var owner = context;
        var box = await page.GetByTestId("double-click-button").BoundingBoxAsync();

        //Act
        await page.Mouse.ClickAsync(box.X + box.Width / 2, box.Y + box.Height / 2, new() { ClickCount = 2 });

        //Assert
        await Expect(page.GetByTestId("actions-status")).ToHaveTextAsync("Double-clicked");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task Page_selector_shortcuts_act_on_the_first_match_unless_strict(Browser browser)
    {
        //Arrange
        var (context, page) = await LocatorsAsync(browser);
        await using var owner = context;

        //Act
        await page.ClickAsync("[data-testid^='duplicate-']");
        await Expect(page.GetByTestId("locators-status")).ToHaveTextAsync("Clicked: Duplicate 1");
        Func<Task> strict = () => page.ClickAsync("[data-testid^='duplicate-']", new() { Strict = true });
        var text = await page.TextContentAsync("[data-testid='text-hello']");
        var visible = await page.IsVisibleAsync("[data-testid='hidden-display']");
        var content = await page.ContentAsync();

        //Assert
        (await strict.Should().ThrowAsync<PlayTestException>()).Which.Message.Should().Contain("strict mode violation");
        text.Should().Be("Hello, PlayTest");
        visible.Should().BeFalse();
        content.Should().StartWith("<!DOCTYPE html>");
        content.Should().Contain("data-testid=\"text-hello\"");
        content.Should().Contain("</html>");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task StrictSelectors_makes_the_page_shortcuts_strict(Browser browser)
    {
        //Arrange
        var (context, page) = await BrowserTest.NewPageAsync(browser, new BrowserNewContextOptions { StrictSelectors = true });
        await using var owner = context;
        await page.GotoAsync(await BrowserTest.SiteUrlAsync("/locators"));
        await BrowserTest.WaitForTitleAsync(page, "Locators - PlayTest Site");

        //Act
        Func<Task> click = () => page.ClickAsync("[data-testid^='duplicate-']");

        //Assert
        (await click.Should().ThrowAsync<PlayTestException>()).Which.Message.Should().Contain("strict mode violation");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task BoundingBoxAsync_right_after_GotoAsync_is_the_laid_out_box_so_a_raw_click_there_lands(Browser browser)
    {
        // The fixture's WebAssembly adds its stylesheet as it first renders. Until Chromium has painted, the elements
        // may have no boxes and input does not reach them; Firefox lays the page out at once and moves everything when
        // the stylesheet arrives. The ControlGallery comparison found both (a null box; a click where the button had
        // been). Each round navigates without any of the suite's own waits.
        //Arrange
        var (context, page) = await BrowserTest.NewPageAsync(browser);
        await using var owner = context;
        var url = await BrowserTest.SiteUrlAsync("/input");
        var area = page.GetByTestId("pointer-area");

        for (int round = 0; round < 8; round++)
        {
            //Act
            await page.GotoAsync(url);
            var box = await area.BoundingBoxAsync();
            var painted = page.BackendPage.Lifecycle.HasPainted;
            box.Should().NotBeNull("round " + round);
            await page.Mouse.ClickAsync(box.X + 30, box.Y + 40);
            await BrowserTest.WaitForStylesheetAsync(page);
            await Task.Delay(200, TestContext.Current.CancellationToken);
            var settled = await area.BoundingBoxAsync();

            //Assert
            painted.Should().BeTrue("round " + round);
            await Expect(page.GetByTestId("input-status")).ToHaveTextAsync("click 30,40 button=0 detail=1");
            (box.X, box.Y, box.Width, box.Height).Should().Be((settled.X, settled.Y, settled.Width, settled.Height), "round " + round);
        }
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task BoundingBoxAsync_waits_for_a_stylesheet_the_page_is_still_loading(Browser browser)
    {
        // The stylesheet is held back by a route for half a second: the page shows its elements unstyled meanwhile
        // (Firefox) or not at all (Chromium). The box must be the one the styled page has. Several rounds, because the
        // application may draw at any moment of the call: before it, or while the call reads the page.
        //Arrange
        var (context, page) = await BrowserTest.NewPageAsync(browser);
        await using var owner = context;
        await page.RouteAsync("**/*.css", async route =>
        {
            await Task.Delay(500);
            await route.ContinueAsync();
        });
        var area = page.GetByTestId("pointer-area");
        var url = await BrowserTest.SiteUrlAsync("/input");

        for (int round = 0; round < 5; round++)
        {
            //Act
            await page.GotoAsync(url);
            var box = await area.BoundingBoxAsync();
            await BrowserTest.WaitForStylesheetAsync(page);
            await Task.Delay(200, TestContext.Current.CancellationToken);
            var settled = await area.BoundingBoxAsync();

            //Assert
            (box.X, box.Y, box.Width, box.Height).Should().Be((settled.X, settled.Y, settled.Width, settled.Height), "round " + round);
        }
    }
}
