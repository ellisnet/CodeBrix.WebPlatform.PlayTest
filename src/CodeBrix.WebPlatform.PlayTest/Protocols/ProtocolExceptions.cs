using System;
using System.Globalization;

namespace CodeBrix.WebPlatform.PlayTest.Protocols;

/// <summary>The browser answered a command with an error.</summary>
internal sealed class ProtocolErrorException : PlayTestException
{
    /// <summary>Creates the exception.</summary>
    /// <param name="connection">The connection's label.</param>
    /// <param name="method">The command.</param>
    /// <param name="code">The protocol's error code.</param>
    /// <param name="protocolMessage">The protocol's error message.</param>
    public ProtocolErrorException(string connection, string method, string code, string protocolMessage)
        : base(connection + " refused '" + method + "': " + protocolMessage + " (" + code + ").")
    {
        Method = method;
        Code = code;
        ProtocolMessage = protocolMessage;
    }

    /// <summary>The command that failed.</summary>
    public string Method { get; }

    /// <summary>The protocol's error code (a number in Chromium, a word such as "no such frame" in BiDi).</summary>
    public string Code { get; }

    /// <summary>The protocol's own error text.</summary>
    public string ProtocolMessage { get; }
}

/// <summary>A command or an awaited event did not arrive within its time limit.</summary>
internal sealed class ProtocolTimeoutException : PlayTestException
{
    /// <summary>Creates the exception for a command.</summary>
    /// <param name="connection">The connection's label.</param>
    /// <param name="method">The command or event.</param>
    /// <param name="timeout">The limit that passed.</param>
    /// <param name="isEvent">True when an event was awaited rather than a reply.</param>
    public ProtocolTimeoutException(string connection, string method, TimeSpan timeout, bool isEvent = false)
        : base(isEvent
            ? connection + " did not send the event '" + method + "' within " + Milliseconds(timeout) + " ms."
            : connection + " did not answer '" + method + "' within " + Milliseconds(timeout) + " ms.")
    {
        Method = method;
        Timeout = timeout;
    }

    /// <summary>The command or event.</summary>
    public string Method { get; }

    /// <summary>The limit that passed.</summary>
    public TimeSpan Timeout { get; }

    private static string Milliseconds(TimeSpan timeout) => ((long)timeout.TotalMilliseconds).ToString(CultureInfo.InvariantCulture);
}

/// <summary>
/// The connection to the browser ended (closed, dropped, or the browser process exited) while a
/// command or event was awaited, or before a command could be sent.
/// </summary>
internal sealed class ConnectionClosedException : PlayTestException
{
    /// <summary>Creates the exception.</summary>
    /// <param name="message">The full message.</param>
    /// <param name="innerException">The underlying failure, or null.</param>
    public ConnectionClosedException(string message, Exception innerException = null)
        : base(message, innerException)
    {
    }
}
