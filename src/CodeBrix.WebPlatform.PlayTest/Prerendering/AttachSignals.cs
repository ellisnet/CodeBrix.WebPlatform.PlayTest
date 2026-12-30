using System;
using System.Collections.Generic;

namespace CodeBrix.WebPlatform.PlayTest.Prerendering;

/// <summary>
/// What a prerendered page of CodeBrix.WebPlatform shows of its attach to a watcher outside it: the mark its root
/// element carries from the build until the application is bound, and the three console messages. These texts are the
/// platform's (its browser code writes them); no other trace of the attach is left in the page.
/// </summary>
internal static class AttachSignals
{
    /// <summary>The attribute of the root element of a page that is waiting for its application; removed when the application is bound.</summary>
    public const string Mark = "data-attach";

    /// <summary>The start of the console WARNING of a page drawn afresh in place; the reason follows it.</summary>
    public const string DrawnAfreshPrefix = "The page was drawn afresh in place, not attached to as it arrived:";

    /// <summary>
    /// The start of the console WARNING of an application that is not attached yet because it still waits for an answer or
    /// for a piece of its code; the reason follows it. The mark stays, and the attach goes on when what it waits for comes.
    /// </summary>
    public const string StillWaitingPrefix = "The application is not attached to this page yet:";

    /// <summary>The start of the console ERROR of an application that stopped; the mark then stays for good.</summary>
    public const string StoppedPrefix = "The application could not be attached to this page";

    // Elements whose content the HTML parser takes as text (with scripting on), so a tag written there is no element.
    private static readonly HashSet<string> TextElements = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "script", "style", "textarea", "title", "noscript", "iframe", "noembed", "noframes", "xmp",
    };

    /// <summary>
    /// True when an element of the HTML document carries the mark. The markup is read as a browser's tokenizer reads it:
    /// the attribute's name in a text, in a comment, in a script or data block, or in another attribute's value is no mark.
    /// </summary>
    /// <param name="html">The document, as the server sent it.</param>
    /// <returns>True for a page that waits for its application.</returns>
    public static bool IsMarked(string html)
    {
        int i = 0;
        while (html != null && (i = html.IndexOf('<', i)) >= 0 && i + 1 < html.Length)
        {
            if (string.CompareOrdinal(html, i, "<!--", 0, 4) == 0)
            {
                i = After(html, "-->", i + 4);
            }
            else if (char.IsAsciiLetter(html[i + 1]))
            {
                int start = i + 1;
                i = EndOfName(html, start);
                var name = html.Substring(start, i - start);
                if (ReadAttributes(html, ref i))
                {
                    return true;
                }
                if (TextElements.Contains(name))
                {
                    int end = html.IndexOf("</" + name, i, StringComparison.OrdinalIgnoreCase);
                    i = end < 0 ? html.Length : end;
                }
            }
            else if (html[i + 1] is '/' or '!' or '?')
            {
                i = After(html, ">", i + 2);
            }
            else
            {
                i++;
            }
        }
        return false;
    }

    /// <summary>Reads a start tag's attributes up to and including its '>'; true when the mark is among them.</summary>
    private static bool ReadAttributes(string html, ref int i)
    {
        while (true)
        {
            while (i < html.Length && (IsSpace(html[i]) || html[i] == '/'))
            {
                i++;
            }
            if (i >= html.Length)
            {
                return false;
            }
            if (html[i] == '>')
            {
                i++;
                return false;
            }
            int start = i;
            i++; // An attribute's name has at least one character, whatever it is.
            while (i < html.Length && !IsSpace(html[i]) && html[i] is not ('/' or '>' or '='))
            {
                i++;
            }
            if (i - start == Mark.Length && string.Compare(html, start, Mark, 0, Mark.Length, StringComparison.OrdinalIgnoreCase) == 0)
            {
                return true;
            }
            while (i < html.Length && IsSpace(html[i]))
            {
                i++;
            }
            if (i < html.Length && html[i] == '=')
            {
                SkipValue(html, ref i);
            }
        }
    }

    private static void SkipValue(string html, ref int i)
    {
        i++;
        while (i < html.Length && IsSpace(html[i]))
        {
            i++;
        }
        if (i < html.Length && html[i] is '"' or '\'')
        {
            i = After(html, html[i].ToString(), i + 1);
            return;
        }
        while (i < html.Length && !IsSpace(html[i]) && html[i] != '>')
        {
            i++;
        }
    }

    private static int EndOfName(string html, int i)
    {
        while (i < html.Length && !IsSpace(html[i]) && html[i] is not ('/' or '>'))
        {
            i++;
        }
        return i;
    }

    private static int After(string html, string end, int from)
    {
        int found = from >= html.Length ? -1 : html.IndexOf(end, from, StringComparison.Ordinal);
        return found < 0 ? html.Length : found + end.Length;
    }

    private static bool IsSpace(char c) => c is ' ' or '\t' or '\n' or '\f' or '\r';
}
