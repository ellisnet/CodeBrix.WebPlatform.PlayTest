using System;

namespace CodeBrix.WebPlatform.PlayTest.Protocols;

/// <summary>
/// Makes a browser's message readable when a text in it holds HALF a character. A character outside the first Unicode
/// plane (a cuneiform sign, an emoji) is two UTF-16 units, a surrogate pair. Chrome and Edge shorten long texts in their
/// answers by units and may cut between the two; a page's own strings may hold a single half as well. The message then has
/// an escape such as <c>\ud808</c> without its other half: valid JSON, but <c>System.Text.Json</c> refuses to read a string
/// from it. Every lone half becomes U+FFFD, the replacement character, as a browser itself shows it.
/// </summary>
/// <remarks>
/// <see cref="ProtocolConnection"/> applies it to each message BEFORE it is parsed. That is the one place every text of a
/// browser passes: node values, attributes, console and error texts, evaluation results, property names and typed results.
/// The replacement is as long as what it replaces, both in the message and in the text (one unit), so offsets into a text
/// (<c>DOMSnapshot</c>'s text boxes) stay right.
/// </remarks>
internal static class LoneSurrogates
{
    private const int EscapeLength = 6;

    /// <summary>Replaces the escapes of lone surrogates in a JSON text by <c>\ufffd</c>, in place; every other byte stays as it is.</summary>
    /// <param name="json">The JSON text, in UTF-8.</param>
    /// <returns>How many were replaced.</returns>
    public static int Replace(Span<byte> json)
    {
        int replaced = 0;
        while (true)
        {
            // JSON has backslashes only inside strings, where each one starts an escape.
            int start = json.IndexOf((byte)'\\');
            if (start < 0 || start + 1 >= json.Length)
            {
                return replaced;
            }
            json = json.Slice(start);
            if (IsEscape(json, high: true) && IsEscape(json.Slice(EscapeLength), high: false))
            {
                json = json.Slice(2 * EscapeLength);
            }
            else if (IsEscape(json, high: true) || IsEscape(json, high: false))
            {
                "\\ufffd"u8.CopyTo(json);
                replaced++;
                json = json.Slice(EscapeLength);
            }
            else
            {
                json = json.Slice(2);
            }
        }
    }

    /// <summary>True when the text starts with the escape of a high (D800 to DBFF) or a low (DC00 to DFFF) surrogate.</summary>
    private static bool IsEscape(ReadOnlySpan<byte> json, bool high)
    {
        if (json.Length < EscapeLength || json[0] != '\\' || json[1] != 'u' || (json[2] | 0x20) != 'd')
        {
            return false;
        }
        int digit = json[3] | 0x20;
        return high ? digit is '8' or '9' or 'a' or 'b' : digit is >= 'c' and <= 'f';
    }
}
