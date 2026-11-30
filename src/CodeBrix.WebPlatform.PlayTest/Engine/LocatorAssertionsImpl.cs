using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Protocols;
using CodeBrix.WebPlatform.PlayTest.Selectors;

namespace CodeBrix.WebPlatform.PlayTest.Engine;

/// <summary>
/// <see cref="ILocatorAssertions"/>: each assertion is one check, retried by <see cref="Expectation"/> until it holds
/// or the time limit runs out. The checks follow the familiar expect rules (packages/injected/src/injectedScript.ts
/// expect at v1.65.1): texts normalised, "to contain" lists as ordered subsequences, list forms one entry per element.
/// </summary>
internal sealed class LocatorAssertionsImpl : ILocatorAssertions
{
    private readonly LocatorImpl locator;
    private readonly bool isNot;
    private readonly string message;

    /// <summary>Creates the assertions.</summary>
    /// <param name="locator">The locator.</param>
    /// <param name="isNot">True for the Not form.</param>
    /// <param name="message">The author's message, or null.</param>
    public LocatorAssertionsImpl(LocatorImpl locator, bool isNot, string message)
    {
        this.locator = locator;
        this.isNot = isNot;
        this.message = message;
    }

    /// <inheritdoc/>
    public ILocatorAssertions Not => new LocatorAssertionsImpl(locator, !isNot, message);

    private IBrowserBackend Backend => locator.PageImpl.Backend;

    // ------------------------------------------------------------------ presence and visibility

    /// <inheritdoc/>
    public Task ToBeAttachedAsync(LocatorAssertionsToBeAttachedOptions options = default)
    {
        bool attached = options?.Attached ?? true;
        return Run("ToBeAttachedAsync", attached ? "to be attached" : "to be detached", null, options?.Timeout, async token =>
        {
            var node = locator.Single(await locator.ResolveAsync(token).ConfigureAwait(false));
            return new ExpectCheck((node != null) == attached, node != null ? "attached" : "detached");
        });
    }

    /// <inheritdoc/>
    public Task ToBeVisibleAsync(LocatorAssertionsToBeVisibleOptions options = default)
    {
        bool visible = options?.Visible ?? true;
        return Run("ToBeVisibleAsync", visible ? "to be visible" : "to be hidden", null, options?.Timeout, async token =>
        {
            bool seen = await IsVisibleAsync(token).ConfigureAwait(false);
            return new ExpectCheck(seen == visible, seen ? "visible" : "hidden");
        });
    }

    /// <inheritdoc/>
    public Task ToBeHiddenAsync(LocatorAssertionsToBeHiddenOptions options = default)
        => Run("ToBeHiddenAsync", "to be hidden", null, options?.Timeout, async token =>
        {
            bool seen = await IsVisibleAsync(token).ConfigureAwait(false);
            return new ExpectCheck(!seen, seen ? "visible" : "hidden");
        });

    /// <inheritdoc/>
    public Task ToBeInViewportAsync(LocatorAssertionsToBeInViewportOptions options = default)
    {
        double wanted = options?.Ratio ?? 0;
        return Run("ToBeInViewportAsync", "to be in the viewport", wanted > 0 ? "with a ratio of at least " + wanted.ToString(CultureInfo.InvariantCulture) : null, options?.Timeout, async token =>
        {
            var resolution = await locator.ResolveAsync(token).ConfigureAwait(false);
            var node = locator.Single(resolution);
            if (node == null)
            {
                // Not in the viewport, so Not passes; the positive form waits.
                return new ExpectCheck(false, "no element");
            }
            var element = locator.Element(node);
            var box = await Backend.GetBoxAsync(element, token).ConfigureAwait(false);
            double ratio = await Actionability.ClippedRatioAsync(Backend, locator.PageImpl, element, box, token).ConfigureAwait(false);
            return new ExpectCheck(ratio > 0 && ratio > wanted - 1e-9, "ratio " + ratio.ToString("0.###", CultureInfo.InvariantCulture));
        });
    }

    // ------------------------------------------------------------------ states

