using System;
using System.Buffers.Binary;
using System.IO;
using System.IO.Compression;
using CodeBrix.Imaging;
using CodeBrix.Imaging.Formats.Png;
using CodeBrix.Imaging.PixelFormats;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Evidence;

// Images made in the tests themselves (no image files, so no licence question): RGBA buffers, PNGs encoded by
// CodeBrix.Imaging the way browsers write them (8-bit RGB or RGBA), and PNGs written by hand byte for byte so
// the decoder is also checked against an encoder that is not its own.
internal static class TestPngs
{
    internal static readonly PixelColor Red = PixelColor.FromRgb(220, 30, 40);
    internal static readonly PixelColor Grey = PixelColor.FromRgb(128, 128, 128);
    internal static readonly PixelColor Navy = PixelColor.FromRgb(30, 30, 46);

    internal static byte[] Rgba(int width, int height, Func<int, int, PixelColor> color)
    {
        var pixels = new byte[width * height * 4];
        for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
            {
                var c = color(x, y);
                var i = (y * width + x) * 4;
                pixels[i] = c.R;
                pixels[i + 1] = c.G;
                pixels[i + 2] = c.B;
                pixels[i + 3] = c.A;
            }
        return pixels;
    }

    internal static PixelStats Stats(int width, int height, Func<int, int, PixelColor> color) =>
        PixelStats.FromRgba(Rgba(width, height, color), width, height);

    // Encoded by CodeBrix.Imaging: 8-bit RGB (alpha dropped) or 8-bit RGBA.
    internal static byte[] Encode(int width, int height, Func<int, int, PixelColor> color, bool withAlpha,
        PngCompressionLevel compression = PngCompressionLevel.DefaultCompression, bool interlaced = false)
    {
        using var image = Image.LoadPixelData<Rgba32>(Rgba(width, height, color), width, height, PngFormat.Instance);
        var encoder = new PngEncoder
        {
            BitDepth = PngBitDepth.Bit8,
            ColorType = withAlpha ? PngColorType.RgbWithAlpha : PngColorType.Rgb,
            CompressionLevel = compression,
            InterlaceMethod = interlaced ? PngInterlaceMode.Adam7 : PngInterlaceMode.None,
            TransparentColorMode = PngTransparentColorMode.Preserve,
        };
        using var stream = new MemoryStream();
        image.Save(stream, encoder);
        return stream.ToArray();
    }

    // Written by hand: signature, IHDR, one IDAT (zlib, filter type 0 on every row), IEND; colour type 2
    // (8-bit RGB) or 6 (8-bit RGBA).
    internal static byte[] HandWritten(int width, int height, Func<int, int, PixelColor> color, bool withAlpha)
    {
        var channels = withAlpha ? 4 : 3;
        var raw = new byte[height * (1 + width * channels)];
        var at = 0;
        for (var y = 0; y < height; y++)
        {
            raw[at++] = 0;
            for (var x = 0; x < width; x++)
            {
                var c = color(x, y);
                raw[at++] = c.R;
                raw[at++] = c.G;
                raw[at++] = c.B;
                if (withAlpha) raw[at++] = c.A;
            }
        }
        byte[] compressed;
        using (var buffer = new MemoryStream())
        {
            using (var zlib = new ZLibStream(buffer, CompressionLevel.Optimal, leaveOpen: true))
                zlib.Write(raw);
            compressed = buffer.ToArray();
        }
        return Assemble(width, height, withAlpha, compressed);
    }

    // A PNG whose every chunk checksum is valid but whose compressed image data is corrupt: a correct zlib
    // header (0x78 0x9C) followed by a first deflate block of the reserved type 3 (0xFF), which no inflater
    // accepts. Only the decompression step can find the damage.
    internal static byte[] CorruptCompressedStream(int width, int height, bool withAlpha)
    {
        var data = new byte[66];
        data[0] = 0x78;
        data[1] = 0x9C;
        Array.Fill(data, (byte)0xFF, 2, data.Length - 2);
        return Assemble(width, height, withAlpha, data);
    }

    // Signature, IHDR (8-bit RGB or RGBA), one IDAT holding the given bytes, IEND; checksums computed.
    private static byte[] Assemble(int width, int height, bool withAlpha, byte[] idatData)
    {
        var ihdr = new byte[13];
        BinaryPrimitives.WriteUInt32BigEndian(ihdr, (uint)width);
        BinaryPrimitives.WriteUInt32BigEndian(ihdr.AsSpan(4), (uint)height);
        ihdr[8] = 8;
        ihdr[9] = (byte)(withAlpha ? 6 : 2);
        using var png = new MemoryStream();
        png.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
        WriteChunk(png, "IHDR", ihdr);
        WriteChunk(png, "IDAT", idatData);
        WriteChunk(png, "IEND", []);
        return png.ToArray();
    }

    // Offset of the first IDAT chunk's data (after its length and type).
    internal static int IdatDataOffset(byte[] png)
    {
        var at = 8;
        while (at + 8 <= png.Length)
        {
            var length = (int)BinaryPrimitives.ReadUInt32BigEndian(png.AsSpan(at));
            if (png[at + 4] == (byte)'I' && png[at + 5] == (byte)'D' && png[at + 6] == (byte)'A' && png[at + 7] == (byte)'T')
                return at + 8;
            at += 12 + length;
        }
        throw new InvalidOperationException("No IDAT chunk.");
    }

    private static void WriteChunk(Stream png, string type, byte[] data)
    {
        Span<byte> word = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(word, (uint)data.Length);
        png.Write(word);
        var typeBytes = new byte[] { (byte)type[0], (byte)type[1], (byte)type[2], (byte)type[3] };
        png.Write(typeBytes);
        png.Write(data);
        var crc = Crc32(Crc32(0xFFFFFFFFu, typeBytes), data) ^ 0xFFFFFFFFu;
        BinaryPrimitives.WriteUInt32BigEndian(word, crc);
        png.Write(word);
    }

    // The PNG CRC-32 (polynomial 0xEDB88320), bit by bit: small and plainly correct.
    private static uint Crc32(uint crc, byte[] data)
    {
        foreach (var b in data)
        {
            crc ^= b;
            for (var k = 0; k < 8; k++)
                crc = (crc & 1) != 0 ? 0xEDB88320u ^ (crc >> 1) : crc >> 1;
        }
        return crc;
    }
}
