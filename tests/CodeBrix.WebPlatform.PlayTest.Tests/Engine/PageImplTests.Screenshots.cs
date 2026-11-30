using System;
using System.Buffers.Binary;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Engine;
using CodeBrix.WebPlatform.PlayTest.Tests.Support;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Engine;

public partial class PageImplTests
{
    private static readonly byte[] PngSignature = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };

    /// <summary>The width and height a PNG's header gives (and a check that it is a PNG).</summary>
    internal static (int Width, int Height) PngSize(byte[] png)
    {
        png.Length.Should().BeGreaterThan(24);
        png.AsSpan(0, 8).ToArray().Should().Equal(PngSignature);
        return (BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(16, 4)), BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(20, 4)));
    }

    /// <summary>
    /// Opens /canvas once its layout has settled: the WebGPU section shows either its canvas or its fallback (which
    /// appears a moment after the page, moving everything below it), and the 2D canvas is drawn.
    /// </summary>
    internal static async Task<(CodeBrix.WebPlatform.PlayTest.Engine.BrowserContextImpl Context, PageImpl Page)> OpenCanvasAsync(Browser browser)
    {
        var (context, page) = await BrowserTest.OpenAsync(browser, "/canvas", "Canvas");
        await Assertions.Expect(page.GetByTestId("webgpu-fallback").Or(page.GetByTestId("webgpu-canvas"))).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByTestId("canvas-2d")).ToHaveAttributeAsync("data-state", "ready");
        return (context, page);
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task ScreenshotAsync_captures_the_viewport_as_a_png_of_its_size(Browser browser)
    {
        //Arrange
        var (context, page) = await BrowserTest.OpenAsync(browser, "/locators", "Locators");
        try
        {
            //Act
            var png = await page.ScreenshotAsync();

            //Assert
            PngSize(png).Should().Be((1920, 1080));
            PixelStats.FromPng(png).IsBlank.Should().BeFalse();
        }
        finally
        {
            await context.CloseAsync();
        }
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task ScreenshotAsync_with_FullPage_captures_the_whole_scrollable_page(Browser browser)
    {
        //Arrange
        var (context, page) = await BrowserTest.OpenAsync(browser, "/actions", "Actions");
        try
        {
            var height = await page.EvaluateAsync<int>("document.documentElement.scrollHeight");

            //Act
            var png = await page.ScreenshotAsync(new PageScreenshotOptions { FullPage = true });

            //Assert
            var (width, pngHeight) = PngSize(png);
            width.Should().Be(1920);
            pngHeight.Should().BeGreaterThan(2400);
            Math.Abs(pngHeight - height).Should().BeLessThanOrEqualTo(1);
            page.ViewportSize.Height.Should().Be(1080);
            (await page.EvaluateAsync<int>("window.innerHeight")).Should().Be(1080);
        }
        finally
        {
            await context.CloseAsync();
        }
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task ScreenshotAsync_with_Clip_captures_that_area_and_writes_it_to_Path(Browser browser)
    {
        //Arrange
        var folder = Directory.CreateTempSubdirectory("playtest-shot-");
        var (context, page) = await BrowserTest.OpenAsync(browser, "/", "Home");
        try
        {
            var path = Path.Combine(folder.FullName, "deeper", "clip.png");

            //Act
            var png = await page.ScreenshotAsync(new PageScreenshotOptions { Clip = new Clip { X = 10, Y = 20, Width = 200, Height = 100 }, Path = path });

            //Assert
            PngSize(png).Should().Be((200, 100));
            (await File.ReadAllBytesAsync(path, TestContext.Current.CancellationToken)).Should().Equal(png);
        }
        finally
        {
            await context.CloseAsync();
            folder.Delete(true);
        }
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task ScreenshotAsync_trims_a_clip_to_the_viewport_and_refuses_one_outside_it(Browser browser)
    {
        //Arrange
        var (context, page) = await BrowserTest.OpenAsync(browser, "/", "Home");
        try
        {
            //Act
            var trimmed = await page.ScreenshotAsync(new PageScreenshotOptions { Clip = new Clip { X = 1900, Y = 1000, Width = 100, Height = 200 } });
            Func<Task> outside = () => page.ScreenshotAsync(new PageScreenshotOptions { Clip = new Clip { X = 3000, Y = 0, Width = 10, Height = 10 } });
            Func<Task> empty = () => page.ScreenshotAsync(new PageScreenshotOptions { Clip = new Clip { X = 0, Y = 0, Width = 0, Height = 10 } });

            //Assert
            PngSize(trimmed).Should().Be((20, 80));
            (await outside.Should().ThrowAsync<PlayTestException>()).WithMessage("Clipped area is either empty or outside the resulting image");
            (await empty.Should().ThrowAsync<PlayTestException>()).WithMessage("Expected options.clip.width to be greater than 0.");
        }
        finally
        {
            await context.CloseAsync();
        }
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task ScreenshotAsync_writes_jpeg_and_webp_and_takes_the_type_from_the_path(Browser browser)
    {
        //Arrange
        var folder = Directory.CreateTempSubdirectory("playtest-shot-");
        var (context, page) = await BrowserTest.OpenAsync(browser, "/", "Home");
        try
        {
            //Act
            var jpeg = await page.ScreenshotAsync(new PageScreenshotOptions { Type = ScreenshotType.Jpeg, Quality = 50 });
            var webp = await page.ScreenshotAsync(new PageScreenshotOptions { Type = ScreenshotType.Webp });
            var byPath = await page.ScreenshotAsync(new PageScreenshotOptions { Path = Path.Combine(folder.FullName, "shot.jpg") });
            Func<Task> gif = () => page.ScreenshotAsync(new PageScreenshotOptions { Path = Path.Combine(folder.FullName, "shot.gif") });
            Func<Task> pngQuality = () => page.ScreenshotAsync(new PageScreenshotOptions { Quality = 50 });

            //Assert
            jpeg.Take(2).Should().Equal(0xFF, 0xD8);
            System.Text.Encoding.ASCII.GetString(webp, 0, 4).Should().Be("RIFF");
            System.Text.Encoding.ASCII.GetString(webp, 8, 4).Should().Be("WEBP");
            byPath.Take(2).Should().Equal(0xFF, 0xD8);
            (await gif.Should().ThrowAsync<ArgumentException>()).WithMessage("path: unsupported mime type \"image/gif\"");
            (await pngQuality.Should().ThrowAsync<PlayTestException>()).WithMessage("options.quality is unsupported for the png screenshots");
        }
        finally
        {
            await context.CloseAsync();
            folder.Delete(true);
        }
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task ScreenshotAsync_with_OmitBackground_is_transparent_on_chromium_and_unsupported_on_firefox(Browser browser)
    {
        //Arrange
        var (context, page) = await BrowserTest.NewPageAsync(browser);
        try
        {
            // A blank document: nothing paints but the browser's default background.
            await page.GotoAsync("about:blank");

            //Act
            Func<Task<byte[]>> act = () => page.ScreenshotAsync(new PageScreenshotOptions { OmitBackground = true });

            //Assert
            if (browser == Browser.Firefox)
            {
                (await act.Should().ThrowAsync<PlayTestNotSupportedException>())
                    .WithMessage("Taking a screenshot without the page's default background is not supported on Firefox; this test cannot pass on Firefox.");
                // A JPEG has no transparency, so the option asks nothing of the browser there.
                (await page.ScreenshotAsync(new PageScreenshotOptions { OmitBackground = true, Type = ScreenshotType.Jpeg })).Take(2).Should().Equal(0xFF, 0xD8);
            }
            else
            {
                var stats = PixelStats.FromPng(await act());
                stats.Coverage(PixelColor.Transparent, 0).Should().Be(1.0);
                // The default background is back afterwards.
                PixelStats.FromPng(await page.ScreenshotAsync()).Coverage(PixelColor.White, 0).Should().Be(1.0);
            }
        }
        finally
        {
            await context.CloseAsync();
        }
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task ScreenshotAsync_hides_the_text_caret_unless_Caret_is_Initial(Browser browser)
    {
        //Arrange
        var (context, page) = await BrowserTest.OpenAsync(browser, "/actions", "Actions");
        try
        {
            var input = page.GetByTestId("focus-input");
            await input.FocusAsync();
            var box = await input.BoundingBoxAsync();
            // The inside of the field only (where the caret is drawn), 4 px in from its edges: the border and the focus
            // ring stay out of the picture. On Firefox a page is a window of its own, and another test's new window
            // takes the window focus away, which removes the focus ring (seen in full parallel runs: a ring in one
            // capture, none in the next); Chrome and Edge emulate focus for every page.
            var clip = new Clip { X = box.X + 4, Y = box.Y + 4, Width = box.Width - 8, Height = box.Height - 8 };
            // The field may still be settling (a busy machine): start from a settled picture.
            await page.ScreenshotAsync(new PageScreenshotOptions { Clip = clip, Stable = true });

            //Act
            var hidden = new System.Collections.Generic.List<string>();
            var shown = new System.Collections.Generic.List<string>();
            for (int i = 0; i < 5; i++)
            {
                hidden.Add(Convert.ToBase64String(await page.ScreenshotAsync(new PageScreenshotOptions { Clip = clip })));
                shown.Add(Convert.ToBase64String(await page.ScreenshotAsync(new PageScreenshotOptions { Clip = clip, Caret = ScreenshotCaret.Initial })));
                await Task.Delay(260, TestContext.Current.CancellationToken);
            }

            //Assert
            hidden.Distinct().Should().HaveCount(1, "a hidden caret never changes the picture");
            if (browser != Browser.Firefox)
            {
                // Chrome and Edge draw the blinking caret when it is left as it is.
                shown.Distinct().Count().Should().BeGreaterThan(1);
            }
            else
            {
                // Firefox's captures never show the caret.
                shown.Distinct().Should().HaveCount(1);
            }
        }
        finally
        {
            await context.CloseAsync();
        }
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task ScreenshotAsync_with_Animations_Disabled_stops_animations_on_chromium_and_is_unsupported_on_firefox(Browser browser)
    {
        //Arrange
        var (context, page) = await OpenCanvasAsync(browser);
        try
        {
            var spinner = await page.GetByTestId("spinner").BoundingBoxAsync();
            var clip = new Clip { X = spinner.X - 8, Y = spinner.Y - 8, Width = spinner.Width + 16, Height = spinner.Height + 16 };

            //Act
            Func<Task<byte[]>> stopped = () => page.ScreenshotAsync(new PageScreenshotOptions { Clip = clip, Animations = ScreenshotAnimations.Disabled });

            //Assert
            if (browser == Browser.Firefox)
            {
                (await stopped.Should().ThrowAsync<PlayTestNotSupportedException>())
                    .WithMessage("Stopping animations for a screenshot is not supported on Firefox; this test cannot pass on Firefox.");
                return;
            }
            var first = await stopped();
            await Task.Delay(150, TestContext.Current.CancellationToken);
            var second = await stopped();
            // An infinite animation is shown at its start every time.
            second.Should().Equal(first, "an infinite animation is stopped at its start");
            // The finite slide (4 s from when the page appeared) was run to its end: the square stays there.
            var slid = await page.GetByTestId("slow-slider").BoundingBoxAsync();
            await Task.Delay(300, TestContext.Current.CancellationToken);
            var after = await page.GetByTestId("slow-slider").BoundingBoxAsync();
            after.X.Should().BeApproximately(slid.X, 0.5f, "the finite slide was run to its end");
            // And the infinite one turns again afterwards.
            var running1 = await page.ScreenshotAsync(new PageScreenshotOptions { Clip = clip });
            await Task.Delay(150, TestContext.Current.CancellationToken);
            var running2 = await page.ScreenshotAsync(new PageScreenshotOptions { Clip = clip });
            running2.Should().NotEqual(running1, "the infinite animation turns again after the capture");
        }
        finally
        {
            await context.CloseAsync();
        }
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task ScreenshotAsync_with_Stable_waits_until_the_area_has_settled(Browser browser)
    {
        //Arrange
        var (context, page) = await OpenCanvasAsync(browser);
        try
        {
            var spinner = await page.GetByTestId("spinner").BoundingBoxAsync();
            var section = await page.GetByTestId("animation-section").BoundingBoxAsync();
            var slider = await page.GetByTestId("slow-slider").BoundingBoxAsync();
            // The slider's track: right of the turning square, to the section's right edge.
            float left = spinner.X + spinner.Width + 4;
            var clip = new Clip { X = left, Y = slider.Y - 2, Width = section.X + section.Width - left, Height = slider.Height + 4 };
            var clock = System.Diagnostics.Stopwatch.StartNew();

            //Act
            var settled = await page.ScreenshotAsync(new PageScreenshotOptions { Clip = clip, Stable = true });
            var elapsed = clock.Elapsed;
            var later = await page.ScreenshotAsync(new PageScreenshotOptions { Clip = clip });

            //Assert
            later.Should().Equal(settled);
            elapsed.Should().BeGreaterThan(TimeSpan.FromMilliseconds(200), "the slide was still running when the capture started");
        }
        finally
        {
            await context.CloseAsync();
        }
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task ScreenshotAsync_with_Stable_times_out_on_an_endless_animation(Browser browser)
    {
        //Arrange
        var (context, page) = await OpenCanvasAsync(browser);
        try
        {
            var spinner = await page.GetByTestId("spinner").BoundingBoxAsync();
            var clip = new Clip { X = spinner.X - 8, Y = spinner.Y - 8, Width = spinner.Width + 16, Height = spinner.Height + 16 };

            //Act
            Func<Task> act = () => page.ScreenshotAsync(new PageScreenshotOptions { Clip = clip, Stable = true, Timeout = 1000 });

            //Assert
            var thrown = await act.Should().ThrowAsync<TimeoutException>();
            thrown.WithMessage("Timeout 1000ms exceeded.*two consecutive identical screenshots*");
        }
        finally
        {
            await context.CloseAsync();
        }
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task ScreenshotAsync_of_the_canvas_page_shows_the_2D_picture(Browser browser)
    {
        //Arrange
        var (context, page) = await OpenCanvasAsync(browser);
        try
        {
            var canvas = page.GetByTestId("canvas-2d");
            await Assertions.Expect(canvas).ToHaveAttributeAsync("data-state", "ready");
            var box = await canvas.BoundingBoxAsync();

            //Act
            var png = await page.ScreenshotAsync(new PageScreenshotOptions { Clip = new Clip { X = box.X, Y = box.Y, Width = box.Width, Height = box.Height } });

            //Assert
            var stats = PixelStats.FromPng(png);
            stats.Coverage(PixelColor.Parse("#1e3a8a")).Should().BeGreaterThan(0.4);
            stats.Coverage(PixelColor.Parse("#ef4444")).Should().BeGreaterThan(0.05);
            stats.Coverage(PixelColor.Parse("#22c55e")).Should().BeGreaterThan(0.08);
            stats.Coverage(PixelColor.Parse("#facc15")).Should().BeGreaterThan(0.05);
        }
        finally
        {
            await context.CloseAsync();
        }
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task ScreenshotAsync_after_a_full_page_capture_is_quick_beside_a_popup(Browser browser)
    {
        //Arrange
        var (context, page) = await BrowserTest.OpenAsync(browser, "/popups", "Popups");
        try
        {
            var popup = await page.RunAndWaitForPopupAsync(() => page.GetByRole(AriaRole.Button, new() { Name = "Open with window.open" }).ClickAsync());
            await Assertions.Expect(popup.GetByTestId("popup-target-marker")).ToBeVisibleAsync();
            await page.GotoAsync(await BrowserTest.SiteUrlAsync("/actions"));
            await BrowserTest.WaitForTitleAsync(page, "Actions - PlayTest Site");
            await page.ScreenshotAsync(new PageScreenshotOptions { FullPage = true });
            var clock = System.Diagnostics.Stopwatch.StartNew();

            //Act
            var png = await page.ScreenshotAsync(new PageScreenshotOptions { Timeout = 10000 });

            //Assert
            PngSize(png).Should().Be((1920, 1080));
            clock.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(1.5), "a capture after a full-page capture must not wait for a frame (Chrome and Edge did, beside a popup, before CDPScreenshotNewSurface)");
        }
        finally
        {
            await context.CloseAsync();
        }
    }
}