    /// <inheritdoc/>
    public Task ToBeCheckedAsync(LocatorAssertionsToBeCheckedOptions options = default)
    {
        bool indeterminate = options?.Indeterminate ?? false;
        string wanted = indeterminate ? "mixed" : (options?.Checked ?? true) ? "true" : "false";
        string words = indeterminate ? "to be indeterminate" : wanted == "true" ? "to be checked" : "to be unchecked";
        return Single("ToBeCheckedAsync", words, null, options?.Timeout, async (resolution, node, token) =>
        {
            var state = await locator.CheckedStateAsync(resolution, node, allowMixed: true, token).ConfigureAwait(false);
            return new ExpectCheck(state == wanted, state == "mixed" ? "indeterminate" : state == "true" ? "checked" : "unchecked");
        });
    }

    /// <inheritdoc/>
    public Task ToBeDisabledAsync(LocatorAssertionsToBeDisabledOptions options = default)
        => Single("ToBeDisabledAsync", "to be disabled", null, options?.Timeout, (resolution, node, token) =>
        {
            bool disabled = AriaRules.Disabled(resolution.Snapshot, LocatorImpl.Retarget(resolution.Snapshot, node));
            return Task.FromResult(new ExpectCheck(disabled, disabled ? "disabled" : "enabled"));
        });

    /// <inheritdoc/>
    public Task ToBeEnabledAsync(LocatorAssertionsToBeEnabledOptions options = default)
    {
        bool enabled = options?.Enabled ?? true;
        return Single("ToBeEnabledAsync", enabled ? "to be enabled" : "to be disabled", null, options?.Timeout, (resolution, node, token) =>
        {
            bool disabled = AriaRules.Disabled(resolution.Snapshot, LocatorImpl.Retarget(resolution.Snapshot, node));
            return Task.FromResult(new ExpectCheck(!disabled == enabled, disabled ? "disabled" : "enabled"));
        });
    }

    /// <inheritdoc/>
    public Task ToBeEditableAsync(LocatorAssertionsToBeEditableOptions options = default)
    {
        bool editable = options?.Editable ?? true;
        return Single("ToBeEditableAsync", editable ? "to be editable" : "to be read-only", null, options?.Timeout, (resolution, node, token) =>
        {
            bool seen = LocatorImpl.IsEditable(resolution.Snapshot, LocatorImpl.Retarget(resolution.Snapshot, node));
            return Task.FromResult(new ExpectCheck(seen == editable, seen ? "editable" : "read-only"));
        });
    }

    /// <inheritdoc/>
    public Task ToBeEmptyAsync(LocatorAssertionsToBeEmptyOptions options = default)
        => Single("ToBeEmptyAsync", "to be empty", null, options?.Timeout, async (resolution, node, token) =>
        {
            string content;
            if (node.TagName is "INPUT" or "TEXTAREA")
            {
                content = (await Backend.GetLiveStateAsync(locator.Element(node), token).ConfigureAwait(false)).Value ?? "";
            }
            else
            {
                content = LocatorImpl.TextContent(node).Trim();
            }
            return new ExpectCheck(content.Length == 0, content);
        });

    /// <inheritdoc/>
    public Task ToBeFocusedAsync(LocatorAssertionsToBeFocusedOptions options = default)
        => Single("ToBeFocusedAsync", "to be focused", null, options?.Timeout, async (resolution, node, token) =>
        {
            bool focused = await Backend.IsFocusedAsync(locator.Element(node), token).ConfigureAwait(false);
            return new ExpectCheck(focused, focused ? "focused" : "not focused");
        });

    // ------------------------------------------------------------------ texts

    /// <inheritdoc/>
    public Task ToHaveTextAsync(string expected, LocatorAssertionsToHaveTextOptions options = default)
        => Text("ToHaveTextAsync", "to have text", ExpectedText.Of(expected, normalize: true, ignoreCase: options?.IgnoreCase == true), options?.UseInnerText == true, options?.Timeout);

    /// <inheritdoc/>
    public Task ToHaveTextAsync(Regex expected, LocatorAssertionsToHaveTextOptions options = default)
        => Text("ToHaveTextAsync", "to have text", ExpectedText.Of(expected, normalize: true, ignoreCase: options?.IgnoreCase == true), options?.UseInnerText == true, options?.Timeout);

    /// <inheritdoc/>
    public Task ToHaveTextAsync(IEnumerable<string> expected, LocatorAssertionsToHaveTextOptions options = default)
        => Texts("ToHaveTextAsync", "to have texts", Of(expected, e => ExpectedText.Of(e, normalize: true, ignoreCase: options?.IgnoreCase == true)), false, options?.UseInnerText == true, options?.Timeout);

