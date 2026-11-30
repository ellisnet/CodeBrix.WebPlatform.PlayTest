using System;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using CodeBrix.WebPlatform.PlayTest.Protocols;

namespace CodeBrix.WebPlatform.PlayTest.Engine;

/// <summary>
/// The .NET side of the developer's <c>EvaluateAsync</c>: the argument to JSON, the page's value (a protocol
/// remote value) to JSON and on to the requested type. System.Text.Json does the conversions.
/// </summary>
internal static class Evaluation
{
    /// <summary>
    /// The options for the argument and the result: property names as written (an anonymous object's
    /// <c>Name</c> stays <c>Name</c>), case-insensitive reading into .NET types, NaN and the infinities read
    /// as named literals, deep nesting allowed.
    /// </summary>
    public static readonly JsonSerializerOptions Options = new JsonSerializerOptions
    {
        PropertyNameCaseInsensitive = true,
        NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
        MaxDepth = 256,
    };

    private static readonly Regex FunctionKeyword = new Regex(@"^(async)?\s*function(\s|\()", RegexOptions.CultureInvariant);

    /// <summary>
    /// The familiar rule for the developer's text: it is trimmed, and a text that starts with the
    /// <c>function</c> keyword (or <c>async function</c>) is put in parentheses, so it reads as a function
    /// EXPRESSION rather than a function statement. The text itself is not changed otherwise.
    /// </summary>
    /// <param name="expression">The developer's expression or function text.</param>
    /// <returns>The text to evaluate.</returns>
    public static string Normalize(string expression)
    {
        var trimmed = expression.Trim();
        return FunctionKeyword.IsMatch(trimmed) ? "(" + trimmed + ")" : trimmed;
    }

    /// <summary>The argument as JSON; null (no argument) when the caller passed none.</summary>
    /// <param name="arg">The argument.</param>
    /// <returns>The JSON, or null.</returns>
    /// <exception cref="PlayTestException">The argument cannot be serialised.</exception>
    public static JsonElement? SerializeArgument(object arg)
    {
        if (arg == null)
        {
            return null;
        }
        try
        {
            return arg is JsonElement element ? element.Clone() : JsonSerializer.SerializeToElement(arg, arg.GetType(), Options);
        }
        catch (Exception ex) when (ex is NotSupportedException || ex is JsonException || ex is InvalidOperationException)
        {
            throw new PlayTestException("The argument of EvaluateAsync could not be serialised as JSON: " + ex.Message, ex);
        }
    }

    /// <summary>The page's value as JSON, or null for undefined and null.</summary>
    /// <param name="result">The back end's result.</param>
    /// <returns>The JSON, or null.</returns>
    public static JsonElement? ToJson(BackendEvaluation result)
    {
        var node = RemoteValues.ToPlainJson(result.RemoteValue);
        return node == null ? null : JsonSerializer.SerializeToElement(node, Options);
    }

    /// <summary>The page's value as <typeparamref name="T"/> (default for undefined and null).</summary>
    /// <typeparam name="T">The requested type.</typeparam>
    /// <param name="result">The back end's result.</param>
    /// <returns>The value.</returns>
    /// <exception cref="PlayTestException">The value does not fit the type.</exception>
    public static T Convert<T>(BackendEvaluation result)
    {
        var json = ToJson(result);
        if (json == null)
        {
            return default;
        }
        if (typeof(T) == typeof(JsonElement))
        {
            return (T)(object)json.Value;
        }
        if (typeof(T) == typeof(JsonElement?))
        {
            return (T)(object)json;
        }
        try
        {
            return json.Value.Deserialize<T>(Options);
        }
        catch (Exception ex) when (ex is JsonException || ex is NotSupportedException || ex is InvalidOperationException)
        {
            throw new PlayTestException("The result of EvaluateAsync (" + Shorten(json.Value.GetRawText()) + ") cannot be converted to "
                                        + typeof(T).Name + ": " + ex.Message, ex);
        }
    }

    private static string Shorten(string text) => text.Length <= 200 ? text : text.Substring(0, 200) + "...";
}
