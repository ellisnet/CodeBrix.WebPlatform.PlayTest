using System;
using System.Diagnostics;
using System.Globalization;
using CodeBrix.WebPlatform.PlayTest.Evidence;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Evidence;

// PixelStats on synthetic regions: every measurement, from bytes made in the test itself.
public class PixelStatsTests
{
    private static readonly PixelColor Red = TestPngs.Red;
    private static readonly PixelColor Grey = TestPngs.Grey;
    private static readonly PixelColor Navy = TestPngs.Navy;

    // 10x10 grey with a red 3x2 block at (4, 5).
    private static PixelStats Block() => TestPngs.Stats(10, 10, (x, y) => x is >= 4 and < 7 && y is >= 5 and < 7 ? Red : Grey);

    // 10x10: the left 3 columns red, the rest navy.
    private static PixelStats Split() => TestPngs.Stats(10, 10, (x, y) => x < 3 ? Red : Navy);

    [Fact]
    public void FromPng_measures_an_rgb_capture()
    {
        //Arrange
        var png = TestPngs.Encode(10, 10, (x, y) => x < 3 ? Red : Navy, withAlpha: false);

        //Act
        var stats = PixelStats.FromPng(png);

        //Assert
        (stats.Width, stats.Height).Should().Be((10, 10));
        stats.Coverage(Red, 0).Should().Be(0.3);
        stats.GetPixel(0, 0).Should().Be(Red);
        stats.GetPixel(9, 9).Should().Be(Navy);
    }

    [Fact]
    public void FromPng_keeps_the_alpha_of_an_rgba_capture()
    {
        //Arrange
        var halfRed = Red with { A = 128 };
        var png = TestPngs.Encode(4, 4, (x, y) => y < 2 ? halfRed : PixelColor.Transparent, withAlpha: true);

        //Act
        var stats = PixelStats.FromPng(png);

        //Assert
        stats.GetPixel(1, 1).Should().Be(halfRed);
        stats.Coverage(halfRed, 0).Should().Be(0.5);
        stats.Coverage(Red, 0).Should().Be(0);
        stats.Coverage(PixelColor.Transparent, 0).Should().Be(0.5);
    }

    [Fact]
    public void FromPng_reports_corrupt_bytes_as_a_playtest_exception()
    {
        //Arrange
        var png = TestPngs.Encode(32, 32, (x, y) => Red, withAlpha: true);
        png[TestPngs.IdatDataOffset(png) + 2] ^= 0xFF;

        //Act
        var read = () => PixelStats.FromPng(png);

        //Assert
        read.Should().Throw<PlayTestException>().Which.Message.Should().Contain("could not be decoded");
    }

    [Fact]
    public void FromPng_reports_a_corrupt_compressed_stream_with_valid_checksums()
    {
        //Arrange
        var png = TestPngs.CorruptCompressedStream(16, 16, withAlpha: true);

        //Act
        var read = () => PixelStats.FromPng(png);

        //Assert
        read.Should().Throw<PlayTestException>().Which.Message.Should().StartWith("The PNG image (16x16, ").And.Contain("could not be decoded");
    }

    [Fact]
    public void FromPng_reports_bytes_that_are_not_a_png()
        => ((Action)(() => PixelStats.FromPng([1, 2, 3, 4]))).Should().Throw<PlayTestException>()
            .Which.Message.Should().StartWith("The bytes are not a PNG image");

    [Fact]
    public void FromPng_rejects_null()
        => ((Action)(() => PixelStats.FromPng(null))).Should().Throw<ArgumentNullException>();

    [Fact]
    public void IsBlank_is_true_for_transparent_and_for_black_pixels()
    {
        //Assert
        TestPngs.Stats(8, 8, (x, y) => PixelColor.Transparent).IsBlank.Should().BeTrue();
        TestPngs.Stats(8, 8, (x, y) => PixelColor.Black).IsBlank.Should().BeTrue();
        TestPngs.Stats(8, 8, (x, y) => x < 4 ? PixelColor.Black : Red with { A = 0 }).IsBlank.Should().BeTrue();
    }

    [Fact]
    public void IsBlank_is_false_when_one_pixel_was_drawn()
        => TestPngs.Stats(8, 8, (x, y) => x == 7 && y == 7 ? PixelColor.FromRgb(1, 0, 0) : PixelColor.Black).IsBlank.Should().BeFalse();

    [Fact]
    public void IsBlank_is_false_for_a_white_page()
        => TestPngs.Stats(8, 8, (x, y) => PixelColor.White).IsBlank.Should().BeFalse();

