using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace CodeBrix.WebPlatform.PlayTest.Selectors;

// The composition rules (steps applied to the previous step's elements; and / or evaluated from the query's own
// root; has / chain evaluated with each element as the root; nth over the whole set) follow
// packages/injected/src/injectedScript.ts (querySelectorAll and the internal:* engines) and
// packages/isomorphic/locatorUtils.ts of microsoft/playwright at v1.65.1 (Apache-2.0), written as C# data.

/// <summary>One step of a locator's query.</summary>
internal abstract class LocatorStep
{
    /// <summary>The step in the familiar C# notation, for descriptions and messages.</summary>
    /// <returns>The text.</returns>
    public abstract string Describe();
}

/// <summary>Descendants matching a CSS selector (the browser's own engine).</summary>
internal sealed class CssStep : LocatorStep
{
    /// <summary>The selector (a "css=" prefix removed).</summary>
    public string Selector { get; init; }

    /// <summary>The selector as the caller wrote it.</summary>
    public string Original { get; init; }

    /// <inheritdoc/>
    public override string Describe() => "Locator(\"" + Original + "\")";
}

/// <summary>Descendants with an ARIA role and the states and name asked for.</summary>
internal sealed class RoleStep : LocatorStep
{
    /// <summary>The role, as the familiar enum member.</summary>
    public AriaRole AriaRole { get; init; }

    /// <summary>The ARIA role name ("button").</summary>
    public string Role { get; init; }

    /// <summary>The name matcher, or null.</summary>
    public TextMatcher Name { get; init; }

    /// <summary>The description matcher, or null.</summary>
    public TextMatcher Description { get; init; }

    /// <summary>The checked state wanted, or null.</summary>
    public bool? Checked { get; init; }

    /// <summary>The disabled state wanted, or null.</summary>
    public bool? Disabled { get; init; }

    /// <summary>The expanded state wanted, or null.</summary>
    public bool? Expanded { get; init; }

    /// <summary>True to include hidden elements.</summary>
    public bool IncludeHidden { get; init; }

    /// <summary>The level wanted, or null.</summary>
    public int? Level { get; init; }

    /// <summary>The pressed state wanted, or null.</summary>
    public bool? Pressed { get; init; }

    /// <summary>The selected state wanted, or null.</summary>
    public bool? Selected { get; init; }

    /// <inheritdoc/>
    public override string Describe()
    {
        var options = new List<string>();
        if (Name != null)
        {
            options.Add((Name.Kind == TextMatchKind.Regex ? "NameRegex = " : "Name = ") + Name.Describe());
            if (Name.Kind == TextMatchKind.Strict)
            {
                options.Add("Exact = true");
            }
        }
        if (Description != null)
        {
            options.Add((Description.Kind == TextMatchKind.Regex ? "DescriptionRegex = " : "Description = ") + Description.Describe());
        }
        Add(options, "Checked", Checked);
        Add(options, "Disabled", Disabled);
        Add(options, "Expanded", Expanded);
        if (IncludeHidden)
        {
            options.Add("IncludeHidden = true");
        }
        if (Level != null)
        {
            options.Add("Level = " + Level.Value);
        }
        Add(options, "Pressed", Pressed);
        Add(options, "Selected", Selected);
        return "GetByRole(AriaRole." + AriaRole + (options.Count > 0 ? ", new() { " + string.Join(", ", options) + " }" : "") + ")";
    }

    private static void Add(List<string> options, string name, bool? value)
    {
        if (value != null)
        {
            options.Add(name + " = " + (value.Value ? "true" : "false"));
        }
    }
}

/// <summary>The smallest elements whose text matches (the scope element itself included).</summary>
internal sealed class TextStep : LocatorStep
{
    /// <summary>The matcher.</summary>
    public TextMatcher Matcher { get; init; }

    /// <inheritdoc/>
    public override string Describe()
        => "GetByText(" + Matcher.Describe() + (Matcher.Kind == TextMatchKind.Strict ? ", new() { Exact = true }" : "") + ")";
}

/// <summary>Descendants whose labels match: aria-labelledby, aria-label, or the control's label elements.</summary>
internal sealed class LabelStep : LocatorStep
{
    /// <summary>The matcher.</summary>
    public TextMatcher Matcher { get; init; }

    /// <inheritdoc/>
    public override string Describe()
        => "GetByLabel(" + Matcher.Describe() + (Matcher.Kind == TextMatchKind.Strict ? ", new() { Exact = true }" : "") + ")";
}

