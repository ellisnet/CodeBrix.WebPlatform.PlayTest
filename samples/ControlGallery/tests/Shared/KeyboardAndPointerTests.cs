using System.Globalization;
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
/// The Keyboard and pointer page: key chords and held keys (game-style input), the mouse moved, pressed, released and
/// clicked at exact positions and in continuous steps, the wheel, scrolling, HTML5 drag and drop, and a slider
/// dragged with the pointer.
/// </summary>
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

    [Fact]
    public async Task ClickAsync_with_a_position_and_modifiers_clicks_there_with_the_keys_held()
    {
        await Page.GotoAsync("/input");
        var area = Id("pointer-area");

        await area.ClickAsync(new() { Position = new Position { X = 5, Y = 6 } });
        await Expect(Status).ToHaveTextAsync("click 5,6 button=0 detail=1");

        await area.ClickAsync(new() { Position = new Position { X = 50, Y = 60 }, Modifiers = new[] { KeyboardModifier.Shift } });
        await Expect(Status).ToHaveTextAsync("click 50,60 button=0 detail=1 +Shift");
    }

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
}
