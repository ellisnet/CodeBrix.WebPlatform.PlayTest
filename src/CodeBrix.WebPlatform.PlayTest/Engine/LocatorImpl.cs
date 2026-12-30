using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Protocols;
using CodeBrix.WebPlatform.PlayTest.Selectors;

namespace CodeBrix.WebPlatform.PlayTest.Engine;

/// <summary>
/// <see cref="ILocator"/>: a lazy query, resolved again on every use against the page's DOM at that moment (no
/// element is held between uses). Strict: an operation on one element fails AT ONCE when the query matches
/// several. This part holds composition, resolution and the reads; the actions are in LocatorImpl.Actions.cs.
/// </summary>
internal sealed partial class LocatorImpl : ILocator
{
    private readonly string description;

    /// <summary>Creates a locator.</summary>
    /// <param name="page">The page.</param>
    /// <param name="query">The query.</param>
    /// <param name="description">The author's description, or null.</param>
    /// <param name="strict">False for the page's non-strict selector shortcuts (the first match is used).</param>
    public LocatorImpl(PageImpl page, LocatorQuery query, string description = null, bool strict = true)
    {
        PageImpl = page;
        Query = query;
        this.description = description;
        Strict = strict;
    }

    /// <summary>The page.</summary>
    internal PageImpl PageImpl { get; }

    /// <summary>The query.</summary>
    internal LocatorQuery Query { get; }

    /// <summary>False when the first of several matches is used instead of failing.</summary>
    internal bool Strict { get; }

    /// <summary>The locator as messages show it: its description, else its query.</summary>
    internal string Display => description ?? Query.Describe();

    private IBrowserBackend Backend => PageImpl.Backend;

    /// <inheritdoc/>
    public IPage Page => PageImpl;

    /// <inheritdoc/>
    public string Description => description;

    /// <inheritdoc/>
    public ILocator First => With(new NthStep { Index = 0 });

    /// <inheritdoc/>
    public ILocator Last => With(new NthStep { Index = -1 });

    /// <inheritdoc/>
    public ILocator Visible => With(new VisibleStep { Visible = true });

    /// <inheritdoc/>
    public override string ToString() => Display;

    // ------------------------------------------------------------------ composition

    /// <inheritdoc/>
    public ILocator Nth(int index) => With(new NthStep { Index = index });

    /// <inheritdoc/>
    public ILocator Describe(string description) => new LocatorImpl(PageImpl, Query, description, Strict);

    /// <inheritdoc/>
    public ILocator And(ILocator locator) => With(new CombineStep { Other = LocatorSteps.Inner(PageImpl, locator, "And"), Union = false });

    /// <inheritdoc/>
    public ILocator Or(ILocator locator) => With(new CombineStep { Other = LocatorSteps.Inner(PageImpl, locator, "Or"), Union = true });

    /// <inheritdoc/>
    public ILocator Within(ILocator locator)
        => new LocatorImpl(PageImpl, LocatorSteps.Inner(PageImpl, locator, "Within").Then(new ChainStep { Inner = Query }), null, Strict);

    /// <inheritdoc/>
    public ILocator Filter(LocatorFilterOptions options = default)
        => options == null ? this : new LocatorImpl(PageImpl, LocatorSteps.Filters(Query, PageImpl, options.HasText ?? options.HasTextString, options.HasTextRegex,
            options.HasNotText ?? options.HasNotTextString, options.HasNotTextRegex, options.Has, options.HasNot, options.Visible), null, Strict);

    /// <inheritdoc/>
    public ILocator Locator(string selectorOrLocator, LocatorLocatorOptions options = default)
        => WithOptions(Query.Then(LocatorSteps.Css(selectorOrLocator)), options);

    /// <inheritdoc/>
    public ILocator Locator(ILocator selectorOrLocator, LocatorLocatorOptions options = default)
        => WithOptions(Query.Then(new ChainStep { Inner = LocatorSteps.Inner(PageImpl, selectorOrLocator, "inner") }), options);

