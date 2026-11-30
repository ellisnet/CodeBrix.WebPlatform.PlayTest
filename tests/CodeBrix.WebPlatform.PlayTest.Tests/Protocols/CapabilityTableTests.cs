using System;
using System.Linq;
using CodeBrix.WebPlatform.PlayTest.Protocols;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Protocols;

public class CapabilityTableTests
{
    [Fact]
    public void Require_throws_the_exact_not_supported_message()
    {
        //Arrange
        Action act = () => CapabilityTable.Require(Capability.WebSocketFrames, Browser.Firefox);

        //Act
        var thrown = act.Should().ThrowExactly<PlayTestNotSupportedException>().And;

        //Assert
        thrown.Message.Should().Be("Reading WebSocket frames is not supported on Firefox; this test cannot pass on Firefox.");
        thrown.Should().BeAssignableTo<PlayTestException>();
    }

    [Fact]
    public void Require_does_nothing_for_a_supported_capability()
        => FluentActions.Invoking(() => CapabilityTable.Require(Capability.WebSocketFrames, Browser.Chrome)).Should().NotThrow();

    [Fact]
    public void Get_has_a_cell_for_every_capability_and_browser()
    {
        //Arrange
        var browsers = Enum.GetValues<Browser>();

        //Act
        var cells = CapabilityTable.All.SelectMany(c => browsers.Select(b => (c, b, CapabilityTable.Get(c, b)))).ToList();

        //Assert
        cells.Should().HaveCount(CapabilityTable.All.Count * browsers.Length);
        cells.Should().OnlyContain(x => x.Item3.IsSupported ? !string.IsNullOrEmpty(x.Item3.Route) : !string.IsNullOrEmpty(x.Item3.Reason));
        CapabilityTable.All.Should().OnlyContain(c => !string.IsNullOrEmpty(CapabilityTable.Describe(c)));
    }

    [Fact]
    public void Unsupported_is_empty_for_chrome_and_edge()
    {
        //Act
        var chrome = CapabilityTable.Unsupported(Browser.Chrome);
        var edge = CapabilityTable.Unsupported(Browser.Edge);

        //Assert
        chrome.Should().BeEmpty();
        edge.Should().BeEmpty();
    }

    [Fact]
    public void Unsupported_lists_the_firefox_gaps_found_by_the_probes()
        => CapabilityTable.Unsupported(Browser.Firefox).Should().BeEquivalentTo(new[]
        {
            Capability.LocateByRoleIncludingHidden,
            Capability.AccessibleNameAndRole,
            Capability.FullAccessibilityTree,
            Capability.ElementProperties,
            Capability.TouchInput,
            Capability.PenInput,
            Capability.Html5DragAndDrop,
            Capability.CancelDownload,
            Capability.ColorSchemeNoPreference,
            Capability.OtherMediaFeatures,
            Capability.TouchScreenEmulation,
            Capability.WebSocketFrames,
            Capability.WebSocketClose,
            Capability.UndisplayedErrorBody,
            Capability.ReplaceStartedResponse,
            Capability.ChangeResponseContentType,
            Capability.ScreenshotWithoutBackground,
            Capability.ScreenshotAnimationsStopped,
            Capability.WebGpu,
            Capability.AudioObservation,
        });

    [Fact]
    public void NotSupportedMessage_names_the_browser_twice()
        => CapabilityTable.NotSupportedMessage(Capability.AudioObservation, Browser.Firefox)
            .Should().Be("Observing audio contexts is not supported on Firefox; this test cannot pass on Firefox.");

    [Fact]
    public void Supports_reads_the_column_of_its_browser()
        => new BrowserCapabilities(Browser.Firefox).Supports(Capability.WebGpu).Should().BeFalse();
}
