using System;
using System.Buffers.Binary;

namespace CodeBrix.WebPlatform.PlayTest.Evidence;

// The PNG signature and IHDR chunk, read without decoding the image: size checks for screenshots and a
// clear "not a PNG" message before the decoder runs. The IHDR chunk is always first (PNG specification 5.6).
internal readonly record struct PngHeader(int Width, int Height, byte BitDepth, byte ColorType, bool Interlaced)
{
    // Signature (8) + IHDR length (4) + type (4) + data (13) + CRC (4).
    internal const int MinimumLength = 33;

    private static ReadOnlySpan<byte> Signature => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    private static ReadOnlySpan<byte> Ihdr => "IHDR"u8;

    // True when the bytes start with the PNG signature (the rest may still be corrupt).
    internal static bool HasSignature(ReadOnlySpan<byte> png) => png.StartsWith(Signature);

    internal static bool TryRead(ReadOnlySpan<byte> png, out PngHeader header) => Problem(png, out header) == null;

    // The header, or a PlayTestException that says what is wrong with the bytes.
    internal static PngHeader Read(ReadOnlySpan<byte> png)
    {
        var problem = Problem(png, out var header);
        if (problem != null) throw new PlayTestException(problem);
        return header;
    }

    private static string Problem(ReadOnlySpan<byte> png, out PngHeader header)
    {
        header = default;
        if (png.Length == 0) return "The screenshot bytes are empty; a PNG image was expected.";
        if (!HasSignature(png)) return $"The bytes are not a PNG image: the PNG signature is missing ({png.Length} bytes).";
        if (png.Length < MinimumLength) return $"The PNG image is truncated: {png.Length} bytes is too short to hold its header.";
        var length = BinaryPrimitives.ReadUInt32BigEndian(png[8..]);
        if (length != 13 || !png.Slice(12, 4).SequenceEqual(Ihdr)) return "The PNG image is corrupt: its first chunk is not a valid IHDR header.";
        var width = BinaryPrimitives.ReadUInt32BigEndian(png[16..]);
        var height = BinaryPrimitives.ReadUInt32BigEndian(png[20..]);
        if (width == 0 || height == 0 || width > int.MaxValue || height > int.MaxValue)
            return $"The PNG image is corrupt: its header gives an invalid size ({width}x{height}).";
        var bitDepth = png[24];
        var colorType = png[25];
        var valid = colorType switch
        {
            0 => bitDepth is 1 or 2 or 4 or 8 or 16,
            3 => bitDepth is 1 or 2 or 4 or 8,
            2 or 4 or 6 => bitDepth is 8 or 16,
            _ => false,
        };
        if (!valid) return $"The PNG image is corrupt: its header gives an invalid colour type {colorType} with bit depth {bitDepth}.";
        if (png[28] > 1) return $"The PNG image is corrupt: its header gives an unknown interlace method {png[28]}.";
        header = new PngHeader((int)width, (int)height, bitDepth, colorType, png[28] == 1);
        return null;
    }
}