    /// <inheritdoc/>
    public ILocator GetByRole(AriaRole role, LocatorGetByRoleOptions options = default)
        => With(LocatorSteps.Role(role, options?.Name ?? options?.NameString, options?.NameRegex, options?.Exact, options?.Description ?? options?.DescriptionString,
            options?.DescriptionRegex, options?.Checked, options?.Disabled, options?.Expanded, options?.IncludeHidden, options?.Level, options?.Pressed, options?.Selected));

    /// <inheritdoc/>
    public ILocator GetByText(string text, LocatorGetByTextOptions options = default) => With(LocatorSteps.Text(text, null, options?.Exact));

    /// <inheritdoc/>
    public ILocator GetByText(Regex text, LocatorGetByTextOptions options = default) => With(LocatorSteps.Text(null, text, null));

    /// <inheritdoc/>
    public ILocator GetByLabel(string text, LocatorGetByLabelOptions options = default) => With(LocatorSteps.Label(text, null, options?.Exact));

    /// <inheritdoc/>
    public ILocator GetByLabel(Regex text, LocatorGetByLabelOptions options = default) => With(LocatorSteps.Label(null, text, null));

    /// <inheritdoc/>
    public ILocator GetByPlaceholder(string text, LocatorGetByPlaceholderOptions options = default) => With(LocatorSteps.Attribute("GetByPlaceholder", "placeholder", text, null, options?.Exact));

    /// <inheritdoc/>
    public ILocator GetByPlaceholder(Regex text, LocatorGetByPlaceholderOptions options = default) => With(LocatorSteps.Attribute("GetByPlaceholder", "placeholder", null, text, null));

    /// <inheritdoc/>
    public ILocator GetByAltText(string text, LocatorGetByAltTextOptions options = default) => With(LocatorSteps.Attribute("GetByAltText", "alt", text, null, options?.Exact));

    /// <inheritdoc/>
    public ILocator GetByAltText(Regex text, LocatorGetByAltTextOptions options = default) => With(LocatorSteps.Attribute("GetByAltText", "alt", null, text, null));

    /// <inheritdoc/>
    public ILocator GetByTitle(string text, LocatorGetByTitleOptions options = default) => With(LocatorSteps.Attribute("GetByTitle", "title", text, null, options?.Exact));

    /// <inheritdoc/>
    public ILocator GetByTitle(Regex text, LocatorGetByTitleOptions options = default) => With(LocatorSteps.Attribute("GetByTitle", "title", null, text, null));

    /// <inheritdoc/>
    public ILocator GetByTestId(string testId) => With(LocatorSteps.TestId(PageImpl.TestIdAttribute, testId, null));

    /// <inheritdoc/>
    public ILocator GetByTestId(Regex testId) => With(LocatorSteps.TestId(PageImpl.TestIdAttribute, null, testId));

    // ------------------------------------------------------------------ counting and lists

    /// <inheritdoc/>
    public Task<int> CountAsync()
        => PageImpl.RunAsync("locator.count", Display, async action => (await ResolveAsync(CancellationToken.None).ConfigureAwait(false)).Nodes.Count);

    /// <inheritdoc/>
    public Task<IReadOnlyList<ILocator>> AllAsync()
        => PageImpl.RunAsync("locator.all", Display, async action =>
        {
            int count = (await ResolveAsync(CancellationToken.None).ConfigureAwait(false)).Nodes.Count;
            return (IReadOnlyList<ILocator>)Enumerable.Range(0, count).Select(Nth).ToList();
        });

    /// <inheritdoc/>
    public Task<IReadOnlyList<string>> AllTextContentsAsync()
        => PageImpl.RunAsync("locator.allTextContents", Display, async action =>
        {
            var resolution = await ResolveAsync(CancellationToken.None).ConfigureAwait(false);
            return (IReadOnlyList<string>)resolution.Nodes.Select(TextContent).ToList();
        });

    /// <inheritdoc/>
    public Task<IReadOnlyList<string>> AllInnerTextsAsync()
        => PageImpl.RunAsync("locator.allInnerTexts", Display, async action =>
        {
            var resolution = await ResolveAsync(CancellationToken.None).ConfigureAwait(false);
            var texts = new List<string>();
            foreach (var node in resolution.Nodes)
            {
                texts.Add(await Backend.GetInnerTextAsync(Element(node), CancellationToken.None).ConfigureAwait(false));
            }
            return (IReadOnlyList<string>)texts;
        });

