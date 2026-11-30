using System;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Tests.Support;
using SilverAssertions;
using Xunit;
using static CodeBrix.WebPlatform.PlayTest.Assertions;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Engine;

/// <summary>The keyboard of a page: chords, held keys, repeats, typing and inserted text, release at the end.</summary>
[Trait("Category", "Integration")]
public class KeyboardImplTests
{
    private static Task<(CodeBrix.WebPlatform.PlayTest.Engine.BrowserContextImpl Context, CodeBrix.WebPlatform.PlayTest.Engine.PageImpl Page)> InputAsync(Browser browser, BrowserNewContextOptions options = null)
        => BrowserTest.OpenAsync(browser, "/input", "Keyboard and pointer", options);

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task Keyboard_PressAsync_sends_a_chord_to_the_focused_area(Browser browser)
    {
        //Arrange
        var (context, page) = await InputAsync(browser);
        await using var owner = context;
        await page.GetByRole(AriaRole.Group, new() { Name = "Key area" }).ClickAsync();

        //Act
        await page.Keyboard.PressAsync("Control+a");
        await page.Keyboard.PressAsync("Shift+KeyB", new() { Delay = 30 });

        //Assert
        await Expect(page.GetByTestId("input-log")).ToContainTextAsync("keydown: Control+a (KeyA)");
        await Expect(page.GetByTestId("input-log")).ToContainTextAsync("keydown: Shift+B (KeyB)");
        await Expect(page.GetByTestId("input-status")).ToHaveTextAsync("keyup: Shift (ShiftLeft)");
        await Expect(page.GetByTestId("key-held")).ToHaveTextAsync("Last chord down: none");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task Keyboard_DownAsync_holds_a_key_until_UpAsync(Browser browser)
    {
        //Arrange
        var (context, page) = await InputAsync(browser);
        await using var owner = context;
        await page.GetByRole(AriaRole.Group, new() { Name = "Key area" }).FocusAsync();

        //Act
        await page.Keyboard.DownAsync("Shift");
        await page.Keyboard.DownAsync("ArrowRight");
        await Expect(page.GetByTestId("key-held")).ToHaveTextAsync("Last chord down: Shift+ArrowRight");
        await page.Keyboard.UpAsync("ArrowRight");
        await page.Keyboard.UpAsync("Shift");

        //Assert
        await Expect(page.GetByTestId("input-log")).ToContainTextAsync("keydown: Shift (ShiftLeft)");
        await Expect(page.GetByTestId("input-log")).ToContainTextAsync("keydown: Shift+ArrowRight (ArrowRight)");
        await Expect(page.GetByTestId("input-status")).ToHaveTextAsync("keyup: Shift (ShiftLeft)");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task Keyboard_DownAsync_on_a_held_key_repeats_it(Browser browser)
    {
        //Arrange
        var (context, page) = await InputAsync(browser);
        await using var owner = context;
        await page.GetByRole(AriaRole.Group, new() { Name = "Key area" }).FocusAsync();

        //Act
        await page.Keyboard.DownAsync("w");
        await page.Keyboard.DownAsync("w");
        await page.Keyboard.UpAsync("w");

        //Assert
        await Expect(page.GetByTestId("input-log-entry")).ToHaveTextAsync(new[] { "keydown: w (KeyW)", "keydown: w (KeyW) repeat", "keyup: w (KeyW)" });
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task Held_keys_and_buttons_are_released_as_the_context_closes_them(Browser browser)
    {
        //Arrange
        var (context, page) = await InputAsync(browser);
        await using var owner = context;
        var area = await page.GetByTestId("pointer-area").BoundingBoxAsync();
        await page.Mouse.MoveAsync(area.X + 10, area.Y + 10);
        await page.Mouse.DownAsync();
        await Expect(page.GetByTestId("input-log")).ToContainTextAsync("pointerdown 10,10 button=0 buttons=1 type=mouse");
        await page.GetByRole(AriaRole.Group, new() { Name = "Key area" }).FocusAsync();
        await page.Keyboard.DownAsync("Shift");
        await page.Keyboard.DownAsync("KeyD");
        await Expect(page.GetByTestId("key-held")).ToHaveTextAsync("Last chord down: Shift+D");

        //Act
        await page.ReleaseInputAsync();

        //Assert
        await Expect(page.GetByTestId("input-log")).ToContainTextAsync("keyup: Shift (ShiftLeft)");
        await Expect(page.GetByTestId("input-log")).ToContainTextAsync("pointerup 10,10 button=0 buttons=0 type=mouse");
        page.KeyboardImpl.Modifiers.Should().BeEmpty();
        page.KeyboardImpl.TakeHeldKeys().Should().BeEmpty();
        page.MouseImpl.TakeHeldButtons().Should().BeEmpty();
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task TypeAsync_types_key_by_key_and_InsertTextAsync_inserts_without_key_events(Browser browser)
    {
        //Arrange
        var (context, page) = await BrowserTest.OpenAsync(browser, "/forms", "Forms");
        await using var owner = context;
        var field = page.GetByLabel("Events field");
        var log = page.GetByTestId("forms-log");

        //Act
        await field.FocusAsync();
        await page.Keyboard.InsertTextAsync("inserted ü");
        await Expect(log).ToContainTextAsync("input: inserted ü");
        var keysAfterInsert = await log.GetByText("keydown").CountAsync();
        await field.ClearAsync();
        await field.ClickAsync();
        await page.Keyboard.TypeAsync("Hi!");

        //Assert
        keysAfterInsert.Should().Be(0);
        await Expect(field).ToHaveValueAsync("Hi!");
        await Expect(log).ToContainTextAsync("keydown: ! (Digit1)");
    }
}
