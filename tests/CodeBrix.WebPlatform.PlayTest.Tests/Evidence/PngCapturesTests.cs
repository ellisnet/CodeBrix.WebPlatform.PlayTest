using System;
using CodeBrix.Imaging.Formats.Png;
using CodeBrix.WebPlatform.PlayTest.Evidence;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Evidence;

public class PngCapturesTests
{
    private static PixelColor Scene(int x, int y) => x < 20 && y < 10 ? TestPngs.Red : TestPngs.Navy;

    [Fact]
    public void ReadSize_reads_the_header_only()
        => PngCaptures.ReadSize(TestPngs.Encode(123, 45, Scene, withAlpha: false)).Should().Be((123, 45));

    [Fact]
    public void ReadSize_rejects_bytes_that_are_not_a_png()
        => ((Action)(() => PngCaptures.ReadSize([1, 2, 3, 4]))).Should().Throw<PlayTestException>();

    [Fact]
    public void AreIdentical_is_true_for_the_same_bytes()
    {
        //Arrange
        var png = TestPngs.Encode(64, 32, Scene, withAlpha: true);

        //Act
        var identical = PngCaptures.AreIdentical(png, (byte[])png.Clone());

        //Assert
        identical.Should().BeTrue();
    }

    [Fact]
    public void AreIdentical_is_true_for_the_same_pixels_encoded_differently()
    {
        //Arrange
        var fast = TestPngs.Encode(64, 32, Scene, withAlpha: true, PngCompressionLevel.BestSpeed);
        var small = TestPngs.Encode(64, 32, Scene, withAlpha: true, PngCompressionLevel.BestCompression, interlaced: true);
        var byHand = TestPngs.HandWritten(64, 32, Scene, withAlpha: true);

        //Act
        var identical = PngCaptures.AreIdentical(fast, small) && PngCaptures.AreIdentical(small, byHand);

        //Assert
        fast.AsSpan().SequenceEqual(small).Should().BeFalse();
        identical.Should().BeTrue();
    }

    [Fact]
    public void AreIdentical_is_true_for_an_opaque_rgb_and_an_rgba_encoding_of_one_picture()
        => PngCaptures.AreIdentical(TestPngs.Encode(16, 16, Scene, withAlpha: false), TestPngs.Encode(16, 16, Scene, withAlpha: true)).Should().BeTrue();

    [Fact]
    public void AreIdentical_is_false_when_one_channel_of_one_pixel_differs()
    {
        //Arrange
        var before = TestPngs.Encode(64, 32, Scene, withAlpha: true);
        var after = TestPngs.Encode(64, 32, (x, y) => x == 63 && y == 31 ? TestPngs.Navy with { B = 47 } : Scene(x, y), withAlpha: true);

        //Act
        var identical = PngCaptures.AreIdentical(before, after);

        //Assert
        identical.Should().BeFalse();
    }

    [Fact]
    public void AreIdentical_is_false_for_different_sizes()
        => PngCaptures.AreIdentical(TestPngs.Encode(64, 32, Scene, true), TestPngs.Encode(64, 33, Scene, true)).Should().BeFalse();

    [Fact]
    public void AreIdentical_reports_a_corrupt_capture()
    {
        //Arrange
        var good = TestPngs.Encode(64, 32, Scene, withAlpha: true);
        var corrupt = TestPngs.Encode(64, 32, Scene, withAlpha: true, PngCompressionLevel.BestSpeed);
        corrupt[TestPngs.IdatDataOffset(corrupt) + 5] ^= 0xFF;

        //Act
        var compare = () => PngCaptures.AreIdentical(good, corrupt);

        //Assert
        compare.Should().Throw<PlayTestException>().Which.Message.Should().Contain("could not be decoded");
    }

    [Fact]
    public void AreIdentical_reports_a_corrupt_compressed_stream_with_valid_checksums()
    {
        //Arrange
        var good = TestPngs.Encode(16, 16, Scene, withAlpha: true);
        var corrupt = TestPngs.CorruptCompressedStream(16, 16, withAlpha: true);

        //Act
        var compare = () => PngCaptures.AreIdentical(good, corrupt);

        //Assert
        compare.Should().Throw<PlayTestException>().Which.Message.Should().Contain("could not be decoded");
    }
}
