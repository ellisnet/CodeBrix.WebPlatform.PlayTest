using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using CodeBrix.WebPlatform.PlayTest.Protocols;

namespace CodeBrix.WebPlatform.PlayTest.Selectors;

// The rules in this file follow, in C#, the text rules of microsoft/playwright at v1.65.1 (Apache-2.0):
// packages/isomorphic/stringUtils.ts (normalizeWhiteSpace), packages/injected/src/selectorUtils.ts (elementText,
// elementMatchesText, getElementLabels, shouldSkipForTextMatching) and packages/injected/src/injectedScript.ts
// (createTextMatcher, createAttributeMatcher). They run on the protocol's DOM snapshot, not in the page.

/// <summary>An element's text for matching: the whole text, its whitespace-normalised form and its own text runs.</summary>
internal sealed class ElementText
{
    /// <summary>No text.</summary>
    public static readonly ElementText Empty = new ElementText("", "", Array.Empty<string>());

    /// <summary>Creates the record.</summary>
    /// <param name="full">The whole text.</param>
    /// <param name="normalized">The whole text with whitespace normalised.</param>
    /// <param name="immediate">The runs of the element's own text nodes.</param>
    public ElementText(string full, string normalized, IReadOnlyList<string> immediate)
    {
        Full = full;
        Normalized = normalized;
        Immediate = immediate;
    }

    /// <summary>The whole text (text nodes of the element, its descendants and its open shadow tree).</summary>
    public string Full { get; }

    /// <summary>The whole text, whitespace normalised.</summary>
    public string Normalized { get; }

    /// <summary>The runs of the element's own text nodes.</summary>
    public IReadOnlyList<string> Immediate { get; }
}

/// <summary>How much of an element a text matcher matches.</summary>
internal enum TextMatch
{
    /// <summary>Not at all.</summary>
    None,

    /// <summary>The element, and none of its child elements.</summary>
    Self,

    /// <summary>The element and one of its child elements (the child is the better match).</summary>
    SelfAndChildren,
}

/// <summary>The text rules: whitespace normalisation, element text, label texts.</summary>
internal static class TextRules
{
    /// <summary>Removes zero-width spaces and soft hyphens, trims, and collapses whitespace runs to one space.</summary>
    /// <param name="text">The text.</param>
    /// <returns>The normalised text.</returns>
    public static string NormalizeWhiteSpace(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return "";
        }
        var builder = new StringBuilder(text.Length);
        bool space = false;
        foreach (var c in text)
        {
            if (c == '​' || c == '­')
            {
                continue;
            }
            if (char.IsWhiteSpace(c))
            {
                space = builder.Length > 0;
                continue;
            }
            if (space)
            {
                builder.Append(' ');
                space = false;
            }
            builder.Append(c);
        }
        return builder.ToString();
    }

    /// <summary>True for elements whose text never takes part in text matching (script, style, the head).</summary>
    /// <param name="node">The node.</param>
    /// <returns>True when skipped.</returns>
    public static bool ShouldSkipForTextMatching(DomNode node)
    {
        var tag = node.TagName;
        if (tag == "SCRIPT" || tag == "NOSCRIPT" || tag == "STYLE")
        {
            return true;
        }
        return node.Closest("HEAD") != null;
    }
}

/// <summary>Element texts of one snapshot, computed once each.</summary>
internal sealed class TextCache
{
    private readonly Dictionary<DomNode, ElementText> cache = new Dictionary<DomNode, ElementText>();

