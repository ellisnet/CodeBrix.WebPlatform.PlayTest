using System;
using System.Buffers.Binary;
using System.IO;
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
/// Screenshots of the page and of one element, checked as pictures of the expected size (never compared pixel by
/// pixel: fonts and rendering differ between machines).
/// </summary>
[Collection(GalleryCollection.Name)]
public sealed class ScreenshotTests(GalleryFixture fixture) : ApplicationTests(fixture)
{
    private static readonly byte[] PngSignature = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };

    /// <summary>The width and height a PNG's header gives.</summary>
    private static (int Width, int Height) PngSize(byte[] png)
    {
        png.Length.Should().BeGreaterThan(24);
        png.AsSpan(0, 8).ToArray().Should().Equal(PngSignature);
        return (BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(16, 4)), BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(20, 4)));
    }

    [Fact]
    public async Task A_page_screenshot_is_a_PNG_of_the_viewport()
    {
        await Page.GotoAsync("/locators");
        await Expect(Id("gallery-picture")).ToBeVisibleAsync();

        var png = await Page.ScreenshotAsync();

        PngSize(png).Should().Be((1920, 1080));
    }

    [Fact]
    public async Task A_full_page_screenshot_is_as_tall_as_the_page()
    {
        await Page.GotoAsync("/actions");
        await Expect(Id("far-button")).ToBeAttachedAsync();

        var png = await Page.ScreenshotAsync(new() { FullPage = true });

        var (width, height) = PngSize(png);
        width.Should().Be(1920);
        height.Should().BeGreaterThan(2400);
    }

    [Fact]
    public async Task An_element_screenshot_is_the_size_of_the_element()
    {
        await Page.GotoAsync("/canvas");
        var canvas = Page.GetByTestId("canvas-2d");
        await Expect(canvas).ToHaveAttributeAsync("data-state", "ready");

        var png = await canvas.ScreenshotAsync();

        PngSize(png).Should().Be((320, 180));
    }

    [Fact]
    public async Task A_clipped_screenshot_is_saved_to_a_file_as_well()
    {
        var folder = Directory.CreateTempSubdirectory("control-gallery-");
        try
        {
            var path = Path.Combine(folder.FullName, "clip.png");
            await Page.GotoAsync("/");
            await Expect(Id("site-name")).ToBeVisibleAsync();

            var png = await Page.ScreenshotAsync(new() { Clip = new Clip { X = 0, Y = 0, Width = 200, Height = 100 }, Path = path });

            PngSize(png).Should().Be((200, 100));
            (await File.ReadAllBytesAsync(path, TestContext.Current.CancellationToken)).Should().Equal(png);
        }
        finally
        {
            folder.Delete(true);
        }
    }

    [Fact]
    public async Task A_screenshot_can_be_a_JPEG()
    {
        await Page.GotoAsync("/");
        await Expect(Id("site-name")).ToBeVisibleAsync();

        var jpeg = await Page.ScreenshotAsync(new() { Type = ScreenshotType.Jpeg, Quality = 80 });

        jpeg[0].Should().Be(0xFF);
        jpeg[1].Should().Be(0xD8);
    }
}
