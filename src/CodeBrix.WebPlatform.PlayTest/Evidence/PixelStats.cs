using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using CodeBrix.WebPlatform.PlayTest.Evidence;

namespace CodeBrix.WebPlatform.PlayTest;

/// <summary>
/// Measurements over pixels captured in the running test - the PNG bytes a page or locator screenshot
/// returned - for content the page's elements cannot describe, such as a WebGPU or 2D canvas. It reads only
/// the bytes it is given: there are no files, no saved images and no baselines.
/// </summary>
/// <remarks>
/// Colours are compared per channel (red, green, blue, alpha), unpremultiplied; a tolerance is the largest
/// allowed absolute difference of any one channel (0 to 255). Luminance is Rec. 709 (0 to 255). Screenshots
/// are captured at scale 1, so a pixel here is a CSS pixel of the captured page or element.
/// The measurements are statistical by design: a GPU's output differs between machines and drivers, so
/// assertions use tolerances and fractions, never exact pixels from another machine. Exact comparison
/// (<see cref="DiffersFrom"/> and <see cref="Difference"/> with tolerance 0) is for two captures of the
/// same run. An instance never changes after it is created and may be shared between threads.
/// </remarks>
public sealed class PixelStats
{
    // How many of the most frequent exact colours DominantColor weighs when it is given a tolerance.
    internal const int DominantCandidates = 32;

    // RGBA8888, unpremultiplied, rows top to bottom.
    private readonly byte[] _pixels;
    private int _distinctColorCount = -1;
    private KeyValuePair<uint, ColorCount>[] _ranked;

    private PixelStats(byte[] pixels, int width, int height)
    {
        _pixels = pixels;
        Width = width;
        Height = height;
    }

    /// <summary>The region's width in pixels.</summary>
    public int Width { get; }

    /// <summary>The region's height in pixels.</summary>
    public int Height { get; }

    /// <summary>Measures a PNG captured in this test (the bytes a screenshot call returned).</summary>
    /// <param name="png">The PNG bytes: 8-bit RGB or RGBA as browsers write them, or any other valid PNG.</param>
    /// <returns>The measurements.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="png"/> is null.</exception>
    /// <exception cref="PlayTestException">The bytes are not a PNG image, or the image is corrupt; the message says which.</exception>
    public static PixelStats FromPng(byte[] png) => FromImage(RgbaImage.FromPng(png));

    internal static PixelStats FromImage(RgbaImage image) => new(image.Pixels, image.Width, image.Height);

    // Unpremultiplied RGBA8888 rows; the tests build synthetic regions with it.
    internal static PixelStats FromRgba(byte[] pixels, int width, int height) => FromImage(new RgbaImage(pixels, width, height));

    /// <summary>The colour of one pixel.</summary>
    /// <param name="x">The column.</param>
    /// <param name="y">The row.</param>
    /// <returns>The unpremultiplied colour.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The pixel lies outside the region.</exception>
    public PixelColor GetPixel(int x, int y)
    {
        if ((uint)x >= (uint)Width)
            throw new ArgumentOutOfRangeException(nameof(x), x, $"The column must be 0 to {Width - 1} (the region is {Width}x{Height}).");
        if ((uint)y >= (uint)Height)
            throw new ArgumentOutOfRangeException(nameof(y), y, $"The row must be 0 to {Height - 1} (the region is {Width}x{Height}).");
        var i = (y * Width + x) * 4;
        return new PixelColor(_pixels[i], _pixels[i + 1], _pixels[i + 2], _pixels[i + 3]);
    }

