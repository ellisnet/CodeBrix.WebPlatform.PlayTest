using System;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace CodeBrix.WebPlatform.PlayTest.Protocols;

/// <summary>
/// Conversions between plain JSON and the WebDriver BiDi value serialisation (<c>script.RemoteValue</c> /
/// <c>script.LocalValue</c>). Chromium's deep serialisation (<c>serializationOptions.serialization: "deep"</c>)
/// produces the same remote-value shape, so ONE conversion serves both back ends.
/// </summary>
internal static class RemoteValues
{
    /// <summary>
    /// A remote value as plain JSON: primitives as themselves (NaN, Infinity, -Infinity as the strings the
    /// .NET serialiser reads as named floating-point literals), arrays and sets as arrays, objects and maps as
    /// objects (non-string map keys as their JSON text), dates as their ISO text, regular expressions as
    /// <c>/pattern/flags</c>; <c>undefined</c> and <c>null</c> as null; values JSON cannot represent (functions,
    /// nodes, windows, errors, promises, symbols, weak collections) as an empty object.
    /// </summary>
    /// <param name="remoteValue">The remote value.</param>
    /// <returns>The JSON, or null for undefined / null.</returns>
    public static JsonNode ToPlainJson(JsonElement remoteValue)
    {
        if (remoteValue.ValueKind != JsonValueKind.Object || !remoteValue.TryGetProperty("type", out var typeElement))
        {
            return null;
        }
        var type = typeElement.GetString();
        bool hasValue = remoteValue.TryGetProperty("value", out var value);
        switch (type)
        {
            case "undefined":
            case "null":
                return null;
            case "string":
                return JsonValue.Create(hasValue ? value.GetString() : "");
            case "boolean":
                return JsonValue.Create(hasValue && value.ValueKind == JsonValueKind.True);
            case "number":
                return Number(hasValue ? value : default);
            case "bigint":
                return BigInt(hasValue ? value.GetString() : "0");
            case "array":
            case "set":
            {
                var array = new JsonArray();
                if (hasValue && value.ValueKind == JsonValueKind.Array)
                {
                    foreach (var item in value.EnumerateArray())
                    {
                        array.Add(ToPlainJson(item));
                    }
                }
                return array;
            }
            case "object":
            case "map":
            {
                var result = new JsonObject();
                if (hasValue && value.ValueKind == JsonValueKind.Array)
                {
                    foreach (var pair in value.EnumerateArray())
                    {
                        if (pair.ValueKind != JsonValueKind.Array || pair.GetArrayLength() != 2)
                        {
                            continue;
                        }
                        var key = pair[0];
                        string name = key.ValueKind == JsonValueKind.String
                            ? key.GetString()
                            : (ToPlainJson(key)?.ToJsonString() ?? "null");
                        result[name] = ToPlainJson(pair[1]);
                    }
                }
                return result;
            }
            case "date":
                return JsonValue.Create(hasValue ? value.GetString() : "");
            case "regexp":
            {
                if (hasValue && value.ValueKind == JsonValueKind.Object)
                {
                    var pattern = value.TryGetProperty("pattern", out var p) ? p.GetString() : "";
                    var flags = value.TryGetProperty("flags", out var f) ? f.GetString() : "";
                    return JsonValue.Create("/" + pattern + "/" + flags);
                }
                return JsonValue.Create("");
            }
            default:
                return new JsonObject();
        }
    }

