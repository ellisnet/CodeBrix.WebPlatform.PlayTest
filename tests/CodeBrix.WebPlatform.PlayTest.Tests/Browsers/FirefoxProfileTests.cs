using CodeBrix.WebPlatform.PlayTest.Browsers;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Browsers;

public class FirefoxProfileTests
{
    [Fact]
    public void BuildArguments_uses_the_proved_command_line()
        => FirefoxProfile.BuildArguments(new BrowserLaunchOptions(), "/tmp/p/profile")
            .Should().Equal("--headless", "--no-remote", "--profile", "/tmp/p/profile", "--remote-debugging-port=0", "about:blank");

    [Fact]
    public void BuildUserJs_writes_the_defaults_and_the_download_folder()
    {
        //Act
        var text = FirefoxProfile.BuildUserJs(new BrowserLaunchOptions(), "/tmp/p/downloads");

        //Assert
        text.Should().Contain("user_pref(\"browser.download.dir\", \"/tmp/p/downloads\");\n");
        text.Should().Contain("user_pref(\"layout.css.prefers-color-scheme.content-override\", 1);\n");
        text.Should().Contain("user_pref(\"media.autoplay.default\", 0);\n");
        text.Should().Contain("user_pref(\"media.volume_scale\", \"0.0\");\n");
        text.Should().Contain("user_pref(\"services.settings.server\", \"http://127.0.0.1:9/remote-settings-disabled\");\n");
        text.Should().NotContain("dom.webgpu.enabled");
    }

    [Fact]
    public void BuildUserJs_follows_the_options()
    {
        //Act
        var text = FirefoxProfile.BuildUserJs(new BrowserLaunchOptions { DarkColorScheme = true, AllowAutoplay = false, Muted = false, WebGpu = WebGpuLaunchMode.Unavailable }, "/d");

        //Assert
        text.Should().Contain("user_pref(\"layout.css.prefers-color-scheme.content-override\", 0);\n");
        text.Should().Contain("user_pref(\"media.autoplay.default\", 1);\n");
        text.Should().NotContain("media.volume_scale");
        text.Should().Contain("user_pref(\"dom.webgpu.enabled\", false);\n");
    }

    [Fact]
    public void BuildArguments_leaves_out_headless_for_a_headed_launch()
        => FirefoxProfile.BuildArguments(new BrowserLaunchOptions { Headless = false }, "/tmp/p/profile")
            .Should().Equal("--no-remote", "--profile", "/tmp/p/profile", "--remote-debugging-port=0", "about:blank");

    [Fact]
    public void BuildUserJs_never_turns_webgpu_on_when_it_is_requested()
        => FirefoxProfile.BuildUserJs(new BrowserLaunchOptions { WebGpu = WebGpuLaunchMode.Available }, "/d").Should().NotContain("webgpu");

    [Fact]
    public void Quote_escapes_backslashes_and_quotes()
        => FirefoxProfile.Quote("C:\\Temp\\\"x\"").Should().Be("\"C:\\\\Temp\\\\\\\"x\\\"\"");
}
