using System;

namespace CodeBrix.WebPlatform.PlayTest;

/// <summary>
/// The exception thrown when a test uses something the browser it runs on cannot do, for example
/// reading WebSocket frames on Firefox. It is thrown at the call that needs the missing capability,
/// and the test fails: a test is never skipped because of it. The message names the capability and
/// the browser, and says that the test cannot pass on that browser.
/// </summary>
public class PlayTestNotSupportedException : PlayTestException
{
    /// <summary>
    /// Initializes a new instance of the <see cref="PlayTestNotSupportedException"/> class with no
    /// message.
    /// </summary>
    public PlayTestNotSupportedException()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="PlayTestNotSupportedException"/> class with a
    /// message that names the missing capability and the browser.
    /// </summary>
    /// <param name="message">The text shown in the test result, such as "Reading WebSocket frames is
    /// not supported on Firefox; this test cannot pass on Firefox."</param>
    public PlayTestNotSupportedException(string message)
        : base(message)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="PlayTestNotSupportedException"/> class with a
    /// message and the exception that caused it.
    /// </summary>
    /// <param name="message">The text shown in the test result.</param>
    /// <param name="innerException">The exception that caused this failure.</param>
    public PlayTestNotSupportedException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
