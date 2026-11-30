using System;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Tests.Support;
using SilverAssertions;
using Xunit;
using static CodeBrix.WebPlatform.PlayTest.Assertions;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Engine;

/// <summary>The mouse of a page: exact positions, buttons, steps, the wheel, scrolling, pointer drags and HTML5 drag and drop.</summary>
[Trait("Category", "Integration")]
public class MouseImplTests
{
    private static Task<(CodeBrix.WebPlatform.PlayTest.Engine.BrowserContextImpl Context, CodeBrix.WebPlatform.PlayTest.Engine.PageImpl Page)> InputAsync(Browser browser, BrowserNewContextOptions options = null)
        => BrowserTest.OpenAsync(browser, "/input", "Keyboard and pointer", options);

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task Mouse_MoveAsync_DownAsync_and_UpAsync_press_at_an_exact_position(Browser browser)
    {
        //Arrange
        var (context, page) = await InputAsync(browser);
        await using var owner = context;
        var box = await page.GetByRole(AriaRole.Img, new() { Name = "Pointer area" }).BoundingBoxAsync();

        //Act
        await page.Mouse.MoveAsync(box.X + 10, box.Y + 20);
        await Expect(page.GetByTestId("pointer-last-move")).ToHaveTextAsync("Last move: 10,20 buttons=0");
        await page.Mouse.DownAsync();
        await page.Mouse.UpAsync();

        //Assert
        await Expect(page.GetByTestId("input-log")).ToContainTextAsync("pointerdown 10,20 button=0 buttons=1 type=mouse");
        await Expect(page.GetByTestId("input-log")).ToContainTextAsync("pointerup 10,20 button=0 buttons=0 type=mouse");
        await Expect(page.GetByTestId("input-status")).ToHaveTextAsync("click 10,20 button=0 detail=1");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task Mouse_ClickAsync_DblClickAsync_and_the_right_button_click_at_a_position(Browser browser)
    {
        //Arrange
        var (context, page) = await InputAsync(browser);
        await using var owner = context;
        var box = await page.GetByTestId("pointer-area").BoundingBoxAsync();

        //Act
        await page.Mouse.ClickAsync(box.X + 30, box.Y + 40);
        await Expect(page.GetByTestId("input-status")).ToHaveTextAsync("click 30,40 button=0 detail=1");
        await page.Mouse.DblClickAsync(box.X + 30, box.Y + 40);
        await Expect(page.GetByTestId("input-status")).ToHaveTextAsync("dblclick");
        await page.Mouse.ClickAsync(box.X + 30, box.Y + 40, new() { Button = MouseButton.Right });

        //Assert
        await Expect(page.GetByTestId("input-log")).ToContainTextAsync("pointerup 30,40 button=2 buttons=0 type=mouse");
        await Expect(page.GetByTestId("input-log")).ToContainTextAsync("contextmenu");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task ClickAsync_with_a_position_and_modifiers_clicks_there_with_the_keys_held(Browser browser)
    {
        //Arrange
        var (context, page) = await InputAsync(browser);
        await using var owner = context;
        var area = page.GetByTestId("pointer-area");

        //Act
        await area.ClickAsync(new() { Position = new Position { X = 5, Y = 6 } });
        await Expect(page.GetByTestId("input-status")).ToHaveTextAsync("click 5,6 button=0 detail=1");
        await area.ClickAsync(new() { Position = new Position { X = 50, Y = 60 }, Modifiers = new[] { KeyboardModifier.Shift } });

        //Assert
        await Expect(page.GetByTestId("input-log")).ToContainTextAsync("click 50,60 button=0 detail=1");
        page.KeyboardImpl.Modifiers.Should().BeEmpty();
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task Mouse_MoveAsync_with_steps_moves_continuously(Browser browser)
    {
        //Arrange
        var (context, page) = await InputAsync(browser);
        await using var owner = context;
        var box = await page.GetByTestId("pointer-area").BoundingBoxAsync();
        await page.Mouse.MoveAsync(box.X + 10, box.Y + 10);
        await Expect(page.GetByTestId("pointer-last-move")).ToHaveTextAsync("Last move: 10,10 buttons=0");
        var before = Moves(await page.GetByTestId("pointer-moves").InnerTextAsync());

        //Act
        await page.Mouse.MoveAsync(box.X + 110, box.Y + 60, new() { Steps = 10 });

        //Assert
        await Expect(page.GetByTestId("pointer-last-move")).ToHaveTextAsync("Last move: 110,60 buttons=0");
        (Moves(await page.GetByTestId("pointer-moves").InnerTextAsync()) - before).Should().BeGreaterThanOrEqualTo(10);
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task Mouse_WheelAsync_scrolls_the_wheel_over_the_area_and_raw_coordinates_never_scroll(Browser browser)
    {
        //Arrange
        var (context, page) = await InputAsync(browser);
        await using var owner = context;
        await page.GetByRole(AriaRole.Img, new() { Name = "Wheel area" }).HoverAsync();
        var scrolled = await page.EvaluateAsync<double>("window.scrollY");

        //Act
        await page.Mouse.WheelAsync(0, 120);
        await page.Mouse.MoveAsync(10, 10);

        //Assert
        await Expect(page.GetByTestId("input-status")).ToHaveTextAsync("wheel dx=0 dy=120 mode=0");
        (await page.EvaluateAsync<double>("window.scrollY")).Should().Be(scrolled);
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task ScrollIntoViewIfNeededAsync_scrolls_a_box_whose_scrolling_the_page_logs(Browser browser)
    {
        //Arrange
        var (context, page) = await InputAsync(browser);
        await using var owner = context;
        var box = page.GetByRole(AriaRole.Region, new() { Name = "Scrolling log box" });
        var lastLine = box.GetByText("Line 30", new() { Exact = true });
        await Expect(lastLine).Not.ToBeInViewportAsync();

        //Act
        await lastLine.ScrollIntoViewIfNeededAsync();

        //Assert
        await Expect(lastLine).ToBeInViewportAsync();
        await Expect(page.GetByTestId("input-log")).ToContainTextAsync("scroll top=");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task DragToAsync_drags_an_item_onto_a_drop_zone_except_on_Firefox(Browser browser)
    {
        //Arrange
        var (context, page) = await InputAsync(browser);
        await using var owner = context;
        var item = page.GetByRole(AriaRole.Button, new() { Name = "Item A" });

        //Act
        Func<Task> drag = () => item.DragToAsync(page.GetByRole(AriaRole.Region, new() { Name = "Zone 1" }));

        //Assert
        if (browser == Browser.Firefox)
        {
            await drag.Should().ThrowAsync<PlayTestNotSupportedException>().WithMessage("HTML5 drag and drop is not supported on Firefox; this test cannot pass on Firefox.");
            return;
        }
        await drag();
        await Expect(page.GetByTestId("drop-zone-1-items")).ToHaveTextAsync("A");
        await Expect(page.GetByTestId("input-log")).ToContainTextAsync("dragstart A");
        await Expect(page.GetByTestId("input-log")).ToContainTextAsync("Dropped A on Zone 1");
        await Expect(page.GetByTestId("drop-zone-2-items")).ToBeEmptyAsync();
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task DragToAsync_called_before_the_draggable_item_is_rendered_still_checks_for_HTML5_drag_and_drop(Browser browser)
    {
        // The ControlGallery comparison found it: called right after GotoAsync, the source did not exist yet, so the
        // Firefox check found nothing to check and a pointer drag that could never drop ran to the assertion's timeout.
        //Arrange
        var (context, page) = await BrowserTest.NewPageAsync(browser);
        await using var owner = context;
        await page.GotoAsync(await BrowserTest.SiteUrlAsync("/input"));
        var item = page.GetByRole(AriaRole.Button, new() { Name = "Item A" });

        //Act
        Func<Task> drag = () => item.DragToAsync(page.GetByRole(AriaRole.Region, new() { Name = "Zone 1" }));

        //Assert
        if (browser == Browser.Firefox)
        {
            await drag.Should().ThrowAsync<PlayTestNotSupportedException>().WithMessage("HTML5 drag and drop is not supported on Firefox; this test cannot pass on Firefox.");
            return;
        }
        await drag();
        await Expect(page.GetByTestId("drop-zone-1-items")).ToHaveTextAsync("A");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task DragAndDropAsync_drags_between_two_selectors_except_on_Firefox(Browser browser)
    {
        //Arrange
        var (context, page) = await InputAsync(browser);
        await using var owner = context;

        //Act
        Func<Task> drag = () => page.DragAndDropAsync("[data-testid='drag-item-B']", "[data-testid='drop-zone-2']");

        //Assert
        if (browser == Browser.Firefox)
        {
            await drag.Should().ThrowAsync<PlayTestNotSupportedException>();
            return;
        }
        await drag();
        await Expect(page.GetByTestId("drop-zone-2-items")).ToHaveTextAsync("B");
        await Expect(page.GetByTestId("input-log")).ToContainTextAsync("Dropped B on Zone 2");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task A_pointer_drag_moves_the_slider(Browser browser)
    {
        //Arrange
        var (context, page) = await InputAsync(browser);
        await using var owner = context;
        var slider = page.GetByRole(AriaRole.Slider, new() { Name = "Pointer slider" });
        await slider.ScrollIntoViewIfNeededAsync();
        var box = await slider.BoundingBoxAsync();
        var middle = box.Y + box.Height / 2;

        //Act
        await page.Mouse.MoveAsync(box.X + 2, middle);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(box.X + box.Width * 0.75f, middle, new() { Steps = 8 });
        await page.Mouse.UpAsync();

        //Assert
        await Expect(slider).ToHaveAttributeAsync("aria-valuenow", new Regex("^7[456]$"));
        await Expect(page.GetByTestId("pointer-slider-value")).ToHaveTextAsync(new Regex(@"^Slider value: 7[456]$"));
        await Expect(page.GetByTestId("input-log")).ToContainTextAsync("slider drag start at 0");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task DragToAsync_with_positions_drags_along_the_slider_and_the_keys_step_it(Browser browser)
    {
        //Arrange
        var (context, page) = await InputAsync(browser);
        await using var owner = context;
        var slider = page.GetByRole(AriaRole.Slider, new() { Name = "Pointer slider" });
        var box = await slider.BoundingBoxAsync();

        //Act
        await slider.DragToAsync(slider, new()
        {
            SourcePosition = new SourcePosition { X = 2, Y = box.Height / 2 },
            TargetPosition = new TargetPosition { X = box.Width / 2, Y = box.Height / 2 },
            Steps = 4,
        });
        await Expect(slider).ToHaveAttributeAsync("aria-valuenow", new Regex("^(49|50|51)$"));
        var value = int.Parse(await slider.GetAttributeAsync("aria-valuenow"), CultureInfo.InvariantCulture);
        await slider.PressAsync("ArrowRight");

        //Assert
        await Expect(slider).ToHaveAttributeAsync("aria-valuenow", (value + 1).ToString(CultureInfo.InvariantCulture));
    }

    private static int Moves(string text) => int.Parse(Regex.Match(text, @"\d+").Value, CultureInfo.InvariantCulture);
}