    // ------------------------------------------------------------------ reads (wait for the element to be attached)

    /// <inheritdoc/>
    public Task<string> TextContentAsync(LocatorTextContentOptions options = default)
        => ReadAsync("locator.textContent", options?.Timeout, (resolution, node, token) => Task.FromResult(TextContent(node)));

    /// <inheritdoc/>
    public Task<string> InnerTextAsync(LocatorInnerTextOptions options = default)
        => ReadAsync("locator.innerText", options?.Timeout, (resolution, node, token) => Backend.GetInnerTextAsync(Element(node), token));

    /// <inheritdoc/>
    public Task<string> InnerHTMLAsync(LocatorInnerHTMLOptions options = default)
        => ReadAsync("locator.innerHTML", options?.Timeout, (resolution, node, token) => Backend.GetInnerHtmlAsync(Element(node), token));

    /// <inheritdoc/>
    public Task<string> InputValueAsync(LocatorInputValueOptions options = default)
        => ReadAsync("locator.inputValue", options?.Timeout, (resolution, node, token) => InputValueAsync(resolution.Snapshot, node, token));

    /// <inheritdoc/>
    public Task<string> GetAttributeAsync(string name, LocatorGetAttributeOptions options = default)
    {
        ArgumentNullException.ThrowIfNull(name);
        return ReadAsync("locator.getAttribute", options?.Timeout, (resolution, node, token) => Task.FromResult(node.GetAttribute(name)));
    }

    /// <inheritdoc/>
    public Task<bool> IsVisibleAsync(LocatorIsVisibleOptions options = default)
        => PageImpl.RunAsync("locator.isVisible", Display, async action =>
        {
            var resolution = await ResolveAsync(CancellationToken.None).ConfigureAwait(false);
            var node = Single(resolution);
            return node != null && await resolution.Context.IsVisibleAsync(node).ConfigureAwait(false);
        });

    /// <inheritdoc/>
    public async Task<bool> IsHiddenAsync(LocatorIsHiddenOptions options = default)
        => !await PageImpl.RunAsync("locator.isHidden", Display, async action =>
        {
            var resolution = await ResolveAsync(CancellationToken.None).ConfigureAwait(false);
            var node = Single(resolution);
            return node != null && await resolution.Context.IsVisibleAsync(node).ConfigureAwait(false);
        }).ConfigureAwait(false);

    /// <inheritdoc/>
    public Task<bool> IsEnabledAsync(LocatorIsEnabledOptions options = default)
        => ReadAsync("locator.isEnabled", options?.Timeout, (resolution, node, token) => Task.FromResult(!AriaRules.Disabled(resolution.Snapshot, Retarget(resolution.Snapshot, node))));

    /// <inheritdoc/>
    public Task<bool> IsDisabledAsync(LocatorIsDisabledOptions options = default)
        => ReadAsync("locator.isDisabled", options?.Timeout, (resolution, node, token) => Task.FromResult(AriaRules.Disabled(resolution.Snapshot, Retarget(resolution.Snapshot, node))));

    /// <inheritdoc/>
    public Task<bool> IsEditableAsync(LocatorIsEditableOptions options = default)
        => ReadAsync("locator.isEditable", options?.Timeout, (resolution, node, token) => Task.FromResult(IsEditable(resolution.Snapshot, Retarget(resolution.Snapshot, node))));

    /// <inheritdoc/>
    public Task<bool> IsCheckedAsync(LocatorIsCheckedOptions options = default)
        => ReadAsync("locator.isChecked", options?.Timeout, async (resolution, node, token) => await CheckedStateAsync(resolution, node, allowMixed: true, token).ConfigureAwait(false) == "true");

    /// <inheritdoc/>
    public Task<LocatorBoundingBoxResult> BoundingBoxAsync(LocatorBoundingBoxOptions options = default)
        => ReadAsync("locator.boundingBox", options?.Timeout, async (resolution, node, token) =>
        {
            var box = await Backend.GetBoxAsync(Element(node), token).ConfigureAwait(false);
            return box == null ? null : new LocatorBoundingBoxResult { X = (float)box.X, Y = (float)box.Y, Width = (float)box.Width, Height = (float)box.Height };
        });