    /// <summary>The element's (or shadow root's) text.</summary>
    /// <param name="root">The element or shadow root.</param>
    /// <returns>The text.</returns>
    public ElementText Of(DomNode root)
    {
        if (cache.TryGetValue(root, out var known))
        {
            return known;
        }
        var value = ElementText.Empty;
        if (!(root.IsElement && TextRules.ShouldSkipForTextMatching(root)))
        {
            var type = (root.GetAttribute("type") ?? "").ToLowerInvariant();
            if (root.TagName == "INPUT" && (type == "submit" || type == "button" || type == "reset"))
            {
                var buttonValue = root.GetAttribute("value") ?? "";
                value = new ElementText(buttonValue, TextRules.NormalizeWhiteSpace(buttonValue), new[] { buttonValue });
            }
            else
            {
                var full = new StringBuilder();
                var immediate = new List<string>();
                var current = new StringBuilder();
                foreach (var child in root.Children)
                {
                    if (child.NodeType == 3)
                    {
                        full.Append(child.NodeValue);
                        current.Append(child.NodeValue);
                    }
                    else if (child.NodeType == 8)
                    {
                        continue;
                    }
                    else
                    {
                        if (current.Length > 0)
                        {
                            immediate.Add(current.ToString());
                        }
                        current.Clear();
                        if (child.IsElement)
                        {
                            full.Append(Of(child).Full);
                        }
                    }
                }
                if (current.Length > 0)
                {
                    immediate.Add(current.ToString());
                }
                if (root.ShadowRoot != null)
                {
                    full.Append(Of(root.ShadowRoot).Full);
                }
                var text = full.ToString();
                value = new ElementText(text, TextRules.NormalizeWhiteSpace(text), immediate);
            }
        }
        cache[root] = value;
        return value;
    }

    /// <summary>Whether a matcher matches the element itself, or a child element better.</summary>
    /// <param name="element">The element.</param>
    /// <param name="matcher">The matcher.</param>
    /// <returns>The match.</returns>
    public TextMatch Matches(DomNode element, TextMatcher matcher)
    {
        if (TextRules.ShouldSkipForTextMatching(element) || !matcher.Matches(Of(element)))
        {
            return TextMatch.None;
        }
        foreach (var child in element.Children)
        {
            if (child.IsElement && matcher.Matches(Of(child)))
            {
                return TextMatch.SelfAndChildren;
            }
        }
        if (element.ShadowRoot != null && matcher.Matches(Of(element.ShadowRoot)))
        {
            return TextMatch.SelfAndChildren;
        }
        return TextMatch.Self;
    }

    /// <summary>
    /// The texts that label an element: its aria-labelledby elements' texts, else its aria-label, else (for a
    /// labelable form control) the texts of its label elements (a label for its id, or the label around it).
    /// </summary>
    /// <param name="snapshot">The snapshot.</param>
    /// <param name="element">The element.</param>
    /// <returns>The label texts.</returns>
    public IReadOnlyList<ElementText> Labels(DomSnapshot snapshot, DomNode element)
    {
        var labelledBy = AriaRules.IdRefs(snapshot, element, element.GetAttribute("aria-labelledby"));
        if (labelledBy != null)
        {
            return labelledBy.Select(Of).ToList();
        }
        var ariaLabel = element.GetAttribute("aria-label");
        if (ariaLabel != null && ariaLabel.Trim().Length > 0)
        {
            return new[] { new ElementText(ariaLabel, TextRules.NormalizeWhiteSpace(ariaLabel), new[] { ariaLabel }) };
        }
        if (AriaRules.IsLabelable(element))
        {
            return AriaRules.LabelsOf(snapshot, element).Select(Of).ToList();
        }
        return Array.Empty<ElementText>();
    }
}

/// <summary>What a text matcher compares.</summary>
internal enum TextMatchKind
{
    /// <summary>Case-insensitive substring of the normalised text (the default).</summary>
    Lax,

    /// <summary>The whole normalised text, case included (Exact = true).</summary>
    Strict,

    /// <summary>A regular expression against the whole text.</summary>
    Regex,
}

/// <summary>A text matcher: lax (substring, any case), strict (whole text) or a regular expression.</summary>
internal sealed class TextMatcher
{
    private readonly string normalizedValue;

    private TextMatcher(TextMatchKind kind, string value, Regex regex)
    {
        Kind = kind;
        Value = value;
        Pattern = regex;
        normalizedValue = value == null ? null : TextRules.NormalizeWhiteSpace(value);
        if (kind == TextMatchKind.Lax)
        {
            normalizedValue = normalizedValue.ToLowerInvariant();
        }
    }

    /// <summary>The kind.</summary>
    public TextMatchKind Kind { get; }

    /// <summary>The text, for the string kinds.</summary>
    public string Value { get; }

    /// <summary>The expression, for the regular-expression kind.</summary>
    public Regex Pattern { get; }

