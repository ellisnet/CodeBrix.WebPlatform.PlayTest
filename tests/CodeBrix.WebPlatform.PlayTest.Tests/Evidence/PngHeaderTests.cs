using System;
using CodeBrix.WebPlatform.PlayTest.Evidence;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Evidence;

public class PngHeaderTests
{
    [Fact]
    public void Read_gives_the_size_and_format_of_an_rgba_capture()
    {
        //Arrange
        var png = TestPngs.Encode(37, 21, (x, y) => TestPngs.Red, withAlpha: true);

        //Act
        var header = PngHeader.Read(png);

        //Assert
        header.Should().Be(new PngHeader(37, 21, 8, 6, false));
    }

    [Fact]
    public void Read_gives_the_size_and_format_of_a_hand_written_rgb_png()
        => PngHeader.Read(TestPngs.HandWritten(1920, 1080, (x, y) => TestPngs.Grey, withAlpha: false))
            .Should().Be(new PngHeader(1920, 1080, 8, 2, false));

    [Fact]
    public void Read_sees_an_interlaced_png()
        => PngHeader.Read(TestPngs.Encode(9, 9, (x, y) => TestPngs.Red, withAlpha: false, interlaced: true)).Interlaced.Should().BeTrue();

    [Fact]
    public void Read_needs_only_the_header_bytes()
    {
        //Arrange
        var png = TestPngs.Encode(640, 480, (x, y) => TestPngs.Red, withAlpha: true);

        //Act
        var header = PngHeader.Read(png.AsSpan(0, PngHeader.MinimumLength));

        //Assert
        (header.Width, header.Height).Should().Be((640, 480));
    }

    [Fact]
    public void Read_rejects_empty_bytes()
        => Problem([]).Should().Be("The screenshot bytes are empty; a PNG image was expected.");

    [Fact]
    public void Read_rejects_bytes_without_the_png_signature()
        => Problem([0xFF, 0xD8, 0xFF, 0xE0, 0, 0x10]).Should().StartWith("The bytes are not a PNG image: the PNG signature is missing");

    [Fact]
    public void Read_rejects_a_png_cut_short_inside_its_header()
        => Problem(TestPngs.Encode(4, 4, (x, y) => TestPngs.Red, true).AsSpan(0, 20).ToArray()).Should().StartWith("The PNG image is truncated");

    [Fact]
    public void Read_rejects_a_first_chunk_that_is_not_ihdr()
    {
        //Arrange
        var png = TestPngs.Encode(4, 4, (x, y) => TestPngs.Red, true);
        png[12] = (byte)'X';

        //Act
        var problem = Problem(png);

        //Assert
        problem.Should().Be("The PNG image is corrupt: its first chunk is not a valid IHDR header.");
    }

    [Fact]
    public void Read_rejects_a_zero_size()
    {
        //Arrange
        var png = TestPngs.Encode(4, 4, (x, y) => TestPngs.Red, true);
        png[16] = png[17] = png[18] = png[19] = 0;

        //Act
        var problem = Problem(png);

        //Assert
        problem.Should().StartWith("The PNG image is corrupt: its header gives an invalid size (0x4)");
    }

    [Fact]
    public void Read_rejects_an_invalid_colour_type_and_bit_depth()
    {
        //Arrange
        var png = TestPngs.Encode(4, 4, (x, y) => TestPngs.Red, true);
        png[24] = 4;

        //Act
        var problem = Problem(png);

        //Assert
        problem.Should().Contain("invalid colour type 6 with bit depth 4");
    }

    [Fact]
    public void TryRead_is_false_for_bytes_that_are_not_a_png()
        => PngHeader.TryRead("not a png at all, just some text"u8, out _).Should().BeFalse();

    private static string Problem(byte[] png)
    {
        var read = () => PngHeader.Read(png);
        return read.Should().Throw<PlayTestException>().Which.Message;
    }
}