    /// <summary>A rectangle of this region, measured on its own.</summary>
    /// <param name="x">The left column.</param>
    /// <param name="y">The top row.</param>
    /// <param name="width">The width in pixels.</param>
    /// <param name="height">The height in pixels.</param>
    /// <returns>The measurements of the rectangle.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The rectangle does not lie inside the region.</exception>
    public PixelStats Region(int x, int y, int width, int height)
    {
        if (x < 0 || y < 0 || width < 0 || height < 0 || (long)x + width > Width || (long)y + height > Height)
            throw new ArgumentOutOfRangeException(nameof(width),
                $"The rectangle (x {x}, y {y}, {width}x{height}) must lie inside the region (0, 0, {Width}x{Height}).");
        if (x == 0 && y == 0 && width == Width && height == Height) return this;
        var pixels = new byte[width * height * 4];
        for (var row = 0; row < height; row++)
            Buffer.BlockCopy(_pixels, ((y + row) * Width + x) * 4, pixels, row * width * 4, width * 4);
        return new PixelStats(pixels, width, height);
    }

    /// <summary>A rectangle of this region, measured on its own - for example the bounds another measurement found.</summary>
    /// <param name="bounds">The rectangle.</param>
    /// <returns>The measurements of the rectangle.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The rectangle does not lie inside the region.</exception>
    public PixelStats Region(PixelBounds bounds) => Region(bounds.X, bounds.Y, bounds.Width, bounds.Height);

    /// <summary>One half of this region, measured on its own - for example to compare the mean luminance of
    /// the left and right halves of a lit object.</summary>
    /// <param name="half">Which half.</param>
    /// <returns>The measurements of that half.</returns>
    public PixelStats Half(PixelHalf half) => half switch
    {
        PixelHalf.Left => Region(0, 0, Width / 2, Height),
        PixelHalf.Right => Region(Width - Width / 2, 0, Width / 2, Height),
        PixelHalf.Top => Region(0, 0, Width, Height / 2),
        PixelHalf.Bottom => Region(0, Height - Height / 2, Width, Height / 2),
        _ => throw new ArgumentOutOfRangeException(nameof(half)),
    };

    /// <summary>The fraction of pixels (0 to 1) within <paramref name="tolerance"/> of <paramref name="color"/>;
    /// with tolerance 0, the fraction that match it exactly.</summary>
    /// <param name="color">The colour to count.</param>
    /// <param name="tolerance">The largest allowed difference of any channel (0 to 255).</param>
    /// <returns>The covered fraction; 0 for an empty region.</returns>
    public double Coverage(PixelColor color, int tolerance = 8)
    {
        CheckTolerance(tolerance);
        Span<byte> near = stackalloc byte[256];
        NearTable(near, color, tolerance);
        var count = 0;
        for (var i = 0; i < _pixels.Length; i += 4)
            if (IsNear(near, i)) count++;
        return PixelCount == 0 ? 0 : (double)count / PixelCount;
    }

    /// <summary>The number of different colours in the region.</summary>
    public int DistinctColorCount
    {
        get
        {
            if (_distinctColorCount >= 0) return _distinctColorCount;
            var values = Values;
            var colors = new HashSet<uint>();
            for (var i = 0; i < values.Length; i++)
                if (i == 0 || values[i] != values[i - 1]) colors.Add(values[i]);
            _distinctColorCount = colors.Count;
            return _distinctColorCount;
        }
    }

    /// <summary>True when every pixel has the same colour - for example an all-black or all-magenta canvas.</summary>
    public bool IsUniform => Values.Length == 0 || Values.IndexOfAnyExcept(Values[0]) < 0;

    /// <summary>True when every pixel is fully transparent or black: what a canvas holds when nothing was drawn
    /// or presented and it is captured on its own. A canvas inside a page screenshot shows the page's
    /// background through its transparent pixels instead: test that with <see cref="IsUniform"/>,
    /// <see cref="Coverage"/> or <see cref="Bounds"/> against the page background.</summary>
    public bool IsBlank
    {
        get
        {
            for (var i = 0; i < _pixels.Length; i += 4)
            {
                var transparent = _pixels[i + 3] == 0;
                var black = _pixels[i] == 0 && _pixels[i + 1] == 0 && _pixels[i + 2] == 0;
                if (!transparent && !black) return false;
            }
            return true;
        }
    }

