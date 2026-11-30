using System;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Evidence;

public class PixelColorTests
{
    [Theory]
    [InlineData("#1E1E2E", 0x1E, 0x1E, 0x2E, 255)]
    [InlineData("1e1e2e", 0x1E, 0x1E, 0x2E, 255)]
    [InlineData("#1E1E2E80", 0x1E, 0x1E, 0x2E, 0x80)]
    [InlineData("#F0A", 0xFF, 0x00, 0xAA, 255)]
    [InlineData("#F0A8", 0xFF, 0x00, 0xAA, 0x88)]
    public void Parse_reads_the_four_css_hex_forms(string hex, int r, int g, int b, int a)
        => PixelColor.Parse(hex).Should().Be(new PixelColor((byte)r, (byte)g, (byte)b, (byte)a));

    [Theory]
    [InlineData("")]
    [InlineData("#")]
    [InlineData("#12")]
    [InlineData("#12345")]
    [InlineData("#1234567")]
    [InlineData("#GG0000")]
    [InlineData("red")]
    public void Parse_rejects_text_that_is_not_a_hex_colour(string hex)
    {
        //Act
        var parse = () => PixelColor.Parse(hex);

        //Assert
        parse.Should().Throw<FormatException>().And.Message.Should().Contain("is not a hex colour");
    }

    [Fact]
    public void Parse_rejects_null()
        => ((Action)(() => PixelColor.Parse(null))).Should().Throw<ArgumentNullException>();

    [Fact]
    public void FromArgb_takes_alpha_first_like_the_desktop_package()
        => PixelColor.FromArgb(10, 20, 30, 40).Should().Be(new PixelColor(20, 30, 40, 10));

    [Fact]
    public void FromRgb_is_opaque()
        => PixelColor.FromRgb(1, 2, 3).A.Should().Be(255);

    [Fact]
    public void ToString_writes_css_hex_with_alpha_only_when_not_opaque()
    {
        //Assert
        PixelColor.FromRgb(0x1E, 0x1E, 0x2E).ToString().Should().Be("#1E1E2E");
        new PixelColor(0x1E, 0x1E, 0x2E, 0x80).ToString().Should().Be("#1E1E2E80");
        PixelColor.Transparent.ToString().Should().Be("#00000000");
    }

    [Fact]
    public void named_colours_have_the_expected_channels()
    {
        //Assert
        PixelColor.Black.Should().Be(new PixelColor(0, 0, 0, 255));
        PixelColor.White.Should().Be(new PixelColor(255, 255, 255, 255));
        PixelColor.Transparent.Should().Be(new PixelColor(0, 0, 0, 0));
        default(PixelColor).Should().Be(PixelColor.Transparent);
    }
}
