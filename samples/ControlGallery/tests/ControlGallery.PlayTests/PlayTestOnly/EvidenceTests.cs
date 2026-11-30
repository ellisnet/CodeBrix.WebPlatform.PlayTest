using System;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest;
using SilverAssertions;
using Xunit;

namespace ControlGallery.Tests;

/// <summary>
/// PLAYTEST ONLY: what a test can learn from pictures and sound. A Stable screenshot is captured again until two
/// captures in a row are identical; PixelStats measures a capture STATISTICALLY (colours, coverage, regions - never a
/// pixel-exact comparison with a stored picture, since GPUs, drivers and fonts differ between machines). The
/// application tells the test whether the browser has a WebGPU adapter (app.WebGpu) and which audio contexts a page
/// runs (app.Audio, Chrome and Edge).
/// THE PICTURE on both canvases (320x180 CSS pixels): dark blue (#1E3A8A), a red square (#EF4444) at 20,20 of 80x80, a
/// green circle (#22C55E) at 200,90 of radius 50 and a yellow bar (#FACC15) at 20,140 of 280x20.
/// </summary>
[Collection(GalleryCollection.Name)]
public sealed class EvidenceTests(GalleryFixture fixture) : ApplicationTests(fixture)
{
    private static readonly PixelColor Blue = PixelColor.Parse("#1E3A8A");
    private static readonly PixelColor Red = PixelColor.Parse("#EF4444");
    private static readonly PixelColor Green = PixelColor.Parse("#22C55E");
    private static readonly PixelColor Yellow = PixelColor.Parse("#FACC15");

    [PlayTestFact]
    [PlayTestBrowser(Browser.Chrome, Browser.Edge, Browser.Firefox)]
    public async Task The_2D_canvas_shows_the_gallery_picture()
    {
        await Page.GotoAsync("/canvas");
        var canvas = Id("canvas-2d");
        await Expect(canvas).ToHaveAttributeAsync("data-state", "ready");

        var picture = PixelStats.FromPng(await canvas.ScreenshotAsync(new() { Stable = true }));

        ShouldBeTheGalleryPicture(picture, tolerance: 8);
    }

    [PlayTestFact]
    [PlayTestBrowser(Browser.Chrome, Browser.Edge)]
    public async Task The_WebGPU_canvas_draws_the_same_picture_where_the_browser_has_an_adapter()
    {
        var gpu = Fixture.Application.WebGpu;
        gpu.RequireAdapter();
        gpu.IsAvailable.Should().BeTrue(gpu.ToString());
        await Page.GotoAsync("/canvas");
        var canvas = Page.Locator("#webgpu-canvas[data-state='ready']");
        await Expect(canvas).ToBeVisibleAsync(new() { Timeout = 15000 });

        var picture = PixelStats.FromPng(await canvas.ScreenshotAsync(new() { Stable = true }));

        // GPU output: a looser tolerance than the 2D canvas's.
        ShouldBeTheGalleryPicture(picture, tolerance: 16);
    }

    [PlayTestFact]
    [PlayTestBrowser(Browser.Firefox)]
    public async Task Firefox_has_no_WebGPU_here_and_the_page_shows_its_fallback()
    {
        var gpu = Fixture.Application.WebGpu;
        await Page.GotoAsync("/canvas");

        gpu.IsAvailable.Should().BeFalse();
        Action require = () => gpu.RequireAdapter();
        require.Should().Throw<PlayTestNotSupportedException>().WithMessage("Using WebGPU is not supported on Firefox; this test cannot pass on Firefox.");
        await Expect(Id("webgpu-fallback")).ToContainTextAsync("WebGPU is not available in this browser");
    }

    [PlayTestFact]
    [PlayTestBrowser(Browser.Chrome, Browser.Edge)]
    public async Task The_tone_runs_an_audio_context_whose_clock_advances()
    {
        // Sound may start without a click under test, and the browser is muted unless the run says --audible.
        await Page.GotoAsync("/audio?autostart");

        var context = await Fixture.Application.Audio.WaitForRunningAsync(Page);

        context.IsRunning.Should().BeTrue(context.ToString());
        context.Type.Should().Be("realtime");
        context.CurrentTime.Should().BeGreaterThan(0);
        await Expect(Id("tone-playing")).ToHaveTextAsync("Tone playing: true");
    }

    [PlayTestFact]
    [PlayTestBrowser(Browser.Chrome, Browser.Edge, Browser.Firefox)]
    public async Task A_stable_screenshot_of_the_home_page_is_the_settled_viewport()
    {
        await Page.GotoAsync("/");
        await Expect(Id("home-intro")).ToBeVisibleAsync();

        var page = PixelStats.FromPng(await Page.ScreenshotAsync(new() { Stable = true }));

        page.Width.Should().Be(1920);
        page.Height.Should().Be(1080);
        // A white page with text on it: mostly (near) white - Firefox here paints this white as #FEFEFE, which is why
        // colours are compared with a tolerance - but not one flat colour.
        page.Coverage(PixelColor.White, tolerance: 8).Should().BeGreaterThan(0.5, page.ToString());
        page.IsUniform.Should().BeFalse();
        page.DistinctColorCount.Should().BeGreaterThan(16);
    }

    private static void ShouldBeTheGalleryPicture(PixelStats picture, int tolerance)
    {
        picture.Width.Should().Be(320);
        picture.Height.Should().Be(180);
        picture.DominantColor(tolerance).Should().NotBeNull(picture.ToString());
        // Most of it is the background; each shape fills the inside of its place (edges are anti-aliased: left out).
        picture.Coverage(Blue, tolerance).Should().BeInRange(0.6, 0.8, picture.ToString());
        picture.Region(24, 24, 72, 72).Coverage(Red, tolerance).Should().BeGreaterThan(0.95);
        picture.Region(180, 70, 40, 40).Coverage(Green, tolerance).Should().BeGreaterThan(0.95);
        picture.Region(24, 143, 272, 14).Coverage(Yellow, tolerance).Should().BeGreaterThan(0.95);
        // The left half holds the square, the right half the circle: different colours dominate besides the blue.
        picture.Half(PixelHalf.Left).Coverage(Red, tolerance).Should().BeGreaterThan(picture.Half(PixelHalf.Right).Coverage(Red, tolerance));
        picture.Half(PixelHalf.Right).Coverage(Green, tolerance).Should().BeGreaterThan(picture.Half(PixelHalf.Left).Coverage(Green, tolerance));
    }
}
