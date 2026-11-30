using System.Linq;
using CodeBrix.WebPlatform.PlayTest.Browsers;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Browsers;

public class ChromiumArgumentsTests
{
    [Fact]
    public void Build_uses_the_plan_defaults()
    {
        //Act
        var arguments = ChromiumArguments.Build(new BrowserLaunchOptions(), "/tmp/p");

        //Assert
        arguments[0].Should().Be("--user-data-dir=/tmp/p");
        arguments.Should().Contain("--headless=new");
        arguments.Should().Contain("--remote-debugging-port=0");
        arguments.Should().Contain("--mute-audio");
        arguments.Should().Contain("--autoplay-policy=no-user-gesture-required");
        arguments.Should().NotContain("--disable-gpu");
        arguments.Should().Contain("--enable-features=CDPScreenshotNewSurface");
        arguments.Should().Contain("--allow-pre-commit-input");
        arguments.Last().Should().Be("about:blank");
    }

    [Fact]
    public void Build_merges_every_feature_list_into_one_flag()
    {
        //Act
        var arguments = ChromiumArguments.Build(new BrowserLaunchOptions { WebGpu = WebGpuLaunchMode.Available }, "/tmp/p");

        //Assert
        arguments.Count(a => a.StartsWith("--disable-features=")).Should().Be(1);
        arguments.Count(a => a.StartsWith("--enable-features=")).Should().Be(1);
        arguments.Should().Contain("--enable-features=CDPScreenshotNewSurface,Vulkan");
        arguments.Should().Contain("--enable-gpu");
    }

    [Fact]
    public void Build_switches_webgpu_off_with_disable_gpu()
        => ChromiumArguments.Build(new BrowserLaunchOptions { WebGpu = WebGpuLaunchMode.Unavailable }, "/tmp/p").Should().Contain("--disable-gpu");

    [Fact]
    public void Build_leaves_out_headless_mute_and_autoplay_when_asked()
    {
        //Act
        var arguments = ChromiumArguments.Build(new BrowserLaunchOptions { Headless = false, Muted = false, AllowAutoplay = false }, "/tmp/p");

        //Assert
        arguments.Should().NotContain("--headless=new");
        arguments.Should().NotContain("--mute-audio");
        arguments.Should().NotContain(a => a.StartsWith("--autoplay-policy"));
    }
}
