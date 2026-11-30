using System;

namespace CodeBrix.WebPlatform.PlayTest.Internal;

/// <summary>Which way a protocol message travelled.</summary>
internal enum ProtocolLogDirection
{
    /// <summary>From PlayTest to the browser.</summary>
    Sent,

    /// <summary>From the browser to PlayTest.</summary>
    Received,
}

/// <summary>What a logged protocol message was.</summary>
internal enum ProtocolLogKind
{
    /// <summary>A command sent to the browser.</summary>
    Command,

    /// <summary>A successful answer to a command.</summary>
    Reply,

    /// <summary>An error answer to a command.</summary>
    ErrorReply,

    /// <summary>An event pushed by the browser.</summary>
    Event,

    /// <summary>A message that matched no pending command and was not an event (or could not be parsed).</summary>
    Unmatched,

    /// <summary>The connection ended; <see cref="ProtocolLogEntry.Text"/> holds the reason.</summary>
    Closed,

    /// <summary>An event handler threw; <see cref="ProtocolLogEntry.Text"/> holds the exception.</summary>
    HandlerError,
}

/// <summary>
/// One protocol message as seen by a <see cref="IProtocolLogSink"/>. Large payloads (screenshots) are
/// truncated in <see cref="Text"/>; <see cref="Length"/> keeps the real size.
/// </summary>
internal sealed class ProtocolLogEntry
{
    /// <summary>When the message was sent or received.</summary>
    public DateTimeOffset Timestamp { get; init; }

    /// <summary>The connection's label, such as "Chrome 158.0.8127.88".</summary>
    public string Connection { get; init; }

    /// <summary>Which way the message travelled.</summary>
    public ProtocolLogDirection Direction { get; init; }

    /// <summary>What the message was.</summary>
    public ProtocolLogKind Kind { get; init; }

    /// <summary>The command id, or 0 when the message has none.</summary>
    public long Id { get; init; }

    /// <summary>The command or event name, when known.</summary>
    public string Method { get; init; }

    /// <summary>The Chromium flat-session id, when the message carries one.</summary>
    public string SessionId { get; init; }

    /// <summary>The size of the whole message in UTF-8 bytes.</summary>
    public long Length { get; init; }

    /// <summary>The message text (JSON), possibly truncated.</summary>
    public string Text { get; init; }
}

/// <summary>
/// Receives every protocol message of a connection. This is the hook the engine's internal event
/// stream reads (plan 5.7). Called on the sending thread for commands and on the connection's receive
/// loop for everything else, so an implementation must be fast and must not block or throw.
/// </summary>
internal interface IProtocolLogSink
{
    /// <summary>Records one message.</summary>
    /// <param name="entry">The message.</param>
    void Write(ProtocolLogEntry entry);
}