    [Fact]
    public void IsUniform_is_true_for_a_solid_colour_only()
    {
        //Arrange
        var solid = TestPngs.Stats(16, 9, (x, y) => Navy);

        //Assert
        solid.IsUniform.Should().BeTrue();
        solid.DistinctColorCount.Should().Be(1);
        solid.Coverage(Navy, 0).Should().Be(1);
        solid.DominantColor().Should().Be(Navy);
        solid.AverageColor().Should().Be(Navy);
        solid.LuminanceVariance().Should().Be(0);
        Block().IsUniform.Should().BeFalse();
    }

    [Fact]
    public void Coverage_gives_the_fractions_of_a_two_colour_split()
    {
        //Arrange
        var split = Split();

        //Assert
        split.Coverage(Red).Should().Be(0.3);
        split.Coverage(Navy).Should().Be(0.7);
        split.Coverage(Grey).Should().Be(0);
        split.DistinctColorCount.Should().Be(2);
    }

    [Fact]
    public void Coverage_counts_near_colours_within_the_tolerance_only()
    {
        //Arrange
        var split = Split();
        var nearRed = PixelColor.FromRgb((byte)(Red.R - 8), Red.G, (byte)(Red.B + 8));

        //Assert
        split.Coverage(nearRed).Should().Be(0.3);
        split.Coverage(nearRed, 7).Should().Be(0);
        split.Coverage(nearRed, 0).Should().Be(0);
    }

    [Fact]
    public void Coverage_compares_alpha_as_well()
        => Split().Coverage(Red with { A = 200 }, 8).Should().Be(0);

    [Fact]
    public void Coverage_rejects_a_negative_tolerance()
        => ((Action)(() => Split().Coverage(Red, -1))).Should().Throw<ArgumentOutOfRangeException>()
            .Which.ParamName.Should().Be("tolerance");

    [Fact]
    public void Bounds_is_the_box_around_the_content()
        => Block().Bounds(Grey).Should().Be(new PixelBounds(4, 5, 3, 2));

    [Fact]
    public void Bounds_is_null_when_every_pixel_is_background()
        => TestPngs.Stats(5, 5, (x, y) => Grey with { R = 130 }).Bounds(Grey).Should().BeNull();

    [Fact]
    public void Bounds_spans_scattered_content()
        => TestPngs.Stats(20, 12, (x, y) => (x, y) is (2, 9) or (17, 1) ? Red : Navy).Bounds(Navy).Should().Be(new PixelBounds(2, 1, 16, 9));

    [Fact]
    public void Centroid_is_the_middle_of_the_content()
    {
        //Act
        var centroid = Block().Centroid(Grey);

        //Assert
        centroid.Should().NotBeNull();
        centroid.Value.X.Should().BeApproximately(5.5, 1e-9);
        centroid.Value.Y.Should().BeApproximately(6.0, 1e-9);
    }

    [Fact]
    public void Centroid_is_null_when_every_pixel_is_background()
        => TestPngs.Stats(4, 4, (x, y) => Grey).Centroid(Grey).Should().BeNull();

    [Fact]
    public void DominantColor_is_the_most_frequent_colour()
        => Split().DominantColor().Should().Be(Navy);

    [Fact]
    public void DominantColor_breaks_a_tie_by_first_occurrence()
    {
        //Arrange
        var redFirst = TestPngs.Stats(10, 10, (x, y) => x < 5 ? Red : Navy);
        var navyFirst = TestPngs.Stats(10, 10, (x, y) => x < 5 ? Navy : Red);

        //Assert
        redFirst.DominantColor().Should().Be(Red);
        navyFirst.DominantColor().Should().Be(Navy);
    }

    [Fact]
    public void DominantColor_with_a_tolerance_groups_a_dithered_background()
    {
        //Arrange - the background is split over two neighbouring shades (30% and 30%); the object is 40%.
        var shade = Navy with { B = (byte)(Navy.B + 1) };
        var stats = TestPngs.Stats(10, 10, (x, y) => x < 4 ? Red : (x + y) % 2 == 0 ? Navy : shade);

        //Act
        var exact = stats.DominantColor();
        var grouped = stats.DominantColor(tolerance: 2);

        //Assert
        exact.Should().Be(Red);
        grouped.Should().NotBeNull();
        (grouped.Value == Navy || grouped.Value == shade).Should().BeTrue();
        stats.Coverage(grouped.Value, 2).Should().Be(0.6);
    }

