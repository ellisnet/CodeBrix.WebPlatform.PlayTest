using System.Text.Json;

namespace CodeBrix.WebPlatform.PlayTest.Protocols;

/// <summary>What an incoming protocol message is.</summary>
internal enum IncomingKind
{
    /// <summary>A successful answer to a command.</summary>
    Reply,

    /// <summary>An error answer to a command.</summary>
    ErrorReply,

    /// <summary>An event.</summary>
    Event,

    /// <summary>Anything else.</summary>
    Unmatched,
}

/// <summary>An incoming message, classified by a <see cref="ProtocolDialect"/>. Elements point into the parsed document.</summary>
internal readonly struct IncomingMessage
{
    /// <summary>Creates a classified message.</summary>
    public IncomingMessage(IncomingKind kind, long id, string method, string sessionId, JsonElement payload, string errorCode, string errorMessage)
    {
        Kind = kind;
        Id = id;
        Method = method;
        SessionId = sessionId;
        Payload = payload;
        ErrorCode = errorCode;
        ErrorMessage = errorMessage;
    }

    /// <summary>What the message is.</summary>
    public IncomingKind Kind { get; }

    /// <summary>The command id of a reply; -1 when absent.</summary>
    public long Id { get; }

    /// <summary>The event name (events only).</summary>
    public string Method { get; }

    /// <summary>The Chromium flat-session id, when present.</summary>
    public string SessionId { get; }

    /// <summary>The reply's result or the event's params; undefined when absent.</summary>
    public JsonElement Payload { get; }

    /// <summary>The error code of an error reply (a number in Chromium, a word in BiDi).</summary>
    public string ErrorCode { get; }

    /// <summary>The error message of an error reply.</summary>
    public string ErrorMessage { get; }
}

/// <summary>
/// The message shapes of one protocol. The transport (<see cref="ProtocolConnection"/>) is the same
/// for Chromium and WebDriver BiDi; only the envelope differs.
/// </summary>
internal abstract class ProtocolDialect
{
    /// <summary>The protocol's name, for messages.</summary>
    public abstract string Name { get; }

    /// <summary>Writes the command envelope: id, method, params (already serialised by the caller), session.</summary>
    /// <param name="writer">The writer, positioned before the object.</param>
    /// <param name="id">The command id.</param>
    /// <param name="method">The command name.</param>
    /// <param name="parameters">The parameters as a JSON object.</param>
    /// <param name="sessionId">The flat-session id, or null.</param>
    public abstract void WriteCommand(Utf8JsonWriter writer, long id, string method, JsonElement parameters, string sessionId);

    /// <summary>Classifies an incoming message.</summary>
    /// <param name="root">The parsed message.</param>
    /// <returns>The classification.</returns>
    public abstract IncomingMessage Classify(JsonElement root);

    /// <summary>Reads a string property, or null.</summary>
    protected static string StringOrNull(JsonElement root, string name)
        => root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    /// <summary>Reads an integer id, or -1.</summary>
    protected static long IdOrMinusOne(JsonElement root)
        => root.TryGetProperty("id", out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out var id) ? id : -1;
}

/// <summary>
/// The Chromium DevTools protocol: <c>{"id","method","params","sessionId"}</c>; replies
/// <c>{"id","result"}</c> or <c>{"id","error":{"code","message","data"}}</c>; events
/// <c>{"method","params","sessionId"}</c>.
/// </summary>
internal sealed class ChromiumDialect : ProtocolDialect
{
    /// <summary>The shared instance.</summary>
    public static readonly ChromiumDialect Instance = new ChromiumDialect();

    /// <inheritdoc/>
    public override string Name => "Chromium DevTools protocol";

    /// <inheritdoc/>
    public override void WriteCommand(Utf8JsonWriter writer, long id, string method, JsonElement parameters, string sessionId)
    {
        writer.WriteStartObject();
        writer.WriteNumber("id", id);
        writer.WriteString("method", method);
        writer.WritePropertyName("params");
        parameters.WriteTo(writer);
        if (sessionId != null)
        {
            writer.WriteString("sessionId", sessionId);
        }
        writer.WriteEndObject();
    }

    /// <inheritdoc/>
    public override IncomingMessage Classify(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            return new IncomingMessage(IncomingKind.Unmatched, -1, null, null, default, null, null);
        }
        var sessionId = StringOrNull(root, "sessionId");
        long id = IdOrMinusOne(root);
        if (id >= 0)
        {
            if (root.TryGetProperty("error", out var error))
            {
                string code = error.TryGetProperty("code", out var c) ? c.ToString() : "?";
                string message = StringOrNull(error, "message") ?? error.GetRawText();
                if (error.TryGetProperty("data", out var data))
                {
                    message += " (" + (data.ValueKind == JsonValueKind.String ? data.GetString() : data.GetRawText()) + ")";
                }
                return new IncomingMessage(IncomingKind.ErrorReply, id, null, sessionId, default, code, message);
            }
            return new IncomingMessage(IncomingKind.Reply, id, null, sessionId, root.TryGetProperty("result", out var result) ? result : default, null, null);
        }
        var method = StringOrNull(root, "method");
        if (method != null)
        {
            return new IncomingMessage(IncomingKind.Event, -1, method, sessionId, root.TryGetProperty("params", out var p) ? p : default, null, null);
        }
        return new IncomingMessage(IncomingKind.Unmatched, -1, null, sessionId, default, null, null);
    }
}

/// <summary>
/// WebDriver BiDi: <c>{"id","method","params"}</c>; replies <c>{"type":"success","id","result"}</c> or
/// <c>{"type":"error","id","error","message","stacktrace"}</c> (id null when the command could not be
/// read); events <c>{"type":"event","method","params"}</c>.
/// </summary>
internal sealed class BiDiDialect : ProtocolDialect
{
    /// <summary>The shared instance.</summary>
    public static readonly BiDiDialect Instance = new BiDiDialect();

    /// <inheritdoc/>
    public override string Name => "WebDriver BiDi";

    /// <inheritdoc/>
    public override void WriteCommand(Utf8JsonWriter writer, long id, string method, JsonElement parameters, string sessionId)
    {
        writer.WriteStartObject();
        writer.WriteNumber("id", id);
        writer.WriteString("method", method);
        writer.WritePropertyName("params");
        parameters.WriteTo(writer);
        writer.WriteEndObject();
    }

    /// <inheritdoc/>
    public override IncomingMessage Classify(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            return new IncomingMessage(IncomingKind.Unmatched, -1, null, null, default, null, null);
        }
        switch (StringOrNull(root, "type"))
        {
            case "success":
                return new IncomingMessage(IncomingKind.Reply, IdOrMinusOne(root), null, null, root.TryGetProperty("result", out var result) ? result : default, null, null);
            case "error":
                return new IncomingMessage(IncomingKind.ErrorReply, IdOrMinusOne(root), null, null, default,
                    StringOrNull(root, "error") ?? "error", StringOrNull(root, "message") ?? root.GetRawText());
            case "event":
                return new IncomingMessage(IncomingKind.Event, -1, StringOrNull(root, "method"), null, root.TryGetProperty("params", out var p) ? p : default, null, null);
            default:
                return new IncomingMessage(IncomingKind.Unmatched, IdOrMinusOne(root), null, null, default, null, null);
        }
    }
}
