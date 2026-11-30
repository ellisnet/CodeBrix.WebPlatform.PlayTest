using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Protocols;

namespace CodeBrix.WebPlatform.PlayTest.Selectors;

/// <summary>
/// One attempt at resolving locators: the page's DOM snapshot and what was asked of the browser so far (CSS
/// results, role candidates, name confirmations, visibility, live state), so each is asked once per attempt.
/// </summary>
internal sealed class QueryContext
{
    private readonly Dictionary<string, IReadOnlyList<DomNode>> css = new Dictionary<string, IReadOnlyList<DomNode>>(StringComparer.Ordinal);
    private readonly Dictionary<string, IReadOnlyList<AccessibleNode>> roles = new Dictionary<string, IReadOnlyList<AccessibleNode>>(StringComparer.Ordinal);
    private readonly Dictionary<string, IReadOnlyCollection<string>> confirmations = new Dictionary<string, IReadOnlyCollection<string>>(StringComparer.Ordinal);
    private readonly Dictionary<DomNode, bool> visible = new Dictionary<DomNode, bool>();
    private readonly Dictionary<DomNode, ElementLiveState> live = new Dictionary<DomNode, ElementLiveState>();

    /// <summary>Creates the context.</summary>
    /// <param name="backend">The back end.</param>
    /// <param name="page">The page.</param>
    /// <param name="snapshot">The page's DOM now.</param>
    /// <param name="cancellationToken">Cancels the attempt.</param>
    public QueryContext(IBrowserBackend backend, BackendPage page, DomSnapshot snapshot, CancellationToken cancellationToken)
    {
        Backend = backend;
        Page = page;
        Snapshot = snapshot;
        Token = cancellationToken;
    }

    /// <summary>The back end.</summary>
    public IBrowserBackend Backend { get; }

    /// <summary>The page.</summary>
    public BackendPage Page { get; }

    /// <summary>The snapshot.</summary>
    public DomSnapshot Snapshot { get; }

    /// <summary>The element texts of the snapshot.</summary>
    public TextCache Texts { get; } = new TextCache();

    /// <summary>Cancels the attempt.</summary>
    public CancellationToken Token { get; }

    /// <summary>The elements matching a CSS selector anywhere in the page (asked once).</summary>
    /// <param name="selector">The selector.</param>
    /// <returns>The elements.</returns>
    public async Task<IReadOnlyList<DomNode>> CssAsync(string selector)
    {
        if (!css.TryGetValue(selector, out var found))
        {
            found = await Backend.QuerySelectorAllAsync(Page, Snapshot, selector, Token).ConfigureAwait(false);
            css[selector] = found;
        }
        return found;
    }

    /// <summary>The browser's role candidates (asked once per role).</summary>
    /// <param name="role">The role, or "*" for every exposed element (Chromium).</param>
    /// <returns>The candidates.</returns>
    public async Task<IReadOnlyList<AccessibleNode>> RoleAsync(string role)
    {
        if (!roles.TryGetValue(role, out var found))
        {
            found = await Backend.FindByRoleAsync(Page, Snapshot, role, Token).ConfigureAwait(false);
            roles[role] = found;
        }
        return found;
    }

    /// <summary>The keys the browser matches by exact name (and role) (asked once per pair).</summary>
    /// <param name="role">The role, or null.</param>
    /// <param name="name">The name.</param>
    /// <returns>The keys.</returns>
    public async Task<IReadOnlyCollection<string>> ConfirmAsync(string role, string name)
    {
        var key = (role ?? "") + "\u0001" + name;
        if (!confirmations.TryGetValue(key, out var found))
        {
            found = await Backend.ConfirmAccessibleNameAsync(Page, Snapshot, role, name, Token).ConfigureAwait(false);
            confirmations[key] = found;
        }
        return found;
    }

    /// <summary>True when the element is visible (asked once).</summary>
    /// <param name="node">The element.</param>
    /// <returns>True when visible.</returns>
    public async Task<bool> IsVisibleAsync(DomNode node)
    {
        if (!visible.TryGetValue(node, out var result))
        {
            result = await ElementChecks.IsVisibleAsync(Backend, new BackendElement(Page, node), Token).ConfigureAwait(false);
            visible[node] = result;
        }
        return result;
    }

    /// <summary>The element's live state (asked once).</summary>
    /// <param name="node">The element.</param>
    /// <returns>The state.</returns>
    public async Task<ElementLiveState> LiveStateAsync(DomNode node)
    {
        if (!live.TryGetValue(node, out var result))
        {
            result = await Backend.GetLiveStateAsync(new BackendElement(Page, node), Token).ConfigureAwait(false);
            live[node] = result;
        }
        return result;
    }
}