    [Fact]
    public void DominantColor_with_a_tolerance_prefers_more_exact_matches_on_a_tie()
    {
        //Arrange - with tolerance 2 both shades cover every grey pixel; the 40% shade has more exact matches.
        var lighter = Grey with { R = 129, G = 129, B = 129 };
        var stats = TestPngs.Stats(10, 10, (x, y) => x < 4 ? Grey : lighter);

        //Act
        var dominant = stats.DominantColor(tolerance: 2);

        //Assert
        dominant.Should().Be(lighter);
    }

    [Fact]
    public void DominantColor_is_null_for_an_empty_region()
        => Split().Region(3, 3, 0, 4).DominantColor().Should().BeNull();

    [Fact]
    public void AverageColor_averages_each_channel()
    {
        //Arrange
        var stats = TestPngs.Stats(2, 1, (x, y) => x == 0 ? new PixelColor(0, 100, 255, 255) : new PixelColor(255, 101, 0, 0));

        //Act
        var average = stats.AverageColor();

        //Assert
        average.Should().Be(new PixelColor(128, 101, 128, 128));
    }

    [Fact]
    public void AverageColor_leaves_out_the_background()
        => Block().AverageColor(Grey).Should().Be(Red);

    [Fact]
    public void AverageColor_is_null_when_every_pixel_is_background()
        => Block().Region(0, 0, 4, 4).AverageColor(Grey).Should().BeNull();

    [Fact]
    public void DistinctColorCount_counts_every_colour()
        => TestPngs.Stats(16, 16, (x, y) => new PixelColor((byte)x, (byte)y, 0, 255)).DistinctColorCount.Should().Be(256);

    [Fact]
    public void Region_measures_one_rectangle_on_its_own()
    {
        //Act
        var block = Block().Region(4, 5, 3, 2);

        //Assert
        (block.Width, block.Height).Should().Be((3, 2));
        block.IsUniform.Should().BeTrue();
        block.GetPixel(0, 0).Should().Be(Red);
        Block().Region(new PixelBounds(3, 4, 5, 4)).Coverage(Red, 0).Should().Be(0.3);
    }

    [Fact]
    public void Region_of_the_found_bounds_is_the_content()
    {
        //Arrange
        var stats = Block();

        //Act
        var content = stats.Region(stats.Bounds(Grey).Value);

        //Assert
        content.Coverage(Red, 0).Should().Be(1);
    }

    [Theory]
    [InlineData(-1, 0, 2, 2)]
    [InlineData(0, -1, 2, 2)]
    [InlineData(0, 0, -1, 2)]
    [InlineData(0, 0, 2, -1)]
    [InlineData(9, 0, 2, 2)]
    [InlineData(0, 9, 2, 2)]
    [InlineData(0, 0, 11, 10)]
    [InlineData(int.MaxValue, 0, int.MaxValue, 1)]
    public void Region_rejects_a_rectangle_outside_the_region(int x, int y, int width, int height)
    {
        //Act
        var region = () => Block().Region(x, y, width, height);

        //Assert
        region.Should().Throw<ArgumentOutOfRangeException>().Which.Message.Should()
            .Contain($"The rectangle (x {x}, y {y}, {width}x{height}) must lie inside the region (0, 0, 10x10).");
    }

    [Fact]
    public void Region_may_be_empty()
        => Block().Region(10, 10, 0, 0).Coverage(Red).Should().Be(0);

    [Fact]
    public void GetPixel_rejects_a_pixel_outside_the_region()
    {
        //Assert
        ((Action)(() => Block().GetPixel(10, 0))).Should().Throw<ArgumentOutOfRangeException>().Which.ParamName.Should().Be("x");
        ((Action)(() => Block().GetPixel(0, -1))).Should().Throw<ArgumentOutOfRangeException>().Which.ParamName.Should().Be("y");
    }

    [Fact]
    public void Half_splits_the_region()
    {
        //Arrange
        var stats = TestPngs.Stats(5, 4, (x, y) => x < 2 ? Red : x == 2 ? Grey : Navy);

        //Assert
        stats.Half(PixelHalf.Left).IsUniform.Should().BeTrue();
        stats.Half(PixelHalf.Left).GetPixel(0, 0).Should().Be(Red);
        stats.Half(PixelHalf.Right).GetPixel(0, 0).Should().Be(Navy);
        stats.Half(PixelHalf.Top).Height.Should().Be(2);
        stats.Half(PixelHalf.Bottom).Height.Should().Be(2);
    }