    /// <inheritdoc/>
    public Task ToHaveTextAsync(IEnumerable<Regex> expected, LocatorAssertionsToHaveTextOptions options = default)
        => Texts("ToHaveTextAsync", "to have texts", Of(expected, e => ExpectedText.Of(e, normalize: true, ignoreCase: options?.IgnoreCase == true)), false, options?.UseInnerText == true, options?.Timeout);

    /// <inheritdoc/>
    public Task ToContainTextAsync(string expected, LocatorAssertionsToContainTextOptions options = default)
        => Text("ToContainTextAsync", "to contain text", ExpectedText.Of(expected, substring: true, normalize: true, ignoreCase: options?.IgnoreCase == true), options?.UseInnerText == true, options?.Timeout);

    /// <inheritdoc/>
    public Task ToContainTextAsync(Regex expected, LocatorAssertionsToContainTextOptions options = default)
        => Text("ToContainTextAsync", "to contain text", ExpectedText.Of(expected, normalize: true, ignoreCase: options?.IgnoreCase == true), options?.UseInnerText == true, options?.Timeout);

    /// <inheritdoc/>
    public Task ToContainTextAsync(IEnumerable<string> expected, LocatorAssertionsToContainTextOptions options = default)
        => Texts("ToContainTextAsync", "to contain texts", Of(expected, e => ExpectedText.Of(e, substring: true, normalize: true, ignoreCase: options?.IgnoreCase == true)), true, options?.UseInnerText == true, options?.Timeout);

    /// <inheritdoc/>
    public Task ToContainTextAsync(IEnumerable<Regex> expected, LocatorAssertionsToContainTextOptions options = default)
        => Texts("ToContainTextAsync", "to contain texts", Of(expected, e => ExpectedText.Of(e, normalize: true, ignoreCase: options?.IgnoreCase == true)), true, options?.UseInnerText == true, options?.Timeout);

    // ------------------------------------------------------------------ attributes, classes, values

    /// <inheritdoc/>
    public Task ToHaveAttributeAsync(string name, string value, LocatorAssertionsToHaveAttributeOptions options = default)
        => Attribute(name, ExpectedText.Of(value, ignoreCase: options?.IgnoreCase == true), options?.Timeout);

    /// <inheritdoc/>
    public Task ToHaveAttributeAsync(string name, Regex value, LocatorAssertionsToHaveAttributeOptions options = default)
        => Attribute(name, ExpectedText.Of(value, ignoreCase: options?.IgnoreCase == true), options?.Timeout);

    /// <inheritdoc/>
    public Task ToHaveIdAsync(string id, LocatorAssertionsToHaveIdOptions options = default) => Value("ToHaveIdAsync", "to have id", ExpectedText.Of(id), options?.Timeout, (r, n, t) => Task.FromResult(n.GetAttribute("id") ?? ""));

    /// <inheritdoc/>
    public Task ToHaveIdAsync(Regex id, LocatorAssertionsToHaveIdOptions options = default) => Value("ToHaveIdAsync", "to have id", ExpectedText.Of(id), options?.Timeout, (r, n, t) => Task.FromResult(n.GetAttribute("id") ?? ""));

    /// <inheritdoc/>
    public Task ToHaveClassAsync(string expected, LocatorAssertionsToHaveClassOptions options = default)
        => Value("ToHaveClassAsync", "to have class", ExpectedText.Of(expected), options?.Timeout, (r, n, t) => Task.FromResult(n.GetAttribute("class") ?? ""));

    /// <inheritdoc/>
    public Task ToHaveClassAsync(Regex expected, LocatorAssertionsToHaveClassOptions options = default)
        => Value("ToHaveClassAsync", "to have class", ExpectedText.Of(expected), options?.Timeout, (r, n, t) => Task.FromResult(n.GetAttribute("class") ?? ""));

    /// <inheritdoc/>
    public Task ToHaveClassAsync(IEnumerable<string> expected, LocatorAssertionsToHaveClassOptions options = default)
        => Each("ToHaveClassAsync", "to have classes", Of(expected, e => ExpectedText.Of(e)), options?.Timeout, n => n.GetAttribute("class") ?? "");

