using System;
using System.IO;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Tests.Support;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Engine;

public partial class LocatorImplTests
{
    /// <summary>The whole-pixel size that encloses a box (the familiar rule for element captures).</summary>
    private static (int Width, int Height) Enclosing(LocatorBoundingBoxResult box)
        => ((int)(Math.Ceiling(box.X + box.Width - 1e-3) - Math.Floor(box.X + 1e-3)), (int)(Math.Ceiling(box.Y + box.Height - 1e-3) - Math.Floor(box.Y + 1e-3)));

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task ScreenshotAsync_captures_the_element_to_its_box(Browser browser)
    {
        //Arrange
        var folder = Directory.CreateTempSubdirectory("playtest-shot-");
        var (context, page) = await PageImplTests.OpenCanvasAsync(browser);
        try
        {
            var canvas = page.GetByTestId("canvas-2d");
            await Assertions.Expect(canvas).ToHaveAttributeAsync("data-state", "ready");
            var path = Path.Combine(folder.FullName, "canvas.png");

            //Act
            var png = await canvas.ScreenshotAsync(new LocatorScreenshotOptions { Path = path });
            var box = await canvas.BoundingBoxAsync();

            //Assert
            var (width, height) = PageImplTests.PngSize(png);
            var expected = Enclosing(box);
            Math.Abs(width - expected.Width).Should().BeLessThanOrEqualTo(1);
            Math.Abs(height - expected.Height).Should().BeLessThanOrEqualTo(1);
            var stats = PixelStats.FromPng(png);
            stats.Coverage(PixelColor.Parse("#1e3a8a")).Should().BeGreaterThan(0.4);
            stats.Coverage(PixelColor.Parse("#22c55e")).Should().BeGreaterThan(0.08);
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
    public async Task ScreenshotAsync_scrolls_an_element_below_the_fold_into_view(Browser browser)
    {
        //Arrange
        var (context, page) = await ActionsAsync(browser);
        try
        {
            var far = page.GetByTestId("far-button");

            //Act
            var png = await far.ScreenshotAsync();
            var box = await far.BoundingBoxAsync();

            //Assert
            var (width, height) = PageImplTests.PngSize(png);
            Math.Abs(width - Enclosing(box).Width).Should().BeLessThanOrEqualTo(1);
            Math.Abs(height - Enclosing(box).Height).Should().BeLessThanOrEqualTo(1);
            box.Y.Should().BeLessThan(1080);
            PixelStats.FromPng(png).IsUniform.Should().BeFalse();
        }
        finally
        {
            await context.CloseAsync();
        }
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task ScreenshotAsync_waits_for_the_element_to_appear(Browser browser)
    {
        //Arrange
        var (context, page) = await ActionsAsync(browser);
        try
        {
            //Act
            var png = await page.GetByTestId("appears-later").ScreenshotAsync(new LocatorScreenshotOptions { Stable = true });

            //Assert
            var (width, height) = PageImplTests.PngSize(png);
            width.Should().BeGreaterThan(10);
            height.Should().BeGreaterThan(10);
        }
        finally
        {
            await context.CloseAsync();
        }
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task ScreenshotAsync_of_a_hidden_element_times_out_with_the_call_log(Browser browser)
    {
        //Arrange
        var (context, page) = await BrowserTest.OpenAsync(browser, "/locators", "Locators");
        try
        {
            //Act
            Func<Task> act = () => page.GetByTestId("hidden-display").ScreenshotAsync(new LocatorScreenshotOptions { Timeout = 1500 });

            //Assert
            var thrown = await act.Should().ThrowAsync<TimeoutException>();
            thrown.WithMessage("Timeout 1500ms exceeded.*hidden-display*attempting screenshot action*");
        }
        finally
        {
            await context.CloseAsync();
        }
    }
}