    /// <summary>A string matcher: whole text with <paramref name="exact"/>, else substring in any case.</summary>
    /// <param name="text">The text.</param>
    /// <param name="exact">True for the whole text, case included.</param>
    /// <returns>The matcher.</returns>
    public static TextMatcher ForText(string text, bool exact)
    {
        ArgumentNullException.ThrowIfNull(text);
        return new TextMatcher(exact ? TextMatchKind.Strict : TextMatchKind.Lax, text, null);
    }

    /// <summary>A regular-expression matcher.</summary>
    /// <param name="regex">The expression.</param>
    /// <returns>The matcher.</returns>
    public static TextMatcher ForRegex(Regex regex)
    {
        ArgumentNullException.ThrowIfNull(regex);
        return new TextMatcher(TextMatchKind.Regex, null, regex);
    }

    /// <summary>True when the element text matches.</summary>
    /// <param name="text">The element text.</param>
    /// <returns>True when it matches.</returns>
    public bool Matches(ElementText text) => Kind switch
    {
        TextMatchKind.Regex => Pattern.IsMatch(text.Full),
        TextMatchKind.Strict => string.Equals(text.Normalized, normalizedValue, StringComparison.Ordinal),
        _ => text.Normalized.ToLowerInvariant().Contains(normalizedValue, StringComparison.Ordinal),
    };

    /// <summary>True when a plain string matches (an accessible name; already normalised by the caller when needed).</summary>
    /// <param name="value">The string.</param>
    /// <returns>True when it matches.</returns>
    public bool MatchesString(string value)
    {
        var normalized = TextRules.NormalizeWhiteSpace(value ?? "");
        return Kind switch
        {
            TextMatchKind.Regex => Pattern.IsMatch(normalized),
            TextMatchKind.Strict => string.Equals(normalized, normalizedValue, StringComparison.Ordinal),
            _ => normalized.ToLowerInvariant().Contains(normalizedValue, StringComparison.Ordinal),
        };
    }

    /// <summary>The matcher in the familiar notation of the API, for descriptions.</summary>
    /// <returns>The text.</returns>
    public string Describe() => Kind == TextMatchKind.Regex ? "new Regex(\"" + Pattern + "\")" : "\"" + Value + "\"";
}

/// <summary>An attribute matcher: exact (case-sensitive equality), substring in any case, or a regular expression.</summary>
internal sealed class AttributeMatcher
{
    private AttributeMatcher(string value, bool exact, Regex regex)
    {
        Value = value;
        Exact = exact;
        Pattern = regex;
    }

    /// <summary>The value, for the string kinds.</summary>
    public string Value { get; }

    /// <summary>True for case-sensitive equality.</summary>
    public bool Exact { get; }

    /// <summary>The expression, or null.</summary>
    public Regex Pattern { get; }

    /// <summary>A string matcher.</summary>
    /// <param name="value">The value.</param>
    /// <param name="exact">True for case-sensitive equality; false for a case-insensitive substring.</param>
    /// <returns>The matcher.</returns>
    public static AttributeMatcher ForText(string value, bool exact)
    {
        ArgumentNullException.ThrowIfNull(value);
        return new AttributeMatcher(value, exact, null);
    }

    /// <summary>A regular-expression matcher.</summary>
    /// <param name="regex">The expression.</param>
    /// <returns>The matcher.</returns>
    public static AttributeMatcher ForRegex(Regex regex)
    {
        ArgumentNullException.ThrowIfNull(regex);
        return new AttributeMatcher(null, false, regex);
    }

    /// <summary>True when the attribute value matches.</summary>
    /// <param name="value">The value.</param>
    /// <returns>True when it matches.</returns>
    public bool Matches(string value)
    {
        if (value == null)
        {
            return false;
        }
        if (Pattern != null)
        {
            return Pattern.IsMatch(value);
        }
        return Exact ? string.Equals(value, Value, StringComparison.Ordinal) : value.Contains(Value, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>The matcher in the familiar notation of the API, for descriptions.</summary>
    /// <returns>The text.</returns>
    public string Describe() => Pattern != null ? "new Regex(\"" + Pattern + "\")" : "\"" + Value + "\"";
}
