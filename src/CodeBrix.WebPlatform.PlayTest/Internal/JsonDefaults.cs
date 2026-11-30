using System.Text.Json;
using System.Text.Json.Serialization;

namespace CodeBrix.WebPlatform.PlayTest.Internal;

/// <summary>The one set of JSON options used for protocol parameters and typed results.</summary>
internal static class JsonDefaults
{
    /// <summary>
    /// The nesting limit for protocol messages. DOM serialisations (DOM.getDocument depth -1, BiDi node
    /// trees) nest one level per element, far past the default limit of 64.
    /// </summary>
    public const int MaxDepth = 1024;

    /// <summary>camelCase names, case-insensitive reads, nulls left out when writing.</summary>
    public static readonly JsonSerializerOptions Protocol = new JsonSerializerOptions
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        MaxDepth = MaxDepth,
    };

    /// <summary>Options for parsing whole incoming messages.</summary>
    public static readonly JsonDocumentOptions Document = new JsonDocumentOptions
    {
        MaxDepth = MaxDepth,
    };

    /// <summary>Options for writing outgoing messages (deep parameters pass through unchanged).</summary>
    public static readonly JsonWriterOptions Writer = new JsonWriterOptions
    {
        MaxDepth = MaxDepth,
        SkipValidation = true,
    };

    /// <summary>An empty JSON object, for commands without parameters and replies without a result.</summary>
    public static readonly JsonElement EmptyObject = CreateEmptyObject();

    private static JsonElement CreateEmptyObject()
    {
        using var document = JsonDocument.Parse("{}");
        return document.RootElement.Clone();
    }
}