    /// <inheritdoc/>
    public Task ToHaveClassAsync(IEnumerable<Regex> expected, LocatorAssertionsToHaveClassOptions options = default)
        => Each("ToHaveClassAsync", "to have classes", Of(expected, e => ExpectedText.Of(e)), options?.Timeout, n => n.GetAttribute("class") ?? "");

    /// <inheritdoc/>
    public Task ToContainClassAsync(string expected, LocatorAssertionsToContainClassOptions options = default)
    {
        ArgumentNullException.ThrowIfNull(expected);
        return Single("ToContainClassAsync", "to contain classes", Expectation.Quote(expected), options?.Timeout, (resolution, node, token) =>
        {
            var classes = node.GetAttribute("class") ?? "";
            return Task.FromResult(new ExpectCheck(ContainsClasses(classes, expected), classes));
        });
    }

    /// <inheritdoc/>
    public Task ToContainClassAsync(IEnumerable<string> expected, LocatorAssertionsToContainClassOptions options = default)
    {
        var wanted = (expected ?? throw new ArgumentNullException(nameof(expected))).ToList();
        return Run("ToContainClassAsync", "to contain classes", Expectation.List(wanted), options?.Timeout, async token =>
        {
            var resolution = await locator.ResolveAsync(token).ConfigureAwait(false);
            var classes = resolution.Nodes.Select(n => n.GetAttribute("class") ?? "").ToList();
            bool matches = classes.Count == wanted.Count && classes.Zip(wanted).All(p => ContainsClasses(p.First, p.Second));
            return new ExpectCheck(matches, Expectation.List(classes));
        });
    }

    /// <inheritdoc/>
    public Task ToHaveCountAsync(int count, LocatorAssertionsToHaveCountOptions options = default)
        => Run("ToHaveCountAsync", "to have count", count.ToString(CultureInfo.InvariantCulture), options?.Timeout, async token =>
        {
            int seen = (await locator.ResolveAsync(token).ConfigureAwait(false)).Nodes.Count;
            return new ExpectCheck(seen == count, seen.ToString(CultureInfo.InvariantCulture));
        });

    /// <inheritdoc/>
    public Task ToHaveCSSAsync(string name, string value, LocatorAssertionsToHaveCSSOptions options = default)
        => Css(name, ExpectedText.Of(value), options);

    /// <inheritdoc/>
    public Task ToHaveCSSAsync(string name, Regex value, LocatorAssertionsToHaveCSSOptions options = default)
        => Css(name, ExpectedText.Of(value), options);

    /// <inheritdoc/>
    public Task ToHaveJSPropertyAsync(string name, object value, LocatorAssertionsToHaveJSPropertyOptions options = default)
    {
        ArgumentNullException.ThrowIfNull(name);
        var expected = Evaluation.SerializeArgument(value);
        var expectedText = expected?.GetRawText() ?? "null";
        return Single("ToHaveJSPropertyAsync", "to have JavaScript property " + Expectation.Quote(name), expectedText, options?.Timeout, async (resolution, node, token) =>
        {
            var seen = await Backend.GetPropertyAsync(locator.Element(node), name, token).ConfigureAwait(false);
            var seenText = seen?.GetRawText() ?? "null";
            return new ExpectCheck(JsonEquals(seen, expected), seenText);
        });
    }

    /// <inheritdoc/>
    public Task ToHaveValueAsync(string value, LocatorAssertionsToHaveValueOptions options = default)
        => Value("ToHaveValueAsync", "to have value", ExpectedText.Of(value), options?.Timeout, (r, n, t) => locator.InputValueAsync(r.Snapshot, n, t));

    /// <inheritdoc/>
    public Task ToHaveValueAsync(Regex value, LocatorAssertionsToHaveValueOptions options = default)
        => Value("ToHaveValueAsync", "to have value", ExpectedText.Of(value), options?.Timeout, (r, n, t) => locator.InputValueAsync(r.Snapshot, n, t));

    /// <inheritdoc/>
    public Task ToHaveValuesAsync(IEnumerable<string> values, LocatorAssertionsToHaveValuesOptions options = default)
        => Values(Of(values, v => ExpectedText.Of(v)), options?.Timeout);

