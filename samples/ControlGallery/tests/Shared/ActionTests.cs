using System;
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
/// The Actions page: click, double-click, right-click, hover and focus; the actions' automatic waiting for a control
/// that is enabled later, appears later, is still moving or is covered for a moment; click options; scrolling into
/// view; and what an action does when its element never becomes ready.
/// </summary>
[Collection(GalleryCollection.Name)]
public sealed class ActionTests(GalleryFixture fixture) : ApplicationTests(fixture)
{
    private ILocator Status => Id("actions-status");

    private ILocator Log => Id("actions-log");

    [Fact]
    public async Task ClickAsync_DblClickAsync_and_a_right_click_reach_their_buttons()
    {
        await Page.GotoAsync("/actions");

        await Page.GetByRole(AriaRole.Button, new() { Name = "Click me", Exact = true }).ClickAsync();
        await Expect(Status).ToHaveTextAsync("Clicked: Click me");

        await Page.GetByRole(AriaRole.Button, new() { Name = "Double-click me" }).DblClickAsync();
        await Expect(Status).ToHaveTextAsync("Double-clicked");

        await Page.GetByRole(AriaRole.Button, new() { Name = "Right-click me" }).ClickAsync(new() { Button = MouseButton.Right });
        await Expect(Status).ToHaveTextAsync("Right-clicked");
    }

