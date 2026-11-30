using System;
using System.Text.Json;
using CodeBrix.WebPlatform.PlayTest.Protocols;
using CodeBrix.WebPlatform.PlayTest.Protocols.Chromium;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Evidence;

public class PlayTestWebGpuInfoTests
{
    private static BackendWebGpuStatus Status(string json, string featureStatus = null, string error = null)
    {
        using var document = JsonDocument.Parse(json);
        return ChromiumBackend.WebGpuStatus(document.RootElement.Clone(), error, featureStatus, null);
    }

    [Fact]
    public void An_adapter_answer_makes_webgpu_available()
    {
        //Act
        var info = new PlayTestWebGpuInfo(Browser.Chrome, PlayTestWebGpu.Available, Status("[\"intel\", \"gen-12lp\", \"\", \"\"]", "enabled"));

        //Assert
        info.IsAvailable.Should().BeTrue();
        info.AdapterVendor.Should().Be("intel");
        info.AdapterArchitecture.Should().Be("gen-12lp");
        info.AdapterDevice.Should().BeNull();
        info.UnavailableReason.Should().BeNull();
        info.FeatureStatus.Should().Be("enabled");
        FluentActions.Invoking(info.RequireAdapter).Should().NotThrow();
        info.ToString().Should().StartWith("Chrome: WebGPU adapter intel gen-12lp (requested Available; browser status enabled");
    }

    [Fact]
    public void No_adapter_on_chromium_fails_RequireAdapter_with_the_reason()
    {
        //Arrange
        var info = new PlayTestWebGpuInfo(Browser.Edge, PlayTestWebGpu.Available, Status("\"no-adapter\"", "unavailable_software"));

        //Act
        Action act = info.RequireAdapter;

        //Assert
        info.IsAvailable.Should().BeFalse();
        info.UnavailableReason.Should().Be("the browser gave the page no adapter (its WebGPU status: unavailable_software).");
        act.Should().Throw<PlayTestException>().Where(e => !(e is PlayTestNotSupportedException))
            .WithMessage("This test needs a WebGPU adapter, and Edge has none: the browser gave the page no adapter*");
    }

    [Fact]
    public void Unavailable_says_so()
        => new PlayTestWebGpuInfo(Browser.Chrome, PlayTestWebGpu.Unavailable, Status("\"no-adapter\"", "disabled_off")).UnavailableReason
            .Should().Be("PlayTestOptions.WebGpu is Unavailable for this application, so the browser was started without WebGPU.");

    [Fact]
    public void Firefox_without_webgpu_fails_RequireAdapter_with_the_firefox_message()
    {
        //Arrange
        var info = new PlayTestWebGpuInfo(Browser.Firefox, PlayTestWebGpu.Available, Status("null"));

        //Act
        Action act = info.RequireAdapter;

        //Assert
        info.IsAvailable.Should().BeFalse();
        info.UnavailableReason.Should().Be("Firefox offers no WebGPU here: its pages have no WebGPU interface (navigator.gpu).");
        act.Should().Throw<PlayTestNotSupportedException>().WithMessage("Using WebGPU is not supported on Firefox; this test cannot pass on Firefox.");
    }

    [Fact]
    public void A_probe_that_failed_says_why()
        => new PlayTestWebGpuInfo(Browser.Chrome, PlayTestWebGpu.Available, Status("null", error: "boom")).UnavailableReason
            .Should().Be("PlayTest could not ask the browser: boom");

    [Fact]
    public void A_chromium_page_without_the_interface_needs_a_secure_context()
        => new PlayTestWebGpuInfo(Browser.Chrome, PlayTestWebGpu.Available, Status("null", "enabled")).UnavailableReason
            .Should().StartWith("the page has no WebGPU interface (navigator.gpu): WebGPU needs a secure context");
}
