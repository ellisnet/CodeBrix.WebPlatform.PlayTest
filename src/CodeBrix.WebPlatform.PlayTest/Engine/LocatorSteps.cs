using System;
using System.Linq;
using System.Text.RegularExpressions;
using CodeBrix.WebPlatform.PlayTest.Selectors;

namespace CodeBrix.WebPlatform.PlayTest.Engine;

// The rules follow packages/isomorphic/locatorUtils.ts of microsoft/playwright at v1.65.1.
/// <summary>
/// Builds locator steps from the familiar options, once for <see cref="IPage"/> and <see cref="ILocator"/>
/// (following the familiar rules: GetByText and GetByLabel
/// match a case-insensitive substring unless Exact; GetByPlaceholder, GetByAltText and GetByTitle the same on their
/// attribute; GetByTestId always exactly; role names a case-insensitive substring unless Exact).
/// </summary>
internal static class LocatorSteps
{
    /// <summary>A CSS step (selector strings are CSS only; a "css=" prefix is accepted).</summary>
    /// <param name="selector">The selector.</param>
    /// <returns>The step.</returns>
    /// <exception cref="PlayTestException">The selector uses another selector engine.</exception>
    public static LocatorStep Css(string selector)
    {
        ArgumentNullException.ThrowIfNull(selector);
        var trimmed = selector.Trim();
        var css = trimmed.StartsWith("css=", StringComparison.Ordinal) ? trimmed.Substring(4) : trimmed;
        if (css.Length == 0)
        {
            throw new PlayTestException("A selector must not be empty.");
        }
        bool otherEngine = css.Contains(">>", StringComparison.Ordinal) || css.StartsWith("//", StringComparison.Ordinal) || css.StartsWith("..", StringComparison.Ordinal)
                           || Regex.IsMatch(css, @"^(xpath|text|id|data-testid|data-test-id|data-test|internal:[a-z-]+|nth|visible|role|_react|_vue)=", RegexOptions.CultureInvariant);
        if (otherEngine)
        {
            throw new PlayTestException("\"" + selector + "\" is not a CSS selector. Selector strings are CSS only in this library; use the GetBy... locators for text, roles, labels and test ids.");
        }
        return new CssStep { Selector = css, Original = selector };
    }

    /// <summary>A role step.</summary>
    public static LocatorStep Role(AriaRole role, string name, Regex nameRegex, bool? exact, string description, Regex descriptionRegex, bool? isChecked,
                                   bool? disabled, bool? expanded, bool? includeHidden, int? level, bool? pressed, bool? selected)
    {
        TextMatcher nameMatcher = nameRegex != null ? TextMatcher.ForRegex(nameRegex) : name != null ? TextMatcher.ForText(name, exact == true) : null;
        TextMatcher descriptionMatcher = descriptionRegex != null ? TextMatcher.ForRegex(descriptionRegex) : description != null ? TextMatcher.ForText(description, exact == true) : null;
        return new RoleStep
        {
            AriaRole = role,
            Role = QueryEvaluator.RoleName(role),
            Name = nameMatcher,
            Description = descriptionMatcher,
            Checked = isChecked,
            Disabled = disabled,
            Expanded = expanded,
            IncludeHidden = includeHidden == true,
            Level = level,
            Pressed = pressed,
            Selected = selected,
        };
    }

    /// <summary>A text step.</summary>
    public static LocatorStep Text(string text, Regex regex, bool? exact)
        => new TextStep { Matcher = regex != null ? TextMatcher.ForRegex(regex) : TextMatcher.ForText(text, exact == true) };

    /// <summary>A label step.</summary>
    public static LocatorStep Label(string text, Regex regex, bool? exact)
        => new LabelStep { Matcher = regex != null ? TextMatcher.ForRegex(regex) : TextMatcher.ForText(text, exact == true) };

    /// <summary>A placeholder, alternative text or title step.</summary>
    public static LocatorStep Attribute(string method, string attribute, string text, Regex regex, bool? exact)
        => new AttributeStep
        {
            Method = method,
            Attributes = new[] { attribute },
            Matcher = regex != null ? AttributeMatcher.ForRegex(regex) : AttributeMatcher.ForText(text, exact == true),
        };

    /// <summary>A test id step (exact for a string).</summary>
    public static LocatorStep TestId(string attribute, string testId, Regex regex)
        => new AttributeStep
        {
            Method = "GetByTestId",
            Attributes = attribute.Split(',').Select(a => a.Trim()).Where(a => a.Length > 0).ToArray(),
            Matcher = regex != null ? AttributeMatcher.ForRegex(regex) : AttributeMatcher.ForText(testId, exact: true),
        };

    /// <summary>The filter steps of the familiar filter options, in their order: has text, has not text, has, has not, visible.</summary>
    public static LocatorQuery Filters(LocatorQuery query, PageImpl page, string hasText, Regex hasTextRegex, string hasNotText, Regex hasNotTextRegex,
                                       ILocator has, ILocator hasNot, bool? visible)
    {
        if (hasTextRegex != null || hasText != null)
        {
            query = query.Then(new HasTextStep { Matcher = hasTextRegex != null ? TextMatcher.ForRegex(hasTextRegex) : TextMatcher.ForText(hasText, exact: false) });
        }
        if (hasNotTextRegex != null || hasNotText != null)
        {
            query = query.Then(new HasTextStep { Matcher = hasNotTextRegex != null ? TextMatcher.ForRegex(hasNotTextRegex) : TextMatcher.ForText(hasNotText, exact: false), Negate = true });
        }
        if (has != null)
        {
            query = query.Then(new HasStep { Inner = Inner(page, has, "Has") });
        }
        if (hasNot != null)
        {
            query = query.Then(new HasStep { Inner = Inner(page, hasNot, "HasNot"), Negate = true });
        }
        if (visible != null)
        {
            query = query.Then(new VisibleStep { Visible = visible.Value });
        }
        return query;
    }

    /// <summary>The query of another locator of the same page.</summary>
    /// <param name="page">The page the locator must belong to.</param>
    /// <param name="locator">The locator.</param>
    /// <param name="purpose">What it is used for, for the message.</param>
    /// <returns>The query.</returns>
    public static LocatorQuery Inner(PageImpl page, ILocator locator, string purpose)
    {
        if (locator is not LocatorImpl other)
        {
            throw new ArgumentException("The " + purpose + " locator must be a locator of this library.", nameof(locator));
        }
        if (!ReferenceEquals(other.PageImpl, page))
        {
            throw new PlayTestException("The " + purpose + " locator must belong to the same page.");
        }
        return other.Query;
    }
}