    [Fact]
    public void MeanLuminance_is_rec_709()
    {
        //Arrange
        var stats = TestPngs.Stats(2, 2, (x, y) => PixelColor.FromRgb(255, 0, 0));

        //Assert
        stats.MeanLuminance().Should().BeApproximately(0.2126 * 255, 1e-9);
        Block().MeanLuminance(Grey).Should().BeApproximately(0.2126 * 220 + 0.7152 * 30 + 0.0722 * 40, 1e-9);
        double.IsNaN(Block().Region(0, 0, 3, 3).MeanLuminance(Grey)).Should().BeTrue();
    }

    [Fact]
    public void LuminanceVariance_is_larger_for_more_contrast()
        => TestPngs.Stats(4, 4, (x, y) => x < 2 ? PixelColor.Black : PixelColor.White).LuminanceVariance()
            .Should().BeGreaterThan(Split().LuminanceVariance());

    [Fact]
    public void MirrorSymmetry_is_one_for_a_mirror_image()
    {
        //Arrange
        var symmetric = TestPngs.Stats(9, 4, (x, y) => x is 0 or 8 ? Red : Navy);

        //Assert
        symmetric.MirrorSymmetry(PixelAxis.Vertical).Should().Be(1);
        Split().MirrorSymmetry(PixelAxis.Vertical).Should().Be(0.4);
        Split().MirrorSymmetry(PixelAxis.Horizontal).Should().Be(1);
    }

    [Fact]
    public void Difference_measures_two_captures_of_one_size()
    {
        //Arrange
        var before = Split();
        var after = TestPngs.Stats(10, 10, (x, y) => x < 3 ? Red : y == 0 ? Navy with { G = 40 } : Navy);

        //Act
        var difference = after.Difference(before);

        //Assert
        difference.Should().Be(new PixelDifference(0.07, 10));
        after.Difference(before, tolerance: 10).ChangedFraction.Should().Be(0);
        before.Difference(before).Should().Be(new PixelDifference(0, 0));
    }

    [Fact]
    public void Difference_rejects_captures_of_different_sizes()
        => ((Action)(() => Split().Difference(Block().Region(0, 0, 10, 9)))).Should().Throw<ArgumentException>()
            .Which.Message.Should().StartWith("The captures differ in size (10x10 and 10x9).");

    [Fact]
    public void Difference_of_one_area_compares_regions()
    {
        //Arrange
        var before = Block();
        var after = TestPngs.Stats(10, 10, (x, y) => x == 0 && y == 0 ? Navy : x is >= 4 and < 7 && y is >= 5 and < 7 ? Red : Grey);

        //Act
        var area = after.Region(4, 4, 6, 6).Difference(before.Region(4, 4, 6, 6));

        //Assert
        area.ChangedFraction.Should().Be(0);
        after.Difference(before).ChangedFraction.Should().Be(0.01);
    }

    [Fact]
    public void DifferenceBounds_is_where_the_picture_changed()
    {
        //Arrange
        var before = Block();
        var after = TestPngs.Stats(10, 10, (x, y) => (x, y) is (1, 2) or (8, 3) ? Navy : before.GetPixel(x, y));

        //Assert
        after.DifferenceBounds(before).Should().Be(new PixelBounds(1, 2, 8, 2));
        before.DifferenceBounds(before).Should().BeNull();
    }

    [Fact]
    public void DiffersFrom_is_exact_with_no_tolerance()
    {
        //Arrange
        var before = Split();
        var same = Split();
        var oneChannel = TestPngs.Stats(10, 10, (x, y) => x == 9 && y == 9 ? Navy with { A = 254 } : before.GetPixel(x, y));

        //Assert
        same.DiffersFrom(before).Should().BeFalse();
        oneChannel.DiffersFrom(before).Should().BeTrue();
        oneChannel.DiffersFrom(before, tolerance: 1).Should().BeFalse();
    }

    [Fact]
    public void DiffersFrom_is_true_for_a_different_size()
        => Split().DiffersFrom(Split().Region(0, 0, 9, 10)).Should().BeTrue();