    /// <summary>The colour the most pixels have. With a <paramref name="tolerance"/>, the colour that has the
    /// most pixels within the tolerance of it, weighing the <c>32</c> colours that occur most often exactly -
    /// so a background that the GPU dithered over a few neighbouring shades still wins over a solid object.
    /// A tie goes to the colour with more exact matches, then to the one that occurs first, reading from the
    /// top-left corner row by row.</summary>
    /// <param name="tolerance">The largest difference of any channel counted with a colour; 0 counts exact matches only.</param>
    /// <returns>A colour that occurs in the region, or null for an empty region.</returns>
    public PixelColor? DominantColor(int tolerance = 0)
    {
        CheckTolerance(tolerance);
        if (PixelCount == 0) return null;
        var entries = Ranked();
        if (tolerance == 0 || entries.Length == 1) return ToColor(entries[0].Key);
        var best = 0;
        long bestCovered = -1;
        for (var c = 0; c < Math.Min(DominantCandidates, entries.Length); c++)
        {
            var candidate = entries[c].Key;
            long covered = 0;
            foreach (var entry in entries)
                if (MaxDelta(candidate, entry.Key) <= tolerance) covered += entry.Value.Count;
            // Candidates arrive in (count, first occurrence) order, so a tie keeps the earlier one.
            if (covered > bestCovered)
            {
                bestCovered = covered;
                best = c;
            }
        }
        return ToColor(entries[best].Key);
    }

    /// <summary>The mean colour, each channel averaged on its own and rounded. With
    /// <paramref name="background"/> set, only the pixels that differ from it by more than
    /// <paramref name="tolerance"/> are averaged - the object, not its backdrop.</summary>
    /// <param name="background">The background colour to leave out, or null to average every pixel.</param>
    /// <param name="tolerance">The largest difference of any channel still counted as background.</param>
    /// <returns>The mean colour, or null when no pixel is averaged.</returns>
    public PixelColor? AverageColor(PixelColor? background = null, int tolerance = 8)
    {
        CheckTolerance(tolerance);
        Span<byte> near = stackalloc byte[256];
        if (background is { } bg) NearTable(near, bg, tolerance);
        var skip = background.HasValue;
        long r = 0, g = 0, b = 0, a = 0, count = 0;
        for (var i = 0; i < _pixels.Length; i += 4)
        {
            if (skip && IsNear(near, i)) continue;
            r += _pixels[i];
            g += _pixels[i + 1];
            b += _pixels[i + 2];
            a += _pixels[i + 3];
            count++;
        }
        if (count == 0) return null;
        return new PixelColor(Mean(r, count), Mean(g, count), Mean(b, count), Mean(a, count));
    }

    /// <summary>The smallest rectangle holding every pixel that differs from <paramref name="background"/> by
    /// more than <paramref name="tolerance"/>: where the content is.</summary>
    /// <param name="background">The background colour.</param>
    /// <param name="tolerance">The largest difference of any channel still counted as background.</param>
    /// <returns>The bounds, or null when every pixel is background.</returns>
    public PixelBounds? Bounds(PixelColor background, int tolerance = 8)
    {
        CheckTolerance(tolerance);
        Span<byte> near = stackalloc byte[256];
        NearTable(near, background, tolerance);
        int left = Width, top = Height, right = -1, bottom = -1;
        for (var y = 0; y < Height; y++)
        {
            var rowStart = y * Width * 4;
            for (var x = 0; x < Width; x++)
            {
                if (IsNear(near, rowStart + x * 4)) continue;
                if (x < left) left = x;
                if (x > right) right = x;
                if (y < top) top = y;
                bottom = y;
            }
        }
        return right < 0 ? null : new PixelBounds(left, top, right - left + 1, bottom - top + 1);
    }

