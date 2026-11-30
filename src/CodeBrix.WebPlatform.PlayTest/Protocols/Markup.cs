using System;

namespace CodeBrix.WebPlatform.PlayTest.Protocols;

/// <summary>Small helpers over the browser's own HTML serialisation.</summary>
internal static class Markup
{
    /// <summary>
    /// An element's inner markup from its outer markup: what lies between the end of the start tag and the start of
    /// the end tag. Attribute values in the browser's serialisation are always double-quoted with every quote
    /// escaped, so the start tag ends at the first '&gt;' outside quotes.
    /// </summary>
    /// <param name="outerHtml">The element's outer markup.</param>
    /// <param name="localName">The element's local name.</param>
    /// <returns>The inner markup.</returns>
    public static string InnerFromOuter(string outerHtml, string localName)
    {
        if (string.IsNullOrEmpty(outerHtml))
        {
            return "";
        }
        bool quoted = false;
        int start = -1;
        for (int i = 0; i < outerHtml.Length; i++)
        {
            char c = outerHtml[i];
            if (c == '"')
            {
                quoted = !quoted;
            }
            else if (c == '>' && !quoted)
            {
                start = i + 1;
                break;
            }
        }
        if (start < 0)
        {
            return "";
        }
        var endTag = "</" + localName + ">";
        int end = outerHtml.EndsWith(endTag, StringComparison.OrdinalIgnoreCase) ? outerHtml.Length - endTag.Length : outerHtml.Length;
        return end > start ? outerHtml.Substring(start, end - start) : "";
    }
}
