namespace CodeBrix.WebPlatform.PlayTest;

/// <summary>How two captures of the same size differ (<see cref="PixelStats.Difference"/>).</summary>
/// <param name="ChangedFraction">The fraction of pixels (0 to 1) whose largest channel change exceeds the tolerance.</param>
/// <param name="MaxChannelDelta">The largest change of any channel of any pixel (0 to 255).</param>
public readonly record struct PixelDifference(double ChangedFraction, int MaxChannelDelta);