    /// <summary>The mean position of every pixel that differs from <paramref name="background"/> by more than
    /// <paramref name="tolerance"/>, in pixels from the region's top-left corner (pixel centres at +0.5).</summary>
    /// <param name="background">The background colour.</param>
    /// <param name="tolerance">The largest difference of any channel still counted as background.</param>
    /// <returns>The centroid, or null when every pixel is background.</returns>
    public (double X, double Y)? Centroid(PixelColor background, int tolerance = 8)
    {
        CheckTolerance(tolerance);
        Span<byte> near = stackalloc byte[256];
        NearTable(near, background, tolerance);
        double sumX = 0, sumY = 0;
        long count = 0;
        for (var y = 0; y < Height; y++)
            for (var x = 0; x < Width; x++)
            {
                if (IsNear(near, (y * Width + x) * 4)) continue;
                sumX += x + 0.5;
                sumY += y + 0.5;
                count++;
            }
        return count == 0 ? null : (sumX / count, sumY / count);
    }

    /// <summary>The mean Rec. 709 luminance (0 to 255). With <paramref name="background"/> set, only the pixels
    /// that differ from it by more than <paramref name="tolerance"/> are averaged - the object, not its backdrop.</summary>
    /// <param name="background">The background colour to leave out, or null to average every pixel.</param>
    /// <param name="tolerance">The largest difference of any channel still counted as background.</param>
    /// <returns>The mean luminance, or NaN when no pixel is averaged.</returns>
    public double MeanLuminance(PixelColor? background = null, int tolerance = 8)
    {
        CheckTolerance(tolerance);
        Span<byte> near = stackalloc byte[256];
        if (background is { } b) NearTable(near, b, tolerance);
        var skip = background.HasValue;
        double sum = 0;
        long count = 0;
        for (var i = 0; i < _pixels.Length; i += 4)
        {
            if (skip && IsNear(near, i)) continue;
            sum += Luminance(i);
            count++;
        }
        return count == 0 ? double.NaN : sum / count;
    }

    /// <summary>The variance of the Rec. 709 luminance over every pixel: zero for a flat fill, larger for
    /// texture, shading and edges.</summary>
    /// <returns>The variance, or NaN for an empty region.</returns>
    public double LuminanceVariance()
    {
        if (PixelCount == 0) return double.NaN;
        // Deviations are taken per channel from exact integer means, so a flat fill gives exactly zero.
        long sumR = 0, sumG = 0, sumB = 0;
        for (var i = 0; i < _pixels.Length; i += 4)
        {
            sumR += _pixels[i];
            sumG += _pixels[i + 1];
            sumB += _pixels[i + 2];
        }
        double meanR = (double)sumR / PixelCount, meanG = (double)sumG / PixelCount, meanB = (double)sumB / PixelCount;
        double sum = 0;
        for (var i = 0; i < _pixels.Length; i += 4)
        {
            var d = 0.2126 * (_pixels[i] - meanR) + 0.7152 * (_pixels[i + 1] - meanG) + 0.0722 * (_pixels[i + 2] - meanB);
            sum += d * d;
        }
        return sum / PixelCount;
    }

    /// <summary>How mirror-symmetric the region is: the fraction of pixels (0 to 1) within
    /// <paramref name="tolerance"/> of their mirror image across the middle.</summary>
    /// <param name="axis">The mirror axis.</param>
    /// <param name="tolerance">The largest allowed difference of any channel.</param>
    /// <returns>1 for a perfect mirror image; 0 for an empty region.</returns>
    public double MirrorSymmetry(PixelAxis axis, int tolerance = 8)
    {
        if (!Enum.IsDefined(axis)) throw new ArgumentOutOfRangeException(nameof(axis));
        CheckTolerance(tolerance);
        var matching = 0;
        for (var y = 0; y < Height; y++)
            for (var x = 0; x < Width; x++)
            {
                var mirror = axis == PixelAxis.Vertical ? (y * Width + (Width - 1 - x)) * 4 : ((Height - 1 - y) * Width + x) * 4;
                if (MaxDelta(_pixels, (y * Width + x) * 4, _pixels, mirror) <= tolerance) matching++;
            }
        return PixelCount == 0 ? 0 : (double)matching / PixelCount;
    }

