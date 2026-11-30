using System;

namespace CodeBrix.WebPlatform.PlayTest;

/// <summary>
/// The exception thrown when a PlayTest operation fails: a browser that cannot be
/// launched or reached, an element that never becomes ready for an action, a
/// retrying assertion that times out, or any other failure the test should
/// report.
/// </summary>
public class PlayTestException : Exception
{
    /// <summary>
    /// Initializes a new instance of the <see cref="PlayTestException"/> class
    /// with no message.
    /// </summary>
    public PlayTestException()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="PlayTestException"/> class
    /// with a message that describes the failure.
    /// </summary>
    /// <param name="message">The text that describes the failure, shown in the test result.</param>
    public PlayTestException(string message)
        : base(message)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="PlayTestException"/> class
    /// with a message that describes the failure and the exception that caused it.
    /// </summary>
    /// <param name="message">The text that describes the failure, shown in the test result.</param>
    /// <param name="innerException">The exception that caused this failure.</param>
    public PlayTestException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
