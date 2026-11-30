using System;
using System.Text;
using System.Text.RegularExpressions;

namespace CodeBrix.WebPlatform.PlayTest.Engine;

/// <summary>
/// Matches URLs against what a test gives: a glob string, a regular expression or a predicate. Written
/// for this library from the familiar API's DOCUMENTED glob rules: <c>*</c> matches any characters except
/// <c>/</c>; <c>**</c> matches any characters including <c>/</c> (and <c>/**/</c> also matches a single
/// <c>/</c>); <c>?</c> matches a literal question mark; <c>{a,b}</c> matches one of the comma-separated
/// options; <c>\</c> escapes the next character. A glob must match the whole URL. A glob that does not
/// start with <c>*</c> is first resolved against the context's base URL, when there is one. An empty glob
/// matches every URL. Routes and the request and response waits (phase 6) use the same matcher.
/// </summary>
// The rules follow urlMatch.ts of microsoft/playwright v1.65.1 (globToRegexPattern; see THIRD-PARTY-NOTICES.txt).
internal sealed class UrlMatcher
{
    private readonly Regex regex;
    private readonly Func<string, bool> predicate;

    private UrlMatcher(string description, Regex regex, Func<string, bool> predicate)
    {
        Description = description;
        this.regex = regex;
        this.predicate = predicate;
    }

    /// <summary>The matcher in words, for messages.</summary>
    public string Description { get; }

    /// <summary>A glob matcher.</summary>
    /// <param name="glob">The glob.</param>
    /// <param name="baseUrl">The context's base URL, or null.</param>
    /// <returns>The matcher.</returns>
    public static UrlMatcher Glob(string glob, string baseUrl)
    {
        ArgumentNullException.ThrowIfNull(glob);
        if (glob.Length == 0)
        {
            return new UrlMatcher("any URL", null, _ => true);
        }
        var resolved = Resolve(baseUrl, glob);
        return new UrlMatcher("URL matching \"" + resolved + "\"", new Regex(GlobToRegex(resolved), RegexOptions.CultureInvariant), null);
    }

    /// <summary>A regular-expression matcher (a match anywhere in the URL counts, as with JavaScript's <c>test</c>).</summary>
    /// <param name="pattern">The expression.</param>
    /// <returns>The matcher.</returns>
    public static UrlMatcher Pattern(Regex pattern)
    {
        ArgumentNullException.ThrowIfNull(pattern);
        return new UrlMatcher("URL matching /" + pattern + "/", pattern, null);
    }

    /// <summary>A predicate matcher.</summary>
    /// <param name="predicate">The predicate over the URL.</param>
    /// <returns>The matcher.</returns>
    public static UrlMatcher Predicate(Func<string, bool> predicate)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        return new UrlMatcher("URL accepted by the predicate", null, predicate);
    }

    /// <summary>True when the URL matches.</summary>
    /// <param name="url">The URL.</param>
    /// <returns>True when it matches.</returns>
    public bool Matches(string url)
    {
        url ??= "";
        return regex != null ? regex.IsMatch(url) : predicate(url);
    }

    /// <summary>Resolves a relative address against a base URL the way a browser resolves a link.</summary>
    /// <param name="baseUrl">The base, or null.</param>
    /// <param name="url">The address.</param>
    /// <returns>The absolute address, or <paramref name="url"/> when there is no base or it is already absolute.</returns>
    public static string Resolve(string baseUrl, string url)
    {
        if (string.IsNullOrEmpty(baseUrl) || url.StartsWith('*'))
        {
            return url;
        }
        if (Uri.TryCreate(url, UriKind.Absolute, out var absolute) && !string.IsNullOrEmpty(absolute.Scheme) && url.Contains(':', StringComparison.Ordinal))
        {
            return url;
        }
        return Uri.TryCreate(new Uri(baseUrl, UriKind.Absolute), url, out var combined) ? combined.ToString() : url;
    }

    /// <summary>The regular expression of a glob (anchored at both ends).</summary>
    /// <param name="glob">The glob.</param>
    /// <returns>The expression.</returns>
    public static string GlobToRegex(string glob)
    {
        var text = new StringBuilder("^");
        bool inGroup = false;
        for (int i = 0; i < glob.Length; i++)
        {
            char c = glob[i];
            if (c == '\\' && i + 1 < glob.Length)
            {
                text.Append(Regex.Escape(glob[++i].ToString()));
                continue;
            }
            if (c == '*')
            {
                int stars = 1;
                while (i + 1 < glob.Length && glob[i + 1] == '*')
                {
                    stars++;
                    i++;
                }
                if (stars == 1)
                {
                    text.Append("[^/]*");
                }
                else if (i + 1 < glob.Length && glob[i + 1] == '/')
                {
                    bool afterSlash = i - stars >= 0 && glob[i - stars] == '/';
                    // "/**/" matches "/" or "/something/", never "//" (the familiar rule: ((.+/)|) after a slash).
                    text.Append(afterSlash ? "(?:.+/)?" : ".*/");
                    i++;
                }
                else
                {
                    text.Append(".*");
                }
                continue;
            }
            switch (c)
            {
                case '{':
                    if (inGroup)
                    {
                        throw new ArgumentException("The URL pattern \"" + glob + "\" nests '{' inside '{', which is not supported.");
                    }
                    inGroup = true;
                    text.Append("(?:");
                    break;
                case '}':
                    if (!inGroup)
                    {
                        throw new ArgumentException("The URL pattern \"" + glob + "\" has a '}' without its '{'.");
                    }
                    inGroup = false;
                    text.Append(')');
                    break;
                case ',':
                    text.Append(inGroup ? "|" : ",");
                    break;
                default:
                    text.Append(Regex.Escape(c.ToString()));
                    break;
            }
        }
        if (inGroup)
        {
            throw new ArgumentException("The URL pattern \"" + glob + "\" has a '{' without its '}'.");
        }
        return text.Append('$').ToString();
    }
}
