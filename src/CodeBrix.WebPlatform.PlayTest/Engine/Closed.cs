using System;

namespace CodeBrix.WebPlatform.PlayTest.Engine;

/// <summary>The familiar failure of an operation on a page, context or browser that has been closed.</summary>
internal static class Closed
{
    /// <summary>The familiar message, used when the close gave no reason.</summary>
    public const string Message = "Target page, context or browser has been closed";

    /// <summary>The failure.</summary>
    /// <param name="reason">The reason the close gave, or null for the familiar message.</param>
    /// <param name="innerException">The failure that revealed the close, or null.</param>
    /// <returns>The exception to throw.</returns>
    public static TargetClosedException Error(string reason, Exception innerException = null)
        => innerException == null ? new TargetClosedException(reason ?? Message) : new TargetClosedException(reason ?? Message, innerException);
}