    /// <inheritdoc/>
    public Task ToHaveValuesAsync(IEnumerable<Regex> values, LocatorAssertionsToHaveValuesOptions options = default)
        => Values(Of(values, v => ExpectedText.Of(v)), options?.Timeout);

    // ------------------------------------------------------------------ accessibility

    /// <inheritdoc/>
    public Task ToHaveAccessibleNameAsync(string name, LocatorAssertionsToHaveAccessibleNameOptions options = default)
        => AccessibleName(ExpectedText.Of(name, normalize: true, ignoreCase: options?.IgnoreCase == true), options?.Timeout);

    /// <inheritdoc/>
    public Task ToHaveAccessibleNameAsync(Regex name, LocatorAssertionsToHaveAccessibleNameOptions options = default)
        => AccessibleName(ExpectedText.Of(name, normalize: true, ignoreCase: options?.IgnoreCase == true), options?.Timeout);

    /// <inheritdoc/>
    public Task ToHaveAccessibleDescriptionAsync(string description, LocatorAssertionsToHaveAccessibleDescriptionOptions options = default)
        => AccessibleDescription(ExpectedText.Of(description, normalize: true, ignoreCase: options?.IgnoreCase == true), options?.Timeout);

    /// <inheritdoc/>
    public Task ToHaveAccessibleDescriptionAsync(Regex description, LocatorAssertionsToHaveAccessibleDescriptionOptions options = default)
        => AccessibleDescription(ExpectedText.Of(description, normalize: true, ignoreCase: options?.IgnoreCase == true), options?.Timeout);

    /// <inheritdoc/>
    public Task ToHaveAccessibleErrorMessageAsync(string errorMessage, LocatorAssertionsToHaveAccessibleErrorMessageOptions options = default)
        => ErrorMessage(ExpectedText.Of(errorMessage, normalize: true, ignoreCase: options?.IgnoreCase == true), options?.Timeout);

    /// <inheritdoc/>
    public Task ToHaveAccessibleErrorMessageAsync(Regex errorMessage, LocatorAssertionsToHaveAccessibleErrorMessageOptions options = default)
        => ErrorMessage(ExpectedText.Of(errorMessage, normalize: true, ignoreCase: options?.IgnoreCase == true), options?.Timeout);

    /// <inheritdoc/>
    public Task ToHaveRoleAsync(AriaRole role, LocatorAssertionsToHaveRoleOptions options = default)
    {
        var roleName = QueryEvaluator.RoleName(role);
        return Single("ToHaveRoleAsync", "to have role", Expectation.Quote(roleName), options?.Timeout, async (resolution, node, token) =>
        {
            if (Backend.Capabilities.Supports(Capability.AccessibleNameAndRole))
            {
                var info = await Backend.GetAccessibleNodeAsync(locator.Element(node), token).ConfigureAwait(false);
                return new ExpectCheck(info.Role == roleName, info.Role ?? "(hidden from the accessibility tree)");
            }
            // The browser cannot report the role, but it can say whether the element has the one asked for.
            var candidates = await resolution.Context.RoleAsync(roleName).ConfigureAwait(false);
            bool has = candidates.Any(c => c.Key == node.Key);
            return new ExpectCheck(has, has ? roleName : "another role (Firefox cannot report which)");
        });
    }

    // ------------------------------------------------------------------ the shared shapes

    private Task Run(string title, string expectation, string expected, float? timeout, Func<CancellationToken, Task<ExpectCheck>> check)
        => Expectation.RunAsync(locator.PageImpl, title, "Locator", locator.Display, expectation, expected, isNot, message, timeout, check);

    private Task Single(string title, string expectation, string expected, float? timeout, Func<LocatorImpl.Resolution, DomNode, CancellationToken, Task<ExpectCheck>> check)
        => Run(title, expectation, expected, timeout, async token =>
        {
            var resolution = await locator.ResolveAsync(token).ConfigureAwait(false);
            var node = locator.Single(resolution);
            return node == null ? ExpectCheck.Missing : await check(resolution, node, token).ConfigureAwait(false);
        });

    private Task Value(string title, string expectation, ExpectedText expected, float? timeout, Func<LocatorImpl.Resolution, DomNode, CancellationToken, Task<string>> read)
        => Single(title, expectation, expected.Describe(), timeout, async (resolution, node, token) =>
        {
            var value = await read(resolution, node, token).ConfigureAwait(false);
            return new ExpectCheck(expected.Matches(value), value);
        });