    /// <summary>Compares this capture with another of the same size taken in the same test - for example
    /// before and after an input that should change the picture. Compare one area of both with
    /// <c>a.Region(r).Difference(b.Region(r))</c>.</summary>
    /// <param name="other">The other capture.</param>
    /// <param name="tolerance">The largest channel change not counted as a change.</param>
    /// <returns>The changed fraction and the largest channel change.</returns>
    /// <exception cref="ArgumentException">The captures differ in size.</exception>
    public PixelDifference Difference(PixelStats other, int tolerance = 0)
    {
        CheckSameSize(other);
        CheckTolerance(tolerance);
        var changed = 0;
        var max = 0;
        for (var i = 0; i < _pixels.Length; i += 4)
        {
            var delta = MaxDelta(_pixels, i, other._pixels, i);
            if (delta > tolerance) changed++;
            if (delta > max) max = delta;
        }
        return new PixelDifference(PixelCount == 0 ? 0 : (double)changed / PixelCount, max);
    }

    /// <summary>The smallest rectangle holding every pixel that changed by more than
    /// <paramref name="tolerance"/> between this capture and another of the same size: where it changed.</summary>
    /// <param name="other">The other capture.</param>
    /// <param name="tolerance">The largest channel change not counted as a change.</param>
    /// <returns>The bounds of the change, or null when nothing changed.</returns>
    /// <exception cref="ArgumentException">The captures differ in size.</exception>
    public PixelBounds? DifferenceBounds(PixelStats other, int tolerance = 0)
    {
        CheckSameSize(other);
        CheckTolerance(tolerance);
        int left = Width, top = Height, right = -1, bottom = -1;
        for (var y = 0; y < Height; y++)
        {
            var rowStart = y * Width * 4;
            for (var x = 0; x < Width; x++)
            {
                var i = rowStart + x * 4;
                if (MaxDelta(_pixels, i, other._pixels, i) <= tolerance) continue;
                if (x < left) left = x;
                if (x > right) right = x;
                if (y < top) top = y;
                bottom = y;
            }
        }
        return right < 0 ? null : new PixelBounds(left, top, right - left + 1, bottom - top + 1);
    }

    /// <summary>True when the two captures differ: in size, or in any pixel by more than
    /// <paramref name="tolerance"/>. With tolerance 0 the comparison is exact - two captures of the same
    /// run, for example "an input changed the picture" or "two consecutive captures are identical".</summary>
    /// <param name="other">The other capture.</param>
    /// <param name="tolerance">The largest channel change not counted as a change.</param>
    /// <returns>True when anything differs.</returns>
    public bool DiffersFrom(PixelStats other, int tolerance = 0)
    {
        ArgumentNullException.ThrowIfNull(other);
        CheckTolerance(tolerance);
        if (other.Width != Width || other.Height != Height) return true;
        if (tolerance == 0) return !_pixels.AsSpan().SequenceEqual(other._pixels);
        for (var i = 0; i < _pixels.Length; i += 4)
            if (MaxDelta(_pixels, i, other._pixels, i) > tolerance) return true;
        return false;
    }

    /// <summary>Describes the region for assertion messages.</summary>
    /// <returns>The size, distinct-colour count, dominant colour and mean luminance.</returns>
    public override string ToString() => PixelCount == 0
        ? string.Create(CultureInfo.InvariantCulture, $"{Width}x{Height}, empty")
        : string.Create(CultureInfo.InvariantCulture,
            $"{Width}x{Height}, {DistinctColorCount} colours, dominant {DominantColor()}, mean luminance {MeanLuminance():0.0}");

    private int PixelCount => Width * Height;

    // One packed value per pixel (R in the lowest byte on little-endian hosts); used only for equality.
    private ReadOnlySpan<uint> Values => MemoryMarshal.Cast<byte, uint>(_pixels.AsSpan());

