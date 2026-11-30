using System;
using System.Globalization;

namespace CodeBrix.WebPlatform.PlayTest;

/// <summary>
/// One unpremultiplied 8-bit RGBA colour, as <see cref="PixelStats"/> reads and compares it. The
/// desktop package uses its platform's colour type here; this is the smallest equivalent with no
/// platform behind it. Write it as a CSS hex colour (<see cref="Parse"/>), or from channels
/// (<see cref="FromRgb"/>, <see cref="FromArgb"/>).
/// </summary>
/// <param name="R">The red channel (0 to 255).</param>
/// <param name="G">The green channel (0 to 255).</param>
/// <param name="B">The blue channel (0 to 255).</param>
/// <param name="A">The alpha channel (0 = fully transparent, 255 = opaque).</param>
public readonly record struct PixelColor(byte R, byte G, byte B, byte A = 255)
{
    /// <summary>Opaque black, #000000.</summary>
    public static PixelColor Black => new(0, 0, 0, 255);

    /// <summary>Opaque white, #FFFFFF.</summary>
    public static PixelColor White => new(255, 255, 255, 255);

    /// <summary>Fully transparent black, #00000000.</summary>
    public static PixelColor Transparent => new(0, 0, 0, 0);

    /// <summary>An opaque colour from its red, green and blue channels.</summary>
    /// <param name="r">The red channel.</param>
    /// <param name="g">The green channel.</param>
    /// <param name="b">The blue channel.</param>
    /// <returns>The colour, with alpha 255.</returns>
    public static PixelColor FromRgb(byte r, byte g, byte b) => new(r, g, b, 255);

    /// <summary>A colour from its alpha, red, green and blue channels - the argument order of the desktop
    /// package's <c>Color.FromArgb</c>.</summary>
    /// <param name="a">The alpha channel.</param>
    /// <param name="r">The red channel.</param>
    /// <param name="g">The green channel.</param>
    /// <param name="b">The blue channel.</param>
    /// <returns>The colour.</returns>
    public static PixelColor FromArgb(byte a, byte r, byte g, byte b) => new(r, g, b, a);

    /// <summary>Reads a CSS hex colour: <c>#RGB</c>, <c>#RGBA</c>, <c>#RRGGBB</c> or <c>#RRGGBBAA</c>
    /// (the leading <c>#</c> is optional; alpha comes last, as in CSS).</summary>
    /// <param name="hex">The hex colour, for example <c>"#1E1E2E"</c>.</param>
    /// <returns>The colour; alpha is 255 when the text has none.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="hex"/> is null.</exception>
    /// <exception cref="FormatException">The text is not a hex colour of one of the four forms.</exception>
    public static PixelColor Parse(string hex)
    {
        ArgumentNullException.ThrowIfNull(hex);
        var digits = hex.StartsWith('#') ? hex.AsSpan(1) : hex.AsSpan();
        foreach (var c in digits)
            if (!char.IsAsciiHexDigit(c))
                throw new FormatException($"\"{hex}\" is not a hex colour (#RGB, #RGBA, #RRGGBB or #RRGGBBAA).");
        switch (digits.Length)
        {
            case 3:
            case 4:
                {
                    var r = Short(digits[0]);
                    var g = Short(digits[1]);
                    var b = Short(digits[2]);
                    var a = digits.Length == 4 ? Short(digits[3]) : (byte)255;
                    return new PixelColor(r, g, b, a);
                }
            case 6:
            case 8:
                {
                    var r = Long(digits, 0);
                    var g = Long(digits, 2);
                    var b = Long(digits, 4);
                    var a = digits.Length == 8 ? Long(digits, 6) : (byte)255;
                    return new PixelColor(r, g, b, a);
                }
            default:
                throw new FormatException($"\"{hex}\" is not a hex colour (#RGB, #RGBA, #RRGGBB or #RRGGBBAA).");
        }
    }

    /// <summary>The colour as CSS hex: <c>#RRGGBB</c> when opaque, else <c>#RRGGBBAA</c>.</summary>
    /// <returns>The hex text, upper case.</returns>
    public override string ToString() => A == 255
        ? string.Create(CultureInfo.InvariantCulture, $"#{R:X2}{G:X2}{B:X2}")
        : string.Create(CultureInfo.InvariantCulture, $"#{R:X2}{G:X2}{B:X2}{A:X2}");

    // One hex digit doubled, as CSS reads #RGB: F -> FF.
    private static byte Short(char c) => (byte)(Digit(c) * 17);

    private static byte Long(ReadOnlySpan<char> digits, int start) => (byte)(Digit(digits[start]) * 16 + Digit(digits[start + 1]));

    private static int Digit(char c) => c <= '9' ? c - '0' : (c | 0x20) - 'a' + 10;
}
