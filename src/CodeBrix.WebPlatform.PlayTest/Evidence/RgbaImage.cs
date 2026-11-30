using System;

namespace CodeBrix.WebPlatform.PlayTest.Evidence;

// A decoded image: unpremultiplied RGBA8888, rows top to bottom, no padding. The rest of the library reads
// pixels only through this type, so the decoder behind it (ImagingPngReader) can change or move to another
// package without touching the statistics.
internal sealed class RgbaImage
{
    internal RgbaImage(byte[] pixels, int width, int height)
    {
        ArgumentNullException.ThrowIfNull(pixels);
        if (width < 0 || height < 0 || pixels.LongLength != (long)width * height * 4)
            throw new ArgumentException($"The pixel buffer ({pixels.LongLength} bytes) does not match the size {width}x{height}.", nameof(pixels));
        Pixels = pixels;
        Width = width;
        Height = height;
    }

    internal int Width { get; }

    internal int Height { get; }

    // R, G, B, A per pixel. Never written after construction.
    internal byte[] Pixels { get; }

    // Decodes PNG bytes (a screenshot) into RGBA; a PlayTestException explains bytes that are not a usable PNG.
    internal static RgbaImage FromPng(byte[] png) => ImagingPngReader.Decode(png);

    // Exact equality: same size and every channel of every pixel the same.
    internal bool PixelsEqual(RgbaImage other) =>
        other.Width == Width && other.Height == Height && Pixels.AsSpan().SequenceEqual(other.Pixels);
}
