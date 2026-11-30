namespace CodeBrix.WebPlatform.PlayTest;

/// <summary>
/// A pixel rectangle inside a <see cref="PixelStats"/> region, in whole pixels from its top-left corner.
/// Screenshots are captured at scale 1, so one pixel is one CSS pixel of the captured page or element.
/// </summary>
/// <param name="X">The left column.</param>
/// <param name="Y">The top row.</param>
/// <param name="Width">The width in pixels.</param>
/// <param name="Height">The height in pixels.</param>
public readonly record struct PixelBounds(int X, int Y, int Width, int Height);
