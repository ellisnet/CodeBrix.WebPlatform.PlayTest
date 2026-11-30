using System;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Tests.Support;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Engine;

/// <summary>
/// A headed launch is the real browser window: one tiny smoke check of a second or two. It opens a window on the
/// desktop, so it runs only when a maintainer asks for it (PLAYTEST_SUITE_HEADED=1) on a host with a display; the
/// gate runs headless only and skips it.
/// </summary>
[Trait("Category", "Integration")]
public class HeadedLaunchTests
{
    [Fact]
    public async Task LaunchAsync_headed_opens_a_real_window_that_navigates()
    {
        //Arrange
        Assert.SkipUnless(SharedBrowsers.Headed, "A headed launch opens a window on the desktop: set PLAYTEST_SUITE_HEADED=1 to run it.");
        Assert.SkipWhen(OperatingSystem.IsLinux() && string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DISPLAY"))
                        && string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WAYLAND_DISPLAY")), "No display on this host.");
        var url = await BrowserTest.SiteUrlAsync("/");
        using var playTest = await PlayTest.CreateAsync();

        //Act
        await using var browser = await playTest.Chromium.LaunchAsync(new BrowserTypeLaunchOptions { Channel = "chrome", Headless = false, SlowMo = 100 });
        var page = await browser.NewPageAsync();
        var response = await page.GotoAsync(url);
        await BrowserTest.WaitForTitleAsync(page, "Home - PlayTest Site");
        var headless = await page.EvaluateAsync<bool>("navigator.userAgent.includes('Headless')");

        //Assert
        response.Status.Should().Be(200);
        headless.Should().BeFalse();
    }
}