/// <summary>Descendants whose attribute matches (placeholder, alt, title; the test id attribute).</summary>
internal sealed class AttributeStep : LocatorStep
{
    /// <summary>The attribute names (several only for a comma-separated test id attribute).</summary>
    public IReadOnlyList<string> Attributes { get; init; }

    /// <summary>The matcher.</summary>
    public AttributeMatcher Matcher { get; init; }

    /// <summary>The familiar method name: GetByPlaceholder, GetByAltText, GetByTitle or GetByTestId.</summary>
    public string Method { get; init; }

    /// <inheritdoc/>
    public override string Describe()
        => Method + "(" + Matcher.Describe() + (Matcher.Exact && Method != "GetByTestId" ? ", new() { Exact = true }" : "") + ")";
}

/// <summary>Keeps the elements whose text matches (or, negated, does not).</summary>
internal sealed class HasTextStep : LocatorStep
{
    /// <summary>The matcher.</summary>
    public TextMatcher Matcher { get; init; }

    /// <summary>True for HasNotText.</summary>
    public bool Negate { get; init; }

    /// <inheritdoc/>
    public override string Describe()
        => "Filter(new() { " + (Negate ? "HasNot" : "Has") + "Text" + (Matcher.Kind == TextMatchKind.Regex ? "Regex" : "") + " = " + Matcher.Describe() + " })";
}

/// <summary>Keeps the elements inside which another locator finds something (or, negated, nothing).</summary>
internal sealed class HasStep : LocatorStep
{
    /// <summary>The inner query.</summary>
    public LocatorQuery Inner { get; init; }

    /// <summary>True for HasNot.</summary>
    public bool Negate { get; init; }

    /// <inheritdoc/>
    public override string Describe() => "Filter(new() { " + (Negate ? "HasNot" : "Has") + " = " + Inner.Describe() + " })";
}

/// <summary>Keeps the visible (or the hidden) elements.</summary>
internal sealed class VisibleStep : LocatorStep
{
    /// <summary>True to keep visible elements.</summary>
    public bool Visible { get; init; }

    /// <inheritdoc/>
    public override string Describe() => "Filter(new() { Visible = " + (Visible ? "true" : "false") + " })";
}

/// <summary>One element of the set by position (negative from the end).</summary>
internal sealed class NthStep : LocatorStep
{
    /// <summary>The position.</summary>
    public int Index { get; init; }

    /// <inheritdoc/>
    public override string Describe() => Index == 0 ? "First" : Index == -1 ? "Last" : "Nth(" + Index + ")";
}

/// <summary>Keeps the elements another locator also matches (And) or adds the ones it matches (Or).</summary>
internal sealed class CombineStep : LocatorStep
{
    /// <summary>The other query.</summary>
    public LocatorQuery Other { get; init; }

    /// <summary>True for Or, false for And.</summary>
    public bool Union { get; init; }

    /// <inheritdoc/>
    public override string Describe() => (Union ? "Or(" : "And(") + Other.Describe() + ")";
}

/// <summary>Searches with another locator inside each element of the set.</summary>
internal sealed class ChainStep : LocatorStep
{
    /// <summary>The inner query.</summary>
    public LocatorQuery Inner { get; init; }

    /// <inheritdoc/>
    public override string Describe() => "Locator(" + Inner.Describe() + ")";
}

/// <summary>A locator's whole query: its steps, applied from the document (or a scope element) in order.</summary>
internal sealed class LocatorQuery
{
    /// <summary>The empty query (the document itself).</summary>
    public static readonly LocatorQuery Root = new LocatorQuery(Array.Empty<LocatorStep>());

    private LocatorQuery(IReadOnlyList<LocatorStep> steps)
    {
        Steps = steps;
    }

    /// <summary>The steps.</summary>
    public IReadOnlyList<LocatorStep> Steps { get; }

    /// <summary>A query with one more step.</summary>
    /// <param name="step">The step.</param>
    /// <returns>The query.</returns>
    public LocatorQuery Then(LocatorStep step) => new LocatorQuery(Steps.Append(step).ToArray());

    /// <summary>A query with the other query's steps after these.</summary>
    /// <param name="other">The other query.</param>
    /// <returns>The query.</returns>
    public LocatorQuery Then(LocatorQuery other) => new LocatorQuery(Steps.Concat(other.Steps).ToArray());

    /// <summary>The query in the familiar C# notation, such as <c>GetByRole(AriaRole.Button).First</c>.</summary>
    /// <returns>The text.</returns>
    public string Describe()
    {
        var text = new StringBuilder();
        foreach (var step in Steps)
        {
            if (text.Length > 0)
            {
                text.Append('.');
            }
            text.Append(step.Describe());
        }
        return text.Length == 0 ? "the page" : text.ToString();
    }
}