/// <summary>Visibility, the way the familiar API decides it: a box with an area and visibility "visible".</summary>
internal static class ElementChecks
{
    /// <summary>
    /// True when the element is visible: it has a non-empty box and its computed visibility is "visible" (opacity
    /// does not count). An element with <c>display: contents</c> is visible when one of its children is.
    /// </summary>
    /// <param name="backend">The back end.</param>
    /// <param name="element">The element.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>True when visible.</returns>
    public static async Task<bool> IsVisibleAsync(IBrowserBackend backend, BackendElement element, CancellationToken cancellationToken)
    {
        if (!element.Node.IsElement)
        {
            return false;
        }
        var box = await backend.GetBoxAsync(element, cancellationToken).ConfigureAwait(false);
        if (box == null)
        {
            var display = await backend.GetComputedStyleAsync(element, new[] { "display" }, cancellationToken).ConfigureAwait(false);
            if (display[0] != "contents")
            {
                return false;
            }
            foreach (var child in element.Node.Children)
            {
                if (child.IsElement && await IsVisibleAsync(backend, new BackendElement(element.Page, child), cancellationToken).ConfigureAwait(false))
                {
                    return true;
                }
            }
            return false;
        }
        if (!box.HasArea)
        {
            return false;
        }
        var visibility = await backend.GetComputedStyleAsync(element, new[] { "visibility" }, cancellationToken).ConfigureAwait(false);
        return visibility[0] == "visible";
    }
}

/// <summary>Evaluates a <see cref="LocatorQuery"/> on one attempt's snapshot: the matched elements in tree order.</summary>
internal static class QueryEvaluator
{
    /// <summary>The elements the query matches from <paramref name="root"/> (the document, or a scope element).</summary>
    /// <param name="context">The attempt.</param>
    /// <param name="query">The query.</param>
    /// <param name="root">The root.</param>
    /// <returns>The elements, in tree order, each once.</returns>
    public static async Task<IReadOnlyList<DomNode>> EvaluateAsync(QueryContext context, LocatorQuery query, DomNode root)
    {
        IReadOnlyList<DomNode> current = new[] { root };
        foreach (var step in query.Steps)
        {
            current = step switch
            {
                CssStep css => Under(current, await context.CssAsync(css.Selector).ConfigureAwait(false)),
                RoleStep role => Under(current, await RoleAsync(context, role).ConfigureAwait(false)),
                TextStep text => Text(context, current, text.Matcher),
                LabelStep label => Sorted(current.SelectMany(r => r.DescendantElements())
                    .Where(e => context.Texts.Labels(context.Snapshot, e).Any(l => label.Matcher.Matches(l)))),
                AttributeStep attribute => Sorted(current.SelectMany(r => r.DescendantElements())
                    .Where(e => attribute.Attributes.Any(a => attribute.Matcher.Matches(e.GetAttribute(a))))),
                HasTextStep hasText => current.Where(e => e.IsElement && hasText.Matcher.Matches(context.Texts.Of(e)) != hasText.Negate).ToList(),
                HasStep has => await HasAsync(context, current, has).ConfigureAwait(false),
                VisibleStep visibleStep => await VisibleAsync(context, current, visibleStep.Visible).ConfigureAwait(false),
                NthStep nth => Nth(current, nth.Index),
                CombineStep combine => await CombineAsync(context, current, combine, root).ConfigureAwait(false),
                ChainStep chain => await ChainAsync(context, current, chain).ConfigureAwait(false),
                _ => throw new InvalidOperationException("Unknown locator step " + step.GetType().Name + "."),
            };
        }
        return current.Where(n => n.IsElement).ToList();
    }

    /// <summary>The ARIA role name of an enum member ("button", "columnheader", "img").</summary>
    /// <param name="role">The role.</param>
    /// <returns>The name.</returns>
    public static string RoleName(AriaRole role) => role.ToString().ToLowerInvariant();

    private static IReadOnlyList<DomNode> Under(IReadOnlyList<DomNode> roots, IEnumerable<DomNode> candidates)
    {
        // Descendants of any root (crossing open shadow roots), never a root itself.
        var result = new List<DomNode>();
        foreach (var candidate in candidates)
        {
            foreach (var root in roots)
            {
                if (!ReferenceEquals(root, candidate) && root.ContainsComposed(candidate))
                {
                    result.Add(candidate);
                    break;
                }
            }
        }
        return Sorted(result);
    }

