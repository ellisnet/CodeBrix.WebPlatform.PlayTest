using System;
using System.IO;
using System.Linq;
using CodeBrix.Imaging;
using CodeBrix.WebPlatform.PlayTest.Evidence;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Evidence;

public class ImagingPngReaderTests
{
    // Every channel value appears somewhere, with partly and fully transparent pixels.
    private static PixelColor Varied(int x, int y) => new((byte)(x * 16 + y), (byte)(255 - x * 8), (byte)(y * 16), (byte)((x + y * 16) % 256));

    [Fact]
    public void Decode_reads_an_8_bit_rgb_png_as_opaque_rgba()
    {
        //Arrange
        var png = TestPngs.Encode(16, 16, Varied, withAlpha: false);

        //Act
        var image = ImagingPngReader.Decode(png);

        //Assert
        (image.Width, image.Height).Should().Be((16, 16));
        image.Pixels.Should().Equal(TestPngs.Rgba(16, 16, (x, y) => Varied(x, y) with { A = 255 }));
    }

    [Fact]
    public void Decode_keeps_transparency_unpremultiplied_in_an_8_bit_rgba_png()
    {
        //Arrange
        var png = TestPngs.Encode(16, 16, Varied, withAlpha: true);

        //Act
        var image = ImagingPngReader.Decode(png);

        //Assert
        image.Pixels.Should().Equal(TestPngs.Rgba(16, 16, Varied));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Decode_reads_a_hand_written_png_exactly(bool withAlpha)
    {
        //Arrange
        var png = TestPngs.HandWritten(16, 16, Varied, withAlpha);

        //Act
        var image = ImagingPngReader.Decode(png);

        //Assert
        image.Pixels.Should().Equal(TestPngs.Rgba(16, 16, (x, y) => withAlpha ? Varied(x, y) : Varied(x, y) with { A = 255 }));
    }

    [Fact]
    public void Decode_reads_an_interlaced_png()
        => ImagingPngReader.Decode(TestPngs.Encode(13, 7, Varied, withAlpha: true, interlaced: true)).Pixels
            .Should().Equal(TestPngs.Rgba(13, 7, Varied));

    [Fact]
    public void Decode_rejects_a_damaged_image_data_chunk()
    {
        //Arrange
        var png = TestPngs.Encode(32, 32, Varied, withAlpha: true);
        png[TestPngs.IdatDataOffset(png) + 3] ^= 0x5A;

        //Act
        var decode = () => ImagingPngReader.Decode(png);

        //Assert
        decode.Should().Throw<PlayTestException>().Which.Message.Should().StartWith("The PNG image (32x32, ");
    }

    [Fact]
    public void Decode_rejects_a_png_cut_short_in_its_image_data()
    {
        //Arrange
        var full = TestPngs.Encode(64, 64, Varied, withAlpha: true);
        var cut = full.Take(TestPngs.IdatDataOffset(full) + 40).ToArray();

        //Act
        var decode = () => ImagingPngReader.Decode(cut);

        //Assert
        decode.Should().Throw<PlayTestException>().Which.Message.Should().Contain("could not be decoded");
    }

    // Passes with the current CodeBrix.Imaging package (its InvalidDataException is converted by the workaround in
    // ImagingPngReader) and with a fixed package (an ImageFormatException, converted like every decode error).
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Decode_rejects_a_corrupt_compressed_stream_with_valid_checksums(bool withAlpha)
    {
        //Arrange
        var png = TestPngs.CorruptCompressedStream(16, 16, withAlpha);

        //Act
        var decode = () => ImagingPngReader.Decode(png);

        //Assert
        var thrown = decode.Should().Throw<PlayTestException>().Which;
        thrown.Message.Should().StartWith("The PNG image (16x16, ").And.Contain("could not be decoded");
        (thrown.InnerException is InvalidDataException or ImageFormatException).Should().BeTrue();
    }

    [Fact]
    public void RgbaImage_FromPng_rejects_a_corrupt_compressed_stream_with_valid_checksums()
        => ((Action)(() => RgbaImage.FromPng(TestPngs.CorruptCompressedStream(8, 8, withAlpha: false)))).Should().Throw<PlayTestException>();

    [Fact]
    public void Decode_rejects_bytes_that_are_not_a_png()
        => ((Action)(() => ImagingPngReader.Decode("GIF89a and more"u8.ToArray()))).Should().Throw<PlayTestException>()
            .Which.Message.Should().StartWith("The bytes are not a PNG image");

    [Fact]
    public void Decode_rejects_null()
        => ((Action)(() => ImagingPngReader.Decode(null))).Should().Throw<ArgumentNullException>();
}
