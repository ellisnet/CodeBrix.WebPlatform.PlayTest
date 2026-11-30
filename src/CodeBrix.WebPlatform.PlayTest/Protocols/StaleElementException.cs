using System;

namespace CodeBrix.WebPlatform.PlayTest.Protocols;

/// <summary>
/// The element a call was made for is no longer in the page (the application removed or replaced it). The
/// engine treats it as "not attached" and resolves the locator again; it never reaches a test unless the time
/// limit runs out first.
/// </summary>
internal sealed class StaleElementException : PlayTestException
{
    /// <summary>Creates the exception.</summary>
    /// <param name="message">The message.</param>
    /// <param name="innerException">The protocol failure, or null.</param>
    public StaleElementException(string message, Exception innerException = null)
        : base(message, innerException)
    {
    }

    /// <summary>True when a protocol failure means the node is gone (both protocols' wordings).</summary>
    /// <param name="exception">The failure.</param>
    /// <returns>True when the node is gone.</returns>
    public static bool IsNodeGone(ProtocolErrorException exception)
    {
        var text = (exception.ProtocolMessage ?? "") + " " + (exception.Code ?? "");
        return text.Contains("No node with given id", StringComparison.OrdinalIgnoreCase)
               || text.Contains("Could not find node with given id", StringComparison.OrdinalIgnoreCase)
               || text.Contains("does not belong to the document", StringComparison.OrdinalIgnoreCase)
               || text.Contains("Node is detached", StringComparison.OrdinalIgnoreCase)
               || text.Contains("no such node", StringComparison.OrdinalIgnoreCase)
               || text.Contains("stale element", StringComparison.OrdinalIgnoreCase)
               || text.Contains("Node is not an element", StringComparison.OrdinalIgnoreCase)
               || text.Contains("Cannot find context with specified id", StringComparison.OrdinalIgnoreCase);
    }
}
