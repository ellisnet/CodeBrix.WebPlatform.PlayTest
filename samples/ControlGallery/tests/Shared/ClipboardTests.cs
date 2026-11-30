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
/// The Clipboard page: writing and reading the clipboard from the page once the context grants the clipboard
/// permissions, and copy and paste with the keyboard.
/// </summary>
[Collection(GalleryCollection.Name)]
public sealed class ClipboardTests(GalleryFixture fixture) : ApplicationTests(fixture)
{
    private ILocator Status => Id("clipboard-status");

    [Fact]
    public async Task Copy_and_Paste_go_through_the_clipboard_once_permitted()
    {
        await Context.GrantPermissionsAsync(new[] { "clipboard-read", "clipboard-write" });
        await Page.GotoAsync("/clipboard");

        await Page.GetByRole(AriaRole.Button, new() { Name = "Copy" }).ClickAsync();
        await Expect(Status).ToHaveTextAsync("Copied: Gallery clipboard text");
        (await Page.EvaluateAsync<string>("navigator.clipboard.readText()")).Should().Be("Gallery clipboard text");

        await Page.GetByLabel("Text to copy").FillAsync("Something else");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Copy" }).ClickAsync();
        await Page.GetByRole(AriaRole.Button, new() { Name = "Paste" }).ClickAsync();
        await Expect(Id("pasted-text")).ToHaveTextAsync("Pasted: Something else");
    }

    [Fact]
    public async Task The_keyboard_copies_from_one_field_and_pastes_into_another()
    {
        await Context.GrantPermissionsAsync(new[] { "clipboard-read", "clipboard-write" });
        await Page.GotoAsync("/clipboard");
        var source = Page.GetByLabel("Source field");
        var scratch = Page.GetByLabel("Scratch field");

        await source.FocusAsync();
        await Page.Keyboard.PressAsync("ControlOrMeta+a");
        await Page.Keyboard.PressAsync("ControlOrMeta+c");
        await Expect(Status).ToHaveTextAsync("copy event");

        await scratch.FocusAsync();
        await Page.Keyboard.PressAsync("ControlOrMeta+v");

        await Expect(scratch).ToHaveValueAsync("Copy me with the keyboard");
        await Expect(Id("clipboard-log")).ToContainTextAsync("paste event");
        await Expect(Status).ToHaveTextAsync("input scratch=Copy me with the keyboard");
    }
}
