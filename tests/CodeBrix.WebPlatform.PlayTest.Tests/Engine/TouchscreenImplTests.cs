using System;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Tests.Support;
using SilverAssertions;
using Xunit;
using static CodeBrix.WebPlatform.PlayTest.Assertions;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Engine;

/// <summary>The touch screen of a page: taps in a touch-enabled context.</summary>
[Trait("Category", "Integration")]
public class TouchscreenImplTests
{
    private static Task<(CodeBrix.WebPlatform.PlayTest.Engine.BrowserContextImpl Context, CodeBrix.WebPlatform.PlayTest.Engine.PageImpl Page)> InputAsync(Browser browser, BrowserNewContextOptions options = null)
        => BrowserTest.OpenAsync(browser, "/input", "Keyboard and pointer", options);

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task TapAsync_taps_in_a_touch_context_and_fails_at_once_without_one(Browser browser)
    {
        //Arrange
        var touchOptions = new BrowserNewContextOptions { HasTouch = true };
        if (browser == Browser.Firefox)
        {
            // Firefox cannot make a page see a touch screen, so a touch-enabled context cannot be made.
            Func<Task> touchContext = () => BrowserTest.NewContextAsync(browser, touchOptions);
            await touchContext.Should().ThrowAsync<PlayTestNotSupportedException>()
                .WithMessage("Emulating a touch screen is not supported on Firefox; this test cannot pass on Firefox.");
            return;
        }
        var (context, page) = await InputAsync(browser, touchOptions);
        await using var owner = context;
        var (plainContext, plainPage) = await InputAsync(browser);
        await using var plainOwner = plainContext;
        var area = page.GetByRole(AriaRole.Button, new() { Name = "Touch area" });

        //Act
        await area.TapAsync();
        var box = await area.BoundingBoxAsync();
        await page.Touchscreen.TapAsync(box.X + 5, box.Y + 5);
        var touchPoints = await page.EvaluateAsync<int>("navigator.maxTouchPoints");
        Func<Task> withoutTouch = () => plainPage.GetByRole(AriaRole.Button, new() { Name = "Touch area" }).TapAsync();
        Func<Task> screenWithoutTouch = () => plainPage.Touchscreen.TapAsync(10, 10);

        //Assert
        touchPoints.Should().BeGreaterThan(0);
        await Expect(page.GetByTestId("input-log")).ToContainTextAsync("touchstart touches=1 changed=1");
        await Expect(page.GetByTestId("input-log")).ToContainTextAsync("touchend touches=0 changed=1");
        await Expect(page.GetByTestId("input-log-entry").Filter(new() { HasText = "tap" })).ToHaveCountAsync(2);
        await withoutTouch.Should().ThrowAsync<PlayTestException>().WithMessage("Tapping needs a touch-enabled context*");
        await screenWithoutTouch.Should().ThrowAsync<PlayTestException>().WithMessage("Tapping needs a touch-enabled context*");
    }
}
