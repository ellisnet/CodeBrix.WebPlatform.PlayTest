namespace CodeBrix.WebPlatform.PlayTest;

/// <summary>One half of a <see cref="PixelStats"/> region, for <see cref="PixelStats.Half"/>.</summary>
public enum PixelHalf
{
    /// <summary>The left half (the middle column, in an odd width, belongs to neither half).</summary>
    Left,
    /// <summary>The right half.</summary>
    Right,
    /// <summary>The top half (the middle row, in an odd height, belongs to neither half).</summary>
    Top,
    /// <summary>The bottom half.</summary>
    Bottom,
}
