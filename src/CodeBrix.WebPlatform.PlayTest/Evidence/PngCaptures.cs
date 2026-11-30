using System;

namespace CodeBrix.WebPlatform.PlayTest.Evidence;

// PNG helpers for the screenshot path: the exact "same picture" check behind the Stable option (two
// consecutive captures identical) and header reads that need no decode.
internal static class PngCaptures
{
    // The image size from the header alone; a PlayTestException when the bytes are not a PNG.
    internal static (int Width, int Height) ReadSize(byte[] png)
    {
        ArgumentNullException.ThrowIfNull(png);
        var header = PngHeader.Read(png);
        return (header.Width, header.Height);
    }

    // True when two captures of the same run show exactly the same pixels. Equal bytes answer at once (the
    // browser's encoder is deterministic within a run); different sizes answer from the headers; otherwise
    // both are decoded and every channel compared, so a re-encoded but identical picture still counts as
    // identical. A PlayTestException when either is not a usable PNG.
    internal static bool AreIdentical(byte[] first, byte[] second)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        var a = PngHeader.Read(first);
        var b = PngHeader.Read(second);
        if (a.Width != b.Width || a.Height != b.Height) return false;
        if (first.AsSpan().SequenceEqual(second)) return true;
        return RgbaImage.FromPng(first).PixelsEqual(RgbaImage.FromPng(second));
    }
}