    [Fact]
    public void DiffersFrom_compares_pngs_of_one_run()
    {
        //Arrange
        var before = PixelStats.FromPng(TestPngs.Encode(10, 10, (x, y) => x < 3 ? Red : Navy, withAlpha: false));
        var again = PixelStats.FromPng(TestPngs.HandWritten(10, 10, (x, y) => x < 3 ? Red : Navy, withAlpha: true));
        var after = PixelStats.FromPng(TestPngs.Encode(10, 10, (x, y) => x < 4 ? Red : Navy, withAlpha: false));

        //Assert
        again.DiffersFrom(before).Should().BeFalse();
        after.DiffersFrom(before).Should().BeTrue();
        after.DifferenceBounds(before).Should().Be(new PixelBounds(3, 0, 1, 10));
    }

    // A full-HD capture like a WebGPU canvas: a dithered dark background (two shades), a shaded disc and two
    // solid panels. Decoding plus a typical set of measurements must stay far below 100 ms on the development
    // laptop; the bound asserted here is loose so a busy machine does not fail it.
    [Fact]
    public void FromPng_and_typical_measurements_of_a_full_hd_capture_are_fast()
    {
        //Arrange
        const int width = 1920, height = 1080;
        var shade = Navy with { B = (byte)(Navy.B + 1) };
        PixelColor Scene(int x, int y)
        {
            var dx = x - 960;
            var dy = y - 540;
            var d2 = dx * dx + dy * dy;
            if (d2 < 300 * 300) return PixelColor.FromRgb((byte)(255 - d2 / 900), (byte)(80 + dx / 8), (byte)(120 + dy / 8));
            if (x is >= 40 and < 440 && y is >= 40 and < 200) return Red;
            if (x is >= 1500 and < 1880 && y is >= 900 and < 1040) return Grey;
            return ((x * 7 + y * 13) % 5) < 2 ? shade : Navy;
        }
        var png = TestPngs.Encode(width, height, Scene, withAlpha: true);
        var reencoded = TestPngs.Encode(width, height, Scene, withAlpha: true, CodeBrix.Imaging.Formats.Png.PngCompressionLevel.BestSpeed);
        var other = PixelStats.FromPng(reencoded);
        Measure(png, other);

        //Act
        var timings = Measure(png, other);
        var identical = Stopwatch.StartNew();
        var same = PngCaptures.AreIdentical(png, reencoded);
        identical.Stop();

        //Assert
        same.Should().BeTrue();
        var report = string.Join(", ", Array.ConvertAll(timings.Steps, s => string.Create(CultureInfo.InvariantCulture, $"{s.Name} {s.Milliseconds:0.0} ms")));
        TestContext.Current.TestOutputHelper.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"1920x1080 RGBA PNG ({png.Length / 1024} KiB): {report}; typical total {timings.Typical:0.0} ms; AreIdentical of two encodings {identical.Elapsed.TotalMilliseconds:0.0} ms"));
        timings.Typical.Should().BeLessThan(1000);
    }

    private static (double Typical, (string Name, double Milliseconds)[] Steps) Measure(byte[] png, PixelStats other)
    {
        var steps = new (string, double)[11];
        var clock = Stopwatch.StartNew();
        double Lap() { var ms = clock.Elapsed.TotalMilliseconds; clock.Restart(); return ms; }
        var stats = PixelStats.FromPng(png);
        steps[0] = ("FromPng", Lap());
        _ = stats.IsBlank;
        steps[1] = ("IsBlank", Lap());
        _ = stats.IsUniform;
        steps[2] = ("IsUniform", Lap());
        _ = stats.Coverage(Navy);
        steps[3] = ("Coverage", Lap());
        _ = stats.Bounds(Navy);
        steps[4] = ("Bounds", Lap());
        _ = stats.DominantColor();
        steps[5] = ("DominantColor", Lap());
        _ = stats.AverageColor(Navy);
        steps[6] = ("AverageColor", Lap());
        _ = stats.Region(660, 240, 600, 600).MeanLuminance();
        steps[7] = ("Region+MeanLuminance", Lap());
        _ = stats.DiffersFrom(other);
        steps[8] = ("DiffersFrom", Lap());
        var typical = 0.0;
        for (var i = 0; i < 9; i++) typical += steps[i].Item2;
        _ = stats.DominantColor(tolerance: 8);
        steps[9] = ("DominantColor(8)", Lap());
        _ = stats.DistinctColorCount;
        steps[10] = ("DistinctColorCount", Lap());
        return (typical, steps);
    }

    [Fact]
    public void ToString_describes_the_region()
    {
        //Assert
        Split().ToString().Should().Be("10x10, 2 colours, dominant #1E1E2E, mean luminance 43.1");
        Split().Region(0, 0, 0, 0).ToString().Should().Be("0x0, empty");
    }
}