    /// <inheritdoc/>
    public Task WaitForAsync(LocatorWaitForOptions options = default)
    {
        var state = options?.State ?? WaitForSelectorState.Visible;
        return PageImpl.RunAsync("locator.waitFor", Display, async action =>
        {
            action.Step("waiting for " + Display + " to be " + state.ToString().ToLowerInvariant());
            await PollAsync(action, options?.Timeout, "waiting for " + Display + " to be " + state.ToString().ToLowerInvariant(), async token =>
            {
                var resolution = await ResolveAsync(token).ConfigureAwait(false);
                var node = Single(resolution);
                return state switch
                {
                    WaitForSelectorState.Attached => node != null,
                    WaitForSelectorState.Detached => node == null,
                    WaitForSelectorState.Hidden => node == null || !await resolution.Context.IsVisibleAsync(node).ConfigureAwait(false),
                    _ => node != null && await resolution.Context.IsVisibleAsync(node).ConfigureAwait(false),
                };
            }).ConfigureAwait(false);
            return true;
        });
    }

    // ------------------------------------------------------------------ the developer's own script

    /// <inheritdoc/>
    public Task<JsonElement?> EvaluateAsync(string expression, object arg = null, LocatorEvaluateOptions options = null) => EvaluateAsync<JsonElement?>(expression, arg, options);

    /// <inheritdoc/>
    public Task<T> EvaluateAsync<T>(string expression, object arg = default, LocatorEvaluateOptions options = default)
    {
        ArgumentNullException.ThrowIfNull(expression);
        var argument = Evaluation.SerializeArgument(arg);
        return ReadAsync("locator.evaluate", options?.Timeout, async (resolution, node, token) =>
        {
            var result = await Backend.EvaluateOnElementsAsync(PageImpl.BackendPage, new[] { Element(node) }, false, Evaluation.Normalize(expression), argument, token).ConfigureAwait(false);
            if (result.PageError != null)
            {
                throw new PlayTestException(result.PageError);
            }
            return Evaluation.Convert<T>(result);
        });
    }

    /// <inheritdoc/>
    public Task<T> EvaluateAllAsync<T>(string expression, object arg = default)
    {
        ArgumentNullException.ThrowIfNull(expression);
        var argument = Evaluation.SerializeArgument(arg);
        return PageImpl.RunAsync("locator.evaluateAll", Display, async action =>
        {
            var resolution = await ResolveAsync(CancellationToken.None).ConfigureAwait(false);
            var elements = resolution.Nodes.Select(Element).ToList();
            var result = await Backend.EvaluateOnElementsAsync(PageImpl.BackendPage, elements, true, Evaluation.Normalize(expression), argument, CancellationToken.None).ConfigureAwait(false);
            if (result.PageError != null)
            {
                throw new PlayTestException(result.PageError);
            }
            return Evaluation.Convert<T>(result);
        });
    }

    /// <inheritdoc/>
    public Task WaitForFunctionAsync(string expression, object arg = default, LocatorWaitForFunctionOptions options = default)
    {
        ArgumentNullException.ThrowIfNull(expression);
        var argument = Evaluation.SerializeArgument(arg);
        return PageImpl.RunAsync("locator.waitForFunction", Display, async action =>
        {
            await PollAsync(action, options?.Timeout, "the function to return a truthy value for " + Display, async token =>
            {
                var resolution = await ResolveAsync(token).ConfigureAwait(false);
                var node = Single(resolution);
                if (node == null)
                {
                    return false;
                }
                var result = await Backend.EvaluateOnElementsAsync(PageImpl.BackendPage, new[] { Element(node) }, false, Evaluation.Normalize(expression), argument, token).ConfigureAwait(false);
                if (result.PageError != null)
                {
                    throw new PlayTestException(result.PageError);
                }
                return Truthy(result.RemoteValue);
            }).ConfigureAwait(false);
            return true;
        });
    }