    private Task Text(string title, string expectation, ExpectedText expected, bool useInnerText, float? timeout)
        => Value(title, expectation, expected, timeout, (resolution, node, token) => TextOf(resolution, node, useInnerText, token));

    private Task Texts(string title, string expectation, IReadOnlyList<ExpectedText> expected, bool subsequence, bool useInnerText, float? timeout)
        => Run(title, expectation, "[" + string.Join(", ", expected.Select(e => e.Describe())) + "]", timeout, async token =>
        {
            var resolution = await locator.ResolveAsync(token).ConfigureAwait(false);
            var texts = new List<string>();
            foreach (var node in resolution.Nodes)
            {
                texts.Add(await TextOf(resolution, node, useInnerText, token).ConfigureAwait(false));
            }
            bool matches;
            if (subsequence)
            {
                // Each expected text matches a later element than the one before (an ordered subsequence).
                int next = 0;
                foreach (var text in texts)
                {
                    if (next < expected.Count && expected[next].Matches(text))
                    {
                        next++;
                    }
                }
                matches = next == expected.Count;
            }
            else
            {
                matches = texts.Count == expected.Count && texts.Zip(expected).All(p => p.Second.Matches(p.First));
            }
            return new ExpectCheck(matches, Expectation.List(texts));
        });

    private Task Each(string title, string expectation, IReadOnlyList<ExpectedText> expected, float? timeout, Func<DomNode, string> read)
        => Run(title, expectation, "[" + string.Join(", ", expected.Select(e => e.Describe())) + "]", timeout, async token =>
        {
            var resolution = await locator.ResolveAsync(token).ConfigureAwait(false);
            var values = resolution.Nodes.Select(read).ToList();
            bool matches = values.Count == expected.Count && values.Zip(expected).All(p => p.Second.Matches(p.First));
            return new ExpectCheck(matches, Expectation.List(values));
        });

    private Task Attribute(string name, ExpectedText expected, float? timeout)
    {
        ArgumentNullException.ThrowIfNull(name);
        return Single("ToHaveAttributeAsync", "to have attribute " + Expectation.Quote(name), expected.Describe(), timeout, (resolution, node, token) =>
        {
            var value = node.GetAttribute(name);
            return Task.FromResult(new ExpectCheck(value != null && expected.Matches(value), value ?? "(no such attribute)"));
        });
    }

    private Task Css(string name, ExpectedText expected, LocatorAssertionsToHaveCSSOptions options)
    {
        ArgumentNullException.ThrowIfNull(name);
        return Single("ToHaveCSSAsync", "to have CSS property " + Expectation.Quote(name), expected.Describe(), options?.Timeout, async (resolution, node, token) =>
        {
            var values = await Backend.GetComputedStyleAsync(locator.Element(node), new[] { name }, token, options?.Pseudo == null ? null : PseudoName(options.Pseudo.Value)).ConfigureAwait(false);
            return new ExpectCheck(expected.Matches(values[0]), values[0]);
        });
    }

    private Task Values(IReadOnlyList<ExpectedText> expected, float? timeout)
        => Single("ToHaveValuesAsync", "to have values", "[" + string.Join(", ", expected.Select(e => e.Describe())) + "]", timeout, async (resolution, node, token) =>
        {
            var select = LocatorImpl.Retarget(resolution.Snapshot, node);
            if (select.TagName != "SELECT" || !select.HasAttribute("multiple"))
            {
                throw new PlayTestException("Not a select element with a multiple attribute: " + select.Describe());
            }
            var state = await Backend.GetLiveStateAsync(locator.Element(select), token).ConfigureAwait(false);
            var values = state.SelectedValues ?? Array.Empty<string>();
            bool matches = values.Count == expected.Count && values.Zip(expected).All(p => p.Second.Matches(p.First));
            return new ExpectCheck(matches, Expectation.List(values));
        });

