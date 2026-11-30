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
/// The Canvas and Audio pages: the WebGPU canvas publishes its state on its element (drawn where the browser offers
/// WebGPU, otherwise a message says it is unavailable; which of the two depends on how the browser was started), the
/// 2D canvas is drawn, and the plain-browser-audio tone runs, also started without a click.
/// </summary>
[Collection(GalleryCollection.Name)]
public sealed class MediaTests(GalleryFixture fixture) : ApplicationTests(fixture)
{
    [Fact]
    public async Task The_WebGPU_canvas_is_drawn_or_says_WebGPU_is_unavailable()
    {
        await Page.GotoAsync("/canvas");
        var outcome = Page.Locator("#webgpu-canvas[data-state='ready']").Or(Page.GetByTestId("webgpu-fallback"));

        await Expect(outcome).ToBeVisibleAsync(new() { Timeout = 15000 });

        (await outcome.GetAttributeAsync("data-state")).Should().BeOneOf("ready", "unavailable");
        if (await Page.Locator("#webgpu-canvas[data-state='ready']").CountAsync() == 1)
        {
            await Expect(Page.GetByTestId("webgpu-canvas")).ToHaveAttributeAsync("data-surface", "320x180");
            await Expect(Page.GetByRole(AriaRole.Img, new() { Name = "The gallery picture drawn with WebGPU", Exact = false })).ToBeVisibleAsync();
        }
        else
        {
            await Expect(Page.GetByTestId("webgpu-fallback")).ToContainTextAsync("WebGPU is not available in this browser");
        }
    }

    [Fact]
    public async Task The_2D_canvas_is_drawn_at_its_size()
    {
        await Page.GotoAsync("/canvas");
        var canvas = Page.GetByRole(AriaRole.Img, new() { Name = "The gallery picture drawn on a 2D canvas" });

        await Expect(canvas).ToHaveAttributeAsync("data-state", "ready");

        var box = await canvas.BoundingBoxAsync();
        box.Width.Should().Be(320);
        box.Height.Should().Be(180);
    }

    [Fact]
    public async Task The_tone_runs_when_played_and_stops()
    {
        await Page.GotoAsync("/audio");

        await Page.GetByRole(AriaRole.Button, new() { Name = "Play tone" }).ClickAsync();

        await Expect(Id("audio-state")).ToHaveTextAsync("Audio context: running");
        await Expect(Id("tone-playing")).ToHaveTextAsync("Tone playing: true");

        await Page.GetByRole(AriaRole.Button, new() { Name = "Stop" }).ClickAsync();
        await Expect(Id("tone-playing")).ToHaveTextAsync("Tone playing: false");
        await Expect(Id("audio-status")).ToHaveTextAsync("Tone stopped");
    }

    [Fact]
    public async Task The_tone_starts_without_a_click_when_the_page_is_opened_to_start_it()
    {
        await Page.GotoAsync("/audio?autostart");

        await Expect(Id("audio-state")).ToHaveTextAsync("Audio context: running");
        await Expect(Id("tone-playing")).ToHaveTextAsync("Tone playing: true");
        await Expect(Id("audio-log")).ToContainTextAsync("Autostart requested");
    }
}
