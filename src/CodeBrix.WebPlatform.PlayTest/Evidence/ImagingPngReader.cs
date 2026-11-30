using System;
using System.IO;
using CodeBrix.Imaging;
using CodeBrix.Imaging.Formats.Png;
using CodeBrix.Imaging.Memory;
using CodeBrix.Imaging.PixelFormats;

namespace CodeBrix.WebPlatform.PlayTest.Evidence;

// The only code in the library that touches CodeBrix.Imaging: PNG bytes in, an RgbaImage out. Every PNG a
// browser writes (8-bit RGB or RGBA, any filter, interlaced or not) and every other valid PNG (greyscale,
// palette, 16-bit) decode to unpremultiplied RGBA8888.
internal static class ImagingPngReader
{
    internal static RgbaImage Decode(byte[] png)
    {
        ArgumentNullException.ThrowIfNull(png);
        var header = PngHeader.Read(png);
        var byteCount = (long)header.Width * header.Height * 4;
        if (byteCount > Array.MaxLength)
            throw new PlayTestException($"The PNG image is too large to measure ({header.Width}x{header.Height}).");
        try
        {
            using var image = Image.Load<Rgba32>(png, new PngDecoder());
            if (image.Width != header.Width || image.Height != header.Height)
                throw new PlayTestException($"The PNG image is corrupt: its header gives {header.Width}x{header.Height} but it decoded as {image.Width}x{image.Height}.");
            var pixels = GC.AllocateUninitializedArray<byte>((int)byteCount);
            image.CopyPixelDataTo(pixels.AsSpan());
            return new RgbaImage(pixels, image.Width, image.Height);
        }
        catch (ImageFormatException e)
        {
            throw new PlayTestException($"The PNG image ({header.Width}x{header.Height}, {png.Length} bytes) could not be decoded: {e.Message}", e);
        }
        catch (InvalidMemoryOperationException e)
        {
            throw new PlayTestException($"The PNG image ({header.Width}x{header.Height}) is too large to decode: {e.Message}", e);
        }
        // WORKAROUND: CodeBrix.Imaging lets System.IO.InvalidDataException escape (instead of an
        // ImageFormatException) for a PNG whose chunk checksums are valid but whose compressed stream is corrupt.
        // REMOVE this catch once a CodeBrix.Imaging package containing the fix is pinned.
        catch (InvalidDataException e)
        {
            throw new PlayTestException($"The PNG image ({header.Width}x{header.Height}, {png.Length} bytes) could not be decoded: {e.Message}", e);
        }
    }
}