    // ------------------------------------------------------------------ the engine's machinery

    /// <summary>One resolution of the locator: the attempt's context and the matched elements.</summary>
    internal sealed class Resolution
    {
        /// <summary>The attempt's context.</summary>
        public QueryContext Context { get; init; }

        /// <summary>The matched elements, in tree order.</summary>
        public IReadOnlyList<DomNode> Nodes { get; init; }

        /// <summary>The snapshot.</summary>
        public DomSnapshot Snapshot => Context.Snapshot;
    }

    /// <summary>Resolves the locator against the page's DOM now (a page that changes during the request is asked again).</summary>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The resolution.</returns>
    internal async Task<Resolution> ResolveAsync(CancellationToken cancellationToken)
    {
        // A document that has not painted yet may not be laid out yet (Chromium, while a stylesheet the page's script
        // added is loading): its elements have no boxes and take no input. The reference library's element queries run
        // on the page's animation frames, which wait for that paint too.
        await PageImpl.BackendPage.Lifecycle.WaitForFirstPaintAsync(PageLifecycle.FirstPaintLimit, cancellationToken).ConfigureAwait(false);
        var stylesheetLimit = DateTimeOffset.UtcNow + PageImpl.StylesheetWaitLimit;
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                DomSnapshot snapshot;
                do
                {
                    // A stylesheet the page is loading (or applied only just now) is about to move the elements: wait for it.
                    await PageImpl.WaitForStylesheetsAsync(stylesheetLimit, cancellationToken).ConfigureAwait(false);
                    snapshot = await Backend.GetDomSnapshotAsync(PageImpl.BackendPage, cancellationToken).ConfigureAwait(false);
                    // An application adds its elements and its stylesheet in one go, and that may happen while the DOM is
                    // being read. The browser reports the stylesheet's request before it answers: look again, and read
                    // the DOM once more when the stylesheet has come.
                    await Backend.FlushEventsAsync(cancellationToken).ConfigureAwait(false);
                }
                while (PageImpl.StylesheetsSettling && DateTimeOffset.UtcNow < stylesheetLimit);
                var context = new QueryContext(Backend, PageImpl.BackendPage, snapshot, cancellationToken);
                var nodes = await QueryEvaluator.EvaluateAsync(context, Query, snapshot.Document).ConfigureAwait(false);
                return new Resolution { Context = context, Nodes = nodes };
            }
            catch (StaleElementException) when (attempt < 3)
            {
                // The page changed while it was being searched: search the new DOM.
            }
        }
    }

    /// <summary>The one element of a resolution, or null when there is none; a strict locator fails at once on several.</summary>
    /// <param name="resolution">The resolution.</param>
    /// <returns>The element, or null.</returns>
    /// <exception cref="PlayTestException">Several elements match a strict locator.</exception>
    internal DomNode Single(Resolution resolution)
    {
        if (resolution.Nodes.Count == 0)
        {
            return null;
        }
        if (resolution.Nodes.Count > 1 && Strict)
        {
            throw StrictModeViolation(resolution.Nodes);
        }
        return resolution.Nodes[0];
    }

    /// <summary>The strict-mode failure: what matched, numbered.</summary>
    /// <param name="nodes">The matches.</param>
    /// <returns>The exception.</returns>
    internal PlayTestException StrictModeViolation(IReadOnlyList<DomNode> nodes)
    {
        var text = new StringBuilder("strict mode violation: ").Append(Display).Append(" matches ").Append(nodes.Count).Append(" elements, so the operation cannot tell which one to use:");
        for (int i = 0; i < nodes.Count && i < 10; i++)
        {
            text.Append(Environment.NewLine).Append("    ").Append(i + 1).Append(") ").Append(nodes[i].Describe());
        }
        if (nodes.Count > 10)
        {
            text.Append(Environment.NewLine).Append("    ... and ").Append(nodes.Count - 10).Append(" more");
        }
        text.Append(Environment.NewLine).Append("Pick one with First, Last or Nth(index), or make the locator more specific.");
        return new PlayTestException(text.ToString());
    }

    /// <summary>The element handle for a node of this locator's page.</summary>
    /// <param name="node">The node.</param>
    /// <returns>The handle.</returns>
    internal BackendElement Element(DomNode node) => new BackendElement(PageImpl.BackendPage, node);

    /// <summary>
    /// Waits for the one element (attached) and reads it, retrying while the element is missing or replaced, until the
    /// time limit (the action timeout).
    /// </summary>
    internal Task<T> ReadAsync<T>(string name, float? timeout, Func<Resolution, DomNode, CancellationToken, Task<T>> read)
        => PageImpl.RunAsync(name, Display, async action =>
        {
            T value = default;
            bool waiting = false;
            await PollAsync(action, timeout, Display + " to be attached", async token =>
            {
                var resolution = await ResolveAsync(token).ConfigureAwait(false);
                var node = Single(resolution);
                if (node == null)
                {
                    if (!waiting)
                    {
                        action.Step("waiting for " + Display);
                        waiting = true;
                    }
                    return false;
                }
                try
                {
                    value = await read(resolution, node, token).ConfigureAwait(false);
                    return true;
                }
                catch (StaleElementException)
                {
                    return false;
                }
            }).ConfigureAwait(false);
            return value;
        });

    /// <summary>Polls a condition with the element back-off until it holds or the time limit passes.</summary>
    internal async Task PollAsync(ActionScope action, float? timeout, string waitingFor, Func<CancellationToken, Task<bool>> condition)
    {
        var deadline = new Deadline(PageImpl.Timeouts.ActionTimeout(timeout));
        using var cancel = new CancellationTokenSource();
        if (deadline.Remaining != System.Threading.Timeout.InfiniteTimeSpan)
        {
            cancel.CancelAfter(deadline.Remaining);
        }
        for (int attempt = 0; ; attempt++)
        {
            PageImpl.ThrowIfClosed();
            try
            {
                if (await condition(cancel.Token).ConfigureAwait(false))
                {
                    return;
                }
            }
            catch (OperationCanceledException) when (cancel.IsCancellationRequested)
            {
                throw deadline.Expired(waitingFor, action.CallLog());
            }
            catch (StaleElementException)
            {
                // Replaced meanwhile: try again.
            }
            if (deadline.IsExpired)
            {
                throw deadline.Expired(waitingFor, action.CallLog());
            }
            await Backoff.WaitAsync(Backoff.ElementWaits, attempt, deadline).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// The element a state read is about: for a label, or an element inside a label, that is not a control itself,
    /// the label's control (the familiar "follow label" rule).
    /// </summary>
    internal static DomNode Retarget(DomSnapshot snapshot, DomNode node)
    {
        var tag = node.TagName;
        if (tag is "INPUT" or "TEXTAREA" or "SELECT" || AriaRules.IsContentEditable(node))
        {
            return node;
        }
        var role = node.GetAttribute("role");
        if (tag is "A" or "BUTTON" || role is "link" or "button" or "checkbox" or "switch" or "radio")
        {
            return node;
        }
        for (var current = node; current != null && current.IsElement; current = current.Parent)
        {
            if (current.TagName == "LABEL")
            {
                return AriaRules.LabelControl(snapshot, current) ?? node;
            }
        }
        return node;
    }

    /// <summary>The checked state ("true", "false", "mixed") of the element or its label's control.</summary>
    /// <exception cref="PlayTestException">The element is not a checkbox or radio button.</exception>
    internal async Task<string> CheckedStateAsync(Resolution resolution, DomNode node, bool allowMixed, CancellationToken token)
    {
        var target = Retarget(resolution.Snapshot, node);
        var live = target.TagName == "INPUT" ? await Backend.GetLiveStateAsync(Element(target), token).ConfigureAwait(false) : null;
        var state = AriaRules.Checked(resolution.Snapshot, target, live, allowMixed);
        if (state == null)
        {
            throw new PlayTestException("Not a checkbox or radio button: " + target.Describe());
        }
        return state;
    }

    /// <summary>True when the element can be typed into: not disabled and not read-only.</summary>
    /// <exception cref="PlayTestException">Read-only does not apply to the element.</exception>
    internal static bool IsEditable(DomSnapshot snapshot, DomNode node)
    {
        var readOnly = AriaRules.ReadOnly(snapshot, node);
        if (readOnly == null)
        {
            throw new PlayTestException("Element is not an <input>, <textarea>, <select> or [contenteditable] and does not have a role allowing [aria-readonly]: " + node.Describe());
        }
        return readOnly == false && !AriaRules.Disabled(snapshot, node);
    }

    /// <summary>An input's, text area's or select's value.</summary>
    internal async Task<string> InputValueAsync(DomSnapshot snapshot, DomNode node, CancellationToken token)
    {
        var target = Retarget(snapshot, node);
        if (target.TagName is not ("INPUT" or "TEXTAREA" or "SELECT"))
        {
            throw new PlayTestException("Not an <input>, <textarea> or <select> element: " + target.Describe());
        }
        return (await Backend.GetLiveStateAsync(Element(target), token).ConfigureAwait(false)).Value ?? "";
    }

    /// <summary>The DOM textContent of a node: its light-tree text nodes, in order.</summary>
    internal static string TextContent(DomNode node)
    {
        var text = new StringBuilder();
        void Walk(DomNode current)
        {
            foreach (var child in current.Children)
            {
                if (child.NodeType == 3)
                {
                    text.Append(child.NodeValue);
                }
                else if (child.IsElement)
                {
                    Walk(child);
                }
            }
        }
        if (node.NodeType == 3)
        {
            return node.NodeValue ?? "";
        }
        Walk(node);
        return text.ToString();
    }

    private static bool Truthy(JsonElement remoteValue)
    {
        var type = RemoteValues.TypeOf(remoteValue);
        if (type == null || type == "undefined" || type == "null")
        {
            return false;
        }
        if (!remoteValue.TryGetProperty("value", out var value))
        {
            return true;
        }
        return type switch
        {
            "boolean" => value.ValueKind == JsonValueKind.True,
            "string" => value.GetString().Length > 0,
            "number" => value.ValueKind == JsonValueKind.Number ? value.GetDouble() != 0 : value.GetString() is not ("NaN" or "-0"),
            "bigint" => value.GetString() != "0",
            _ => true,
        };
    }

    private LocatorImpl With(LocatorStep step) => new LocatorImpl(PageImpl, Query.Then(step), null, Strict);

    private ILocator WithOptions(LocatorQuery query, LocatorLocatorOptions options)
        => new LocatorImpl(PageImpl, options == null ? query : LocatorSteps.Filters(query, PageImpl, options.HasText ?? options.HasTextString, options.HasTextRegex,
            options.HasNotText ?? options.HasNotTextString, options.HasNotTextRegex, options.Has, options.HasNot, null), null, Strict);
}

// The schedules follow packages/playwright-core/src/server/dom.ts and frames.ts of microsoft/playwright at v1.65.1.
/// <summary>The waiting schedules of the familiar library.</summary>
internal static class Backoff
{
    /// <summary>Between attempts of an action: 0, 20, 100, 100, then 500 ms.</summary>
    public static readonly int[] ActionWaits = { 0, 20, 100, 100, 500 };

    /// <summary>Between checks of an element wait and of an assertion: 0, 20, 50, 100, 100, then 500 ms.</summary>
    public static readonly int[] ElementWaits = { 0, 20, 50, 100, 100, 500 };

    /// <summary>Waits the schedule's pause after an attempt (the last value repeats), never past the deadline.</summary>
    /// <param name="schedule">The schedule.</param>
    /// <param name="attempt">The attempt just made (0 for the first).</param>
    /// <param name="deadline">The deadline.</param>
    /// <returns>The wait.</returns>
    public static Task WaitAsync(int[] schedule, int attempt, Deadline deadline)
    {
        int index = Math.Min(attempt + 1, schedule.Length - 1);
        var pause = TimeSpan.FromMilliseconds(schedule[index]);
        var remaining = deadline.Remaining;
        if (remaining != System.Threading.Timeout.InfiniteTimeSpan && remaining < pause)
        {
            pause = remaining;
        }
        return pause > TimeSpan.Zero ? Task.Delay(pause) : Task.CompletedTask;
    }
}