    private Task AccessibleName(ExpectedText expected, float? timeout)
        => Single("ToHaveAccessibleNameAsync", "to have accessible name", expected.Describe(), timeout, async (resolution, node, token) =>
        {
            if (Backend.Capabilities.Supports(Capability.AccessibleNameAndRole))
            {
                var info = await Backend.GetAccessibleNodeAsync(locator.Element(node), token).ConfigureAwait(false);
                return new ExpectCheck(expected.Matches(info.Name ?? ""), info.Name ?? "");
            }
            // The browser cannot report the name, but it can confirm an exact one.
            if (expected.Pattern != null || expected.IgnoreCase)
            {
                Backend.Capabilities.Require(Capability.AccessibleNameAndRole);
            }
            var name = TextRules.NormalizeWhiteSpace(expected.Text);
            var confirmed = await resolution.Context.ConfirmAsync(null, name).ConfigureAwait(false);
            bool has = confirmed.Contains(node.Key);
            return new ExpectCheck(has, has ? name : "another name (Firefox cannot report which)");
        });

    private Task AccessibleDescription(ExpectedText expected, float? timeout)
        => Single("ToHaveAccessibleDescriptionAsync", "to have accessible description", expected.Describe(), timeout, async (resolution, node, token) =>
        {
            Backend.Capabilities.Require(Capability.AccessibleNameAndRole);
            var info = await Backend.GetAccessibleNodeAsync(locator.Element(node), token).ConfigureAwait(false);
            return new ExpectCheck(expected.Matches(info.Description ?? ""), info.Description ?? "");
        });

    private Task ErrorMessage(ExpectedText expected, float? timeout)
        => Single("ToHaveAccessibleErrorMessageAsync", "to have accessible error message", expected.Describe(), timeout, (resolution, node, token) =>
        {
            var text = AriaRules.AccessibleErrorMessage(resolution.Snapshot, resolution.Context.Texts, node);
            return Task.FromResult(new ExpectCheck(expected.Matches(text), text));
        });

    private async Task<bool> IsVisibleAsync(CancellationToken token)
    {
        var resolution = await locator.ResolveAsync(token).ConfigureAwait(false);
        var node = locator.Single(resolution);
        return node != null && await resolution.Context.IsVisibleAsync(node).ConfigureAwait(false);
    }

    private async Task<string> TextOf(LocatorImpl.Resolution resolution, DomNode node, bool useInnerText, CancellationToken token)
        => useInnerText ? await Backend.GetInnerTextAsync(locator.Element(node), token).ConfigureAwait(false) : resolution.Context.Texts.Of(node).Full;

    private static IReadOnlyList<ExpectedText> Of<T>(IEnumerable<T> values, Func<T, ExpectedText> make)
        => (values ?? throw new ArgumentNullException(nameof(values))).Select(make).ToList();

    private static bool ContainsClasses(string classes, string expected)
    {
        var present = classes.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
        return expected.Split((char[])null, StringSplitOptions.RemoveEmptyEntries).All(c => present.Contains(c, StringComparer.Ordinal));
    }

    private static string PseudoName(PseudoElement pseudo) => "::" + pseudo.ToString().ToLowerInvariant();

    private static bool JsonEquals(JsonElement? left, JsonElement? right)
    {
        if (left == null || right == null)
        {
            return left == null && right == null || (left?.ValueKind == JsonValueKind.Null && right == null) || (right?.ValueKind == JsonValueKind.Null && left == null);
        }
        var a = left.Value;
        var b = right.Value;
        if (a.ValueKind != b.ValueKind)
        {
            bool bothBool = (a.ValueKind is JsonValueKind.True or JsonValueKind.False) && (b.ValueKind is JsonValueKind.True or JsonValueKind.False);
            return bothBool && a.GetBoolean() == b.GetBoolean();
        }
        switch (a.ValueKind)
        {
            case JsonValueKind.Number:
                return a.GetDouble() == b.GetDouble();
            case JsonValueKind.String:
                return a.GetString() == b.GetString();
            case JsonValueKind.Array:
                return a.GetArrayLength() == b.GetArrayLength() && a.EnumerateArray().Zip(b.EnumerateArray()).All(p => JsonEquals(p.First, p.Second));
            case JsonValueKind.Object:
                var left2 = a.EnumerateObject().ToDictionary(p => p.Name, p => p.Value);
                var right2 = b.EnumerateObject().ToDictionary(p => p.Name, p => p.Value);
                return left2.Count == right2.Count && left2.All(p => right2.TryGetValue(p.Key, out var other) && JsonEquals(p.Value, other));
            default:
                return true;
        }
    }
}