    private static IReadOnlyList<DomNode> Sorted(IEnumerable<DomNode> nodes) => nodes.Distinct().OrderBy(n => n.Order).ToList();

    private static IReadOnlyList<DomNode> Text(QueryContext context, IReadOnlyList<DomNode> roots, TextMatcher matcher)
    {
        var result = new List<DomNode>();
        foreach (var root in roots)
        {
            if (root.IsElement && context.Texts.Matches(root, matcher) == TextMatch.Self)
            {
                result.Add(root);
            }
            foreach (var element in root.DescendantElements())
            {
                if (context.Texts.Matches(element, matcher) == TextMatch.Self)
                {
                    result.Add(element);
                }
            }
        }
        return Sorted(result);
    }

    private static async Task<IReadOnlyList<DomNode>> HasAsync(QueryContext context, IReadOnlyList<DomNode> current, HasStep has)
    {
        var result = new List<DomNode>();
        foreach (var element in current)
        {
            var inner = await EvaluateAsync(context, has.Inner, element).ConfigureAwait(false);
            if ((inner.Count > 0) != has.Negate)
            {
                result.Add(element);
            }
        }
        return result;
    }

    private static async Task<IReadOnlyList<DomNode>> VisibleAsync(QueryContext context, IReadOnlyList<DomNode> current, bool wanted)
    {
        var result = new List<DomNode>();
        foreach (var element in current)
        {
            if (await context.IsVisibleAsync(element).ConfigureAwait(false) == wanted)
            {
                result.Add(element);
            }
        }
        return result;
    }

    private static IReadOnlyList<DomNode> Nth(IReadOnlyList<DomNode> current, int index)
    {
        int position = index < 0 ? current.Count + index : index;
        return position >= 0 && position < current.Count ? new[] { current[position] } : Array.Empty<DomNode>();
    }

    private static async Task<IReadOnlyList<DomNode>> CombineAsync(QueryContext context, IReadOnlyList<DomNode> current, CombineStep combine, DomNode root)
    {
        var other = await EvaluateAsync(context, combine.Other, root).ConfigureAwait(false);
        return combine.Union ? Sorted(current.Concat(other)) : current.Where(other.Contains).ToList();
    }

    private static async Task<IReadOnlyList<DomNode>> ChainAsync(QueryContext context, IReadOnlyList<DomNode> current, ChainStep chain)
    {
        var result = new List<DomNode>();
        foreach (var element in current)
        {
            result.AddRange(await EvaluateAsync(context, chain.Inner, element).ConfigureAwait(false));
        }
        return Sorted(result);
    }

    private static async Task<IReadOnlyList<DomNode>> RoleAsync(QueryContext context, RoleStep step)
    {
        var capabilities = context.Backend.Capabilities;
        if (step.IncludeHidden)
        {
            capabilities.Require(Capability.LocateByRoleIncludingHidden);
        }
        var candidates = await context.RoleAsync(step.Role).ConfigureAwait(false);
        bool browserNames = candidates.Count == 0 ? capabilities.Supports(Capability.AccessibleNameAndRole) : candidates[0].Name != null;
        if (step.Description != null && !browserNames)
        {
            capabilities.Require(Capability.AccessibleNameAndRole);
        }
        var result = new List<DomNode>();
        foreach (var candidate in candidates)
        {
            var node = context.Snapshot.Find(candidate.Key);
            if (node == null)
            {
                continue;
            }
            bool matches = browserNames
                ? MatchesBrowserNode(candidate, step)
                : await MatchesFromDomAsync(context, node, step, confirmRole: step.Role).ConfigureAwait(false);
            if (matches)
            {
                result.Add(node);
            }
        }
        if (step.IncludeHidden)
        {
            // Hidden elements are not in the browser's tree: their role, name and states come from the DOM.
            var exposed = (await context.RoleAsync("*").ConfigureAwait(false)).Select(n => n.Key).ToHashSet(StringComparer.Ordinal);
            foreach (var element in context.Snapshot.Document.DescendantElements())
            {
                if (exposed.Contains(element.Key) || AriaRules.IsIgnoredForAria(element) || AriaRules.Role(context.Snapshot, element) != step.Role)
                {
                    continue;
                }
                if (await MatchesFromDomAsync(context, element, step, confirmRole: null).ConfigureAwait(false))
                {
                    result.Add(element);
                }
            }
        }
        if (!browserNames && step.Role == "textbox")
        {
            // Firefox's accessibility locator matches no role for a password input; ARIA in HTML gives it textbox.
            // Such an input is found by its name, confirmed by the browser's own name match.
            foreach (var element in context.Snapshot.Document.DescendantElements())
            {
                if (element.TagName == "INPUT" && AriaRules.InputType(element) == "password" && element.GetAttribute("role") == null
                    && await MatchesFromDomAsync(context, element, step, confirmRole: null, nameRequired: true).ConfigureAwait(false))
                {
                    result.Add(element);
                }
            }
        }
        return Sorted(result);
    }

