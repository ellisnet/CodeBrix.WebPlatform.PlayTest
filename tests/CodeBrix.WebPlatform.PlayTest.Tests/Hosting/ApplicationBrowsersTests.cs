using CodeBrix.WebPlatform.PlayTest.Hosting;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Hosting;

public class ApplicationBrowsersTests
{
    [Fact]
    public void LaunchSettings_mute_the_browser_and_allow_autoplay_by_default()
    {
        //Arrange
        var browsers = new ApplicationBrowsers(new PlayTestOptions { Audible = false, Headless = true, Theme = ApplicationTheme.Light }.ResolvePreferences());

        //Act
        var launch = browsers.LaunchSettings(Browser.Chrome, out float slowMo);

        //Assert
        launch.Muted.Should().BeTrue();
        launch.AllowAutoplay.Should().BeTrue();
        launch.Headless.Should().BeTrue();
        launch.DarkColorScheme.Should().BeFalse();
        slowMo.Should().Be(0);
    }

    [Fact]
    public void LaunchSettings_follow_the_application_code_options()
    {
        //Arrange
        var browsers = new ApplicationBrowsers(new PlayTestOptions { Audible = true, Headless = true, Theme = ApplicationTheme.Dark, SlowMo = 15 }.ResolvePreferences());

        //Act
        var launch = browsers.LaunchSettings(Browser.Firefox, out float slowMo);

        //Assert
        launch.Muted.Should().BeFalse();
        launch.AllowAutoplay.Should().BeTrue();
        launch.DarkColorScheme.Should().BeTrue();
        slowMo.Should().Be(15);
    }

    [Fact]
    public void LaunchSettings_offer_webgpu_unless_the_application_asks_for_none()
    {
        //Arrange
        var preferences = new PlayTestOptions { Headless = true }.ResolvePreferences();

        //Act
        var available = new ApplicationBrowsers(preferences).LaunchSettings(Browser.Chrome, out _);
        var unavailable = new ApplicationBrowsers(preferences, PlayTestWebGpu.Unavailable).LaunchSettings(Browser.Edge, out _);

        //Assert
        available.WebGpu.Should().Be(CodeBrix.WebPlatform.PlayTest.Browsers.WebGpuLaunchMode.Available);
        unavailable.WebGpu.Should().Be(CodeBrix.WebPlatform.PlayTest.Browsers.WebGpuLaunchMode.Unavailable);
    }

    [Fact]
    public void LaunchSettings_of_a_headed_application_have_a_window_and_the_headed_slow_motion()
    {
        //Arrange
        var browsers = new ApplicationBrowsers(new PlayTestOptions { Headless = false }.ResolvePreferences());

        //Act
        var launch = browsers.LaunchSettings(Browser.Chrome, out float slowMo);

        //Assert
        launch.Headless.Should().BeFalse();
        slowMo.Should().Be(250);
        CodeBrix.WebPlatform.PlayTest.Browsers.ChromiumArguments.Build(launch, "/tmp/p").Should().NotContain(a => a.StartsWith("--headless", System.StringComparison.Ordinal));
    }

    [Fact]
    public void WebGpuOf_is_null_before_the_browser_is_launched()
        => new ApplicationBrowsers(new PlayTestOptions().ResolvePreferences(), PlayTestWebGpu.Available, "http://127.0.0.1:1/").WebGpuOf(Browser.Chrome).Should().BeNull();
}