    [Fact]
    public async Task HoverAsync_shows_the_tooltip_that_describes_the_button()
    {
        await Page.GotoAsync("/actions");
        var hover = Page.GetByRole(AriaRole.Button, new() { Name = "Hover me" });

        await hover.HoverAsync();

        await Expect(Status).ToHaveTextAsync("Hovered");
        await Expect(Page.GetByRole(AriaRole.Tooltip)).ToHaveTextAsync("Tooltip text");
        await Expect(hover).ToHaveAccessibleDescriptionAsync("Tooltip text");

        await Page.Mouse.MoveAsync(5, 5);
        await Expect(Status).ToHaveTextAsync("Unhovered");
        await Expect(Page.GetByRole(AriaRole.Tooltip)).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task FocusAsync_focuses_the_field_and_Tab_moves_the_focus_on()
    {
        await Page.GotoAsync("/actions");
        var field = Page.GetByLabel("Focus field");

        await field.FocusAsync();
        await Expect(field).ToBeFocusedAsync();
        await Expect(Status).ToHaveTextAsync("Focused: Focus field");

        await Page.Keyboard.PressAsync("Tab");
        await Expect(field).Not.ToBeFocusedAsync();
        await Expect(Status).ToHaveTextAsync("Blurred: Focus field");
    }

    [Fact]
    public async Task ClickAsync_waits_for_a_button_that_is_enabled_later()
    {
        await Page.GotoAsync("/actions");
        var later = Page.GetByRole(AriaRole.Button, new() { Name = "Enabled later" });
        await Expect(later).ToBeDisabledAsync();

        await later.ClickAsync();

        await Expect(later).ToBeEnabledAsync();
        await Expect(Status).ToHaveTextAsync("Clicked: Enabled later");
    }

    [Fact]
    public async Task ClickAsync_waits_for_a_button_that_appears_later()
    {
        await Page.GotoAsync("/actions");

        await Page.GetByRole(AriaRole.Button, new() { Name = "Appeared later" }).ClickAsync();

        await Expect(Status).ToHaveTextAsync("Clicked: Appeared later");
    }

    [Fact]
    public async Task ClickAsync_waits_for_a_moving_button_to_stop()
    {
        await Page.GotoAsync("/actions");

        await Page.GetByRole(AriaRole.Button, new() { Name = "Moving target" }).ClickAsync();

        await Expect(Status).ToHaveTextAsync("Clicked: Moving target");
    }

    [Fact]
    public async Task ClickAsync_waits_until_nothing_covers_the_button()
    {
        await Page.GotoAsync("/actions");

        await Page.GetByRole(AriaRole.Button, new() { Name = "Covered button" }).ClickAsync();

        await Expect(Status).ToHaveTextAsync("Clicked: Covered button");
        await Expect(Log).Not.ToContainTextAsync("Clicked: Overlay");
        await Expect(Id("overlay")).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task ClickAsync_with_a_click_count_clicks_several_times()
    {
        await Page.GotoAsync("/actions");
        var increment = Page.GetByRole(AriaRole.Button, new() { Name = "Increment" });

        await increment.ClickAsync();
        await increment.ClickAsync(new() { ClickCount = 3 });

        await Expect(Id("counter-value")).ToHaveTextAsync("Count: 4");
        (await Id("counter-value").TextContentAsync()).Should().Be("Count: 4");
    }

    [Fact]
    public async Task ClickAsync_trial_checks_the_button_without_clicking_it()
    {
        await Page.GotoAsync("/actions");
        await Expect(Log).ToContainTextAsync("Timers done");

        await Page.GetByRole(AriaRole.Button, new() { Name = "Click me", Exact = true }).ClickAsync(new() { Trial = true });

        await Expect(Log).Not.ToContainTextAsync("Clicked: Click me");
        await Expect(Status).ToHaveTextAsync("Timers done");
    }

    [Fact]
    public async Task ScrollIntoViewIfNeededAsync_brings_a_far_button_into_the_viewport()
    {
        await Page.GotoAsync("/actions");
        var far = Page.GetByRole(AriaRole.Button, new() { Name = "Far down button" });
        await Expect(far).ToBeVisibleAsync();
        await Expect(far).Not.ToBeInViewportAsync();

        await far.ScrollIntoViewIfNeededAsync();

        await Expect(far).ToBeInViewportAsync();
        var box = await far.BoundingBoxAsync();
        box.Should().NotBeNull();
        box.Width.Should().BeGreaterThan(0);
        (box.Y + box.Height).Should().BeLessThanOrEqualTo(1080);
    }

    [Fact]
    public async Task ClickAsync_scrolls_inside_a_scrolling_box_to_reach_its_button()
    {
        await Page.GotoAsync("/actions");
        var inner = Page.GetByRole(AriaRole.Region, new() { Name = "Scrolling box" }).GetByRole(AriaRole.Button, new() { Name = "Inner far button" });
        await Expect(inner).Not.ToBeInViewportAsync();

        await inner.ClickAsync();

        await Expect(Status).ToHaveTextAsync("Clicked: Inner far button");
        await Expect(inner).ToBeInViewportAsync();
    }

    [Fact]
    public async Task An_action_on_an_element_that_never_appears_times_out()
    {
        await Page.GotoAsync("/actions");

        Func<Task> click = () => Id("no-such-element").ClickAsync(new() { Timeout = 500 });

        await click.Should().ThrowAsync<TimeoutException>();
    }

    [Fact]
    public async Task An_assertion_that_never_comes_true_fails_after_its_timeout()
    {
        await Page.GotoAsync("/actions");

        Func<Task> expect = () => Expect(Id("no-such-element")).ToBeVisibleAsync(new() { Timeout = 500 });

        await expect.Should().ThrowAsync<PlayTestException>();
    }

    [Fact]
    public async Task SetDefaultTimeout_shortens_the_wait_of_every_action()
    {
        await Page.GotoAsync("/actions");
        Page.SetDefaultTimeout(300);

        Func<Task> click = () => Id("no-such-element").ClickAsync();

        await click.Should().ThrowAsync<TimeoutException>();
    }

    [Fact]
    public async Task Mouse_ClickAsync_with_a_click_count_double_clicks()
    {
        await Page.GotoAsync("/actions");
        var box = await Id("double-click-button").BoundingBoxAsync();

        await Page.Mouse.ClickAsync(box.X + box.Width / 2, box.Y + box.Height / 2, new() { ClickCount = 2 });

        await Expect(Status).ToHaveTextAsync("Double-clicked");
    }
}