    private static bool MatchesBrowserNode(AccessibleNode node, RoleStep step)
    {
        var properties = node.Properties ?? new Dictionary<string, string>();
        string Property(string name) => properties.TryGetValue(name, out var value) ? value : null;
        if (step.Checked != null && (Property("checked") ?? "false") != (step.Checked.Value ? "true" : "false"))
        {
            return false;
        }
        if (step.Pressed != null && (Property("pressed") ?? "false") != (step.Pressed.Value ? "true" : "false"))
        {
            return false;
        }
        if (step.Selected != null && (Property("selected") == "true") != step.Selected.Value)
        {
            return false;
        }
        if (step.Expanded != null)
        {
            var expanded = Property("expanded");
            if (expanded == null || (expanded == "true") != step.Expanded.Value)
            {
                return false;
            }
        }
        if (step.Level != null)
        {
            int level = int.TryParse(Property("level"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var l) ? l : 0;
            if (level != step.Level.Value)
            {
                return false;
            }
        }
        if (step.Disabled != null && (Property("disabled") == "true") != step.Disabled.Value)
        {
            return false;
        }
        if (step.Name != null && !step.Name.MatchesString(node.Name))
        {
            return false;
        }
        if (step.Description != null && !step.Description.MatchesString(node.Description))
        {
            return false;
        }
        return true;
    }

    private static async Task<bool> MatchesFromDomAsync(QueryContext context, DomNode element, RoleStep step, string confirmRole, bool nameRequired = false)
    {
        var snapshot = context.Snapshot;
        if (step.Checked != null)
        {
            var live = element.TagName == "INPUT" ? await context.LiveStateAsync(element).ConfigureAwait(false) : null;
            if ((AriaRules.Checked(snapshot, element, live, allowMixed: true) ?? "false") != (step.Checked.Value ? "true" : "false"))
            {
                return false;
            }
        }
        if (step.Pressed != null && AriaRules.Pressed(snapshot, element) != (step.Pressed.Value ? "true" : "false"))
        {
            return false;
        }
        if (step.Selected != null)
        {
            bool? optionSelected = null;
            if (element.TagName == "OPTION")
            {
                var select = element.Closest("SELECT");
                if (select != null)
                {
                    var state = await context.LiveStateAsync(select).ConfigureAwait(false);
                    var value = element.GetAttribute("value") ?? TextRules.NormalizeWhiteSpace(context.Texts.Of(element).Full);
                    optionSelected = state.SelectedValues != null && state.SelectedValues.Contains(value);
                }
            }
            if (AriaRules.Selected(snapshot, element, optionSelected) != step.Selected.Value)
            {
                return false;
            }
        }
        if (step.Expanded != null && AriaRules.Expanded(snapshot, element) != step.Expanded.Value)
        {
            return false;
        }
        if (step.Level != null && AriaRules.Level(snapshot, element) != step.Level.Value)
        {
            return false;
        }
        if (step.Disabled != null && AriaRules.Disabled(snapshot, element) != step.Disabled.Value)
        {
            return false;
        }
        if (step.Description != null && !step.Description.MatchesString(AriaRules.AccessibleDescription(snapshot, context.Texts, element)))
        {
            return false;
        }
        if (step.Name == null && !nameRequired)
        {
            return true;
        }
        if (step.Name != null && step.Name.Kind == TextMatchKind.Strict && !step.IncludeHidden)
        {
            // An exact name is the browser's own kind of match: ask it directly, whatever the DOM rules would say.
            var exact = await context.ConfirmAsync(confirmRole, TextRules.NormalizeWhiteSpace(step.Name.Value)).ConfigureAwait(false);
            return exact.Contains(element.Key);
        }
        var name = AriaRules.AccessibleName(snapshot, context.Texts, element);
        if ((step.Name != null && !step.Name.MatchesString(name)) || (nameRequired && name.Length == 0))
        {
            return false;
        }
        if (step.IncludeHidden && confirmRole == null)
        {
            // A hidden element: no browser can confirm it, so the DOM's answer stands.
            return true;
        }
        // The browser confirms the name with its own exact match (Firefox: the two-step name match).
        var confirmed = await context.ConfirmAsync(confirmRole, name).ConfigureAwait(false);
        return confirmed.Contains(element.Key);
    }
}