    // Every colour with its pixel count and first position, most frequent first, earlier first on a tie.
    // Computed once per instance (the pixels never change); a race only computes it twice.
    private KeyValuePair<uint, ColorCount>[] Ranked()
    {
        if (_ranked != null) return _ranked;
        var histogram = Histogram();
        var ranked = new KeyValuePair<uint, ColorCount>[histogram.Count];
        var at = 0;
        foreach (var entry in histogram) ranked[at++] = entry;
        if (_distinctColorCount < 0) _distinctColorCount = ranked.Length;
        Array.Sort(ranked, static (a, b) => a.Value.Count != b.Value.Count ? b.Value.Count.CompareTo(a.Value.Count) : a.Value.First.CompareTo(b.Value.First));
        _ranked = ranked;
        return ranked;
    }

    private Dictionary<uint, ColorCount> Histogram()
    {
        var values = Values;
        var histogram = new Dictionary<uint, ColorCount>();
        var i = 0;
        while (i < values.Length)
        {
            // Screenshots are mostly runs of one colour: count a run with one lookup.
            var value = values[i];
            var end = i + 1;
            while (end < values.Length && values[end] == value) end++;
            ref var entry = ref CollectionsMarshal.GetValueRefOrAddDefault(histogram, value, out var existed);
            if (!existed) entry.First = i;
            entry.Count += end - i;
            i = end;
        }
        return histogram;
    }

    private static PixelColor ToColor(uint value)
    {
        Span<byte> bytes = stackalloc byte[4];
        MemoryMarshal.Write(bytes, in value);
        return new PixelColor(bytes[0], bytes[1], bytes[2], bytes[3]);
    }

    // A lookup over channel values: bit 0 set where a value is within the tolerance of the red channel, bit 1
    // green, bit 2 blue, bit 3 alpha. A pixel is near the colour when its four lookups give all four bits.
    private static void NearTable(Span<byte> table, PixelColor color, int tolerance)
    {
        for (var v = 0; v < 256; v++)
            table[v] = (byte)((Math.Abs(v - color.R) <= tolerance ? 1 : 0)
                | (Math.Abs(v - color.G) <= tolerance ? 2 : 0)
                | (Math.Abs(v - color.B) <= tolerance ? 4 : 0)
                | (Math.Abs(v - color.A) <= tolerance ? 8 : 0));
    }

    private bool IsNear(ReadOnlySpan<byte> table, int i) =>
        ((table[_pixels[i]] & 1) | (table[_pixels[i + 1]] & 2) | (table[_pixels[i + 2]] & 4) | (table[_pixels[i + 3]] & 8)) == 15;

    private double Luminance(int i) => 0.2126 * _pixels[i] + 0.7152 * _pixels[i + 1] + 0.0722 * _pixels[i + 2];

    private void CheckSameSize(PixelStats other)
    {
        ArgumentNullException.ThrowIfNull(other);
        if (other.Width != Width || other.Height != Height)
            throw new ArgumentException($"The captures differ in size ({Width}x{Height} and {other.Width}x{other.Height}).", nameof(other));
    }

    private static void CheckTolerance(int tolerance)
    {
        if (tolerance < 0) throw new ArgumentOutOfRangeException(nameof(tolerance), tolerance, "A tolerance is 0 or more (the largest allowed difference of any channel).");
    }

    private static byte Mean(long sum, long count) => (byte)((sum + count / 2) / count);

    private static int MaxDelta(byte[] a, int i, byte[] b, int j) => Math.Max(
        Math.Max(Math.Abs(a[i] - b[j]), Math.Abs(a[i + 1] - b[j + 1])),
        Math.Max(Math.Abs(a[i + 2] - b[j + 2]), Math.Abs(a[i + 3] - b[j + 3])));

    // Byte order does not matter: the same channel of both values is compared.
    private static int MaxDelta(uint a, uint b) => Math.Max(
        Math.Max(Math.Abs((int)(a & 0xFF) - (int)(b & 0xFF)), Math.Abs((int)((a >> 8) & 0xFF) - (int)((b >> 8) & 0xFF))),
        Math.Max(Math.Abs((int)((a >> 16) & 0xFF) - (int)((b >> 16) & 0xFF)), Math.Abs((int)(a >> 24) - (int)(b >> 24))));

    private struct ColorCount
    {
        public int Count;
        public int First;
    }
}
