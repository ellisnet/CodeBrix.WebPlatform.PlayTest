using System;
using System.Linq;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Tests.Support;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Hosting;

public partial class PlayTestApplicationTests
{
    private static readonly PixelColor Navy = PixelColor.Parse("#1e3a8a");
    private static readonly PixelColor Red = PixelColor.Parse("#ef4444");
    private static readonly PixelColor Green = PixelColor.Parse("#22c55e");
    private static readonly PixelColor Yellow = PixelColor.Parse("#facc15");

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task WebGpu_Available_draws_the_webgpu_canvas_on_chromium_and_reports_no_adapter_on_firefox(Browser browser)
    {
        //Arrange
        await using var attached = await PlayTestApplication.AttachAsync(shared.BaseUrl, new PlayTestOptions { Browser = browser });
        Action early = () => _ = attached.WebGpu;
        early.Should().Throw<PlayTestException>().WithMessage("WebGpu is known once the application's " + browser + " browser has been launched*");

        //Act
        var page = await attached.NewPageAsync();
        var info = attached.WebGpu;
        await HostingSite.OpenAsync(page, "/canvas", "Canvas");

        //Assert
        attached.WebGpuOption.Should().Be(PlayTestWebGpu.Available);
        info.Browser.Should().Be(browser);
        info.Requested.Should().Be(PlayTestWebGpu.Available);
        if (browser == Browser.Firefox)
        {
            info.IsAvailable.Should().BeFalse();
            info.FeatureStatus.Should().BeNull();
            FluentActions.Invoking(info.RequireAdapter).Should().Throw<PlayTestNotSupportedException>()
                .WithMessage("Using WebGPU is not supported on Firefox; this test cannot pass on Firefox.");
            await Assertions.Expect(page.GetByTestId("webgpu-fallback")).ToHaveAttributeAsync("data-state", "unavailable");
            return;
        }
        info.IsAvailable.Should().BeTrue(info.ToString());
        info.FeatureStatus.Should().Be("enabled");
        info.AdapterVendor.Should().NotBeNullOrEmpty();
        FluentActions.Invoking(info.RequireAdapter).Should().NotThrow();
        var canvas = page.GetByTestId("webgpu-canvas");
        await Assertions.Expect(canvas).ToHaveAttributeAsync("data-state", "ready", new LocatorAssertionsToHaveAttributeOptions { Timeout = 15000 });
        var stats = PixelStats.FromPng(await canvas.ScreenshotAsync(new LocatorScreenshotOptions { Stable = true }));
        // GPU output is judged statistically (plan 9): the background and every shape are there in about their share.
        stats.Coverage(Navy, 12).Should().BeGreaterThan(0.4);
        stats.Coverage(Red, 12).Should().BeGreaterThan(0.05);
        stats.Coverage(Green, 12).Should().BeGreaterThan(0.08);
        stats.Coverage(Yellow, 12).Should().BeGreaterThan(0.05);
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task WebGpu_Unavailable_shows_the_application_fallback(Browser browser)
    {
        //Arrange
        await using var attached = await PlayTestApplication.AttachAsync(shared.BaseUrl, new PlayTestOptions { Browser = browser, WebGpu = PlayTestWebGpu.Unavailable });

        //Act
        var info = await attached.GetWebGpuAsync(browser);
        var page = await attached.NewPageAsync();
        await HostingSite.OpenAsync(page, "/canvas", "Canvas");

        //Assert
        info.IsAvailable.Should().BeFalse();
        info.Requested.Should().Be(PlayTestWebGpu.Unavailable);
        info.UnavailableReason.Should().Be("PlayTestOptions.WebGpu is Unavailable for this application, so the browser was started without WebGPU.");
        await Assertions.Expect(page.GetByTestId("webgpu-fallback")).ToHaveAttributeAsync("data-state", "unavailable");
        if (browser == Browser.Firefox)
        {
            FluentActions.Invoking(info.RequireAdapter).Should().Throw<PlayTestNotSupportedException>();
        }
        else
        {
            info.FeatureStatus.Should().NotBe("enabled");
            FluentActions.Invoking(info.RequireAdapter).Should().Throw<PlayTestException>().WithMessage("This test needs a WebGPU adapter, and " + browser + " has none: *");
        }
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task Audio_reports_a_running_audio_context_on_chromium_and_is_unsupported_on_firefox(Browser browser)
    {
        //Arrange
        await using var attached = await PlayTestApplication.AttachAsync(shared.BaseUrl, new PlayTestOptions { Browser = browser });
        var page = await attached.NewPageAsync();

        //Act
        await HostingSite.OpenAsync(page, "/audio?autostart", "Audio");

        //Assert
        attached.Audio.Audible.Should().BeFalse();
        attached.Audio.StartsWithoutUserGesture.Should().BeTrue();
        // Sound starts with no click: the page's own read-out says so in every browser.
        await Assertions.Expect(page.GetByTestId("audio-state")).ToHaveTextAsync("Audio context: running");
        if (browser == Browser.Firefox)
        {
            Func<Task> act = () => attached.Audio.WaitForRunningAsync(page);
            (await act.Should().ThrowAsync<PlayTestNotSupportedException>())
                .WithMessage("Observing audio contexts is not supported on Firefox; this test cannot pass on Firefox.");
            return;
        }
        var running = await attached.Audio.WaitForRunningAsync(page);
        running.Type.Should().Be("realtime");
        running.IsRunning.Should().BeTrue();
        running.CurrentTime.Should().BeGreaterThan(0);
        running.SampleRate.Should().BeGreaterThan(8000);
        var contexts = await attached.Audio.ContextsAsync(page);
        contexts.Should().Contain(c => c.Id == running.Id);
        // A new document starts without audio contexts.
        await HostingSite.OpenAsync(page, "/canvas", "Canvas");
        (await attached.Audio.ContextsAsync(page)).Should().BeEmpty();
    }

    [Fact]
    public async Task Audio_WaitForRunningAsync_times_out_on_a_page_without_sound()
    {
        //Arrange
        await using var attached = await PlayTestApplication.AttachAsync(shared.BaseUrl, new PlayTestOptions { Browser = Browser.Chrome });
        var page = await attached.NewPageAsync();
        await HostingSite.OpenAsync(page, "/forms", "Forms");

        //Act
        Func<Task> act = () => attached.Audio.WaitForRunningAsync(page, 500);

        //Assert
        (await act.Should().ThrowAsync<PlayTestException>())
            .WithMessage("Timed out after 500 ms waiting for a running audio context whose clock advances. Last seen: no audio context.");
    }
}