    /// <summary>Plain JSON as a BiDi <c>script.LocalValue</c> (for arguments).</summary>
    /// <param name="json">The JSON value.</param>
    /// <returns>The local value.</returns>
    public static JsonNode ToLocalValue(JsonElement json)
    {
        switch (json.ValueKind)
        {
            case JsonValueKind.String:
                return new JsonObject { ["type"] = "string", ["value"] = json.GetString() };
            case JsonValueKind.Number:
                return new JsonObject { ["type"] = "number", ["value"] = JsonNode.Parse(json.GetRawText()) };
            case JsonValueKind.True:
            case JsonValueKind.False:
                return new JsonObject { ["type"] = "boolean", ["value"] = json.ValueKind == JsonValueKind.True };
            case JsonValueKind.Array:
            {
                var items = new JsonArray();
                foreach (var item in json.EnumerateArray())
                {
                    items.Add(ToLocalValue(item));
                }
                return new JsonObject { ["type"] = "array", ["value"] = items };
            }
            case JsonValueKind.Object:
            {
                var pairs = new JsonArray();
                foreach (var property in json.EnumerateObject())
                {
                    pairs.Add(new JsonArray { property.Name, ToLocalValue(property.Value) });
                }
                return new JsonObject { ["type"] = "object", ["value"] = pairs };
            }
            case JsonValueKind.Null:
                return new JsonObject { ["type"] = "null" };
            default:
                return new JsonObject { ["type"] = "undefined" };
        }
    }

    /// <summary>The remote value's type word, or null.</summary>
    /// <param name="remoteValue">The remote value.</param>
    /// <returns>For example "function", "object", "number".</returns>
    public static string TypeOf(JsonElement remoteValue)
        => remoteValue.ValueKind == JsonValueKind.Object && remoteValue.TryGetProperty("type", out var type) && type.ValueKind == JsonValueKind.String
            ? type.GetString()
            : null;

    private static JsonNode Number(JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.Number)
        {
            return JsonNode.Parse(value.GetRawText());
        }
        if (value.ValueKind == JsonValueKind.String)
        {
            switch (value.GetString())
            {
                case "NaN":
                    return JsonValue.Create("NaN");
                case "Infinity":
                    return JsonValue.Create("Infinity");
                case "-Infinity":
                    return JsonValue.Create("-Infinity");
                case "-0":
                    return JsonValue.Create(-0.0);
            }
        }
        return JsonValue.Create(0);
    }

    private static JsonNode BigInt(string text)
    {
        text = (text ?? "0").TrimEnd('n');
        return decimal.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number)
            ? JsonValue.Create(number)
            : JsonValue.Create(text);
    }

    /// <summary>Creates a remote value of type undefined (for results with nothing in them).</summary>
    /// <returns>The value.</returns>
    public static JsonElement Undefined()
    {
        using var document = JsonDocument.Parse("{\"type\":\"undefined\"}");
        return document.RootElement.Clone();
    }

    /// <summary>
    /// The remote value of a Chromium remote object: its deep serialisation when present, else one built from
    /// its type, value and unserialisable value.
    /// </summary>
    /// <param name="type">The object's type.</param>
    /// <param name="deep">Its deep serialisation (undefined when absent).</param>
    /// <param name="value">Its by-value form (undefined when absent).</param>
    /// <param name="unserializable">Its unserialisable value, or null.</param>
    /// <returns>The remote value.</returns>
    public static JsonElement FromChromium(string type, JsonElement deep, JsonElement value, string unserializable)
    {
        if (deep.ValueKind == JsonValueKind.Object)
        {
            return deep;
        }
        var node = new JsonObject { ["type"] = type ?? "undefined" };
        if (unserializable != null)
        {
            node["value"] = unserializable;
        }
        else if (value.ValueKind != JsonValueKind.Undefined)
        {
            node["value"] = JsonNode.Parse(value.GetRawText());
        }
        return JsonSerializer.SerializeToElement(node);
    }

    /// <summary>Formats a page exception's text with its stack frames, the way a browser console prints it.</summary>
    /// <param name="text">The error text, such as "Error: boom".</param>
    /// <param name="frames">Formatted stack frames, or null.</param>
    /// <returns>The message.</returns>
    public static string ErrorMessage(string text, string[] frames)
        => frames == null || frames.Length == 0 ? text : text + Environment.NewLine + string.Join(Environment.NewLine, frames);
}
