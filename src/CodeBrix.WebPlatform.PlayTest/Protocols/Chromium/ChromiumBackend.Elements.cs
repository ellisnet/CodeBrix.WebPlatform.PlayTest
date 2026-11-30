using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Internal;

namespace CodeBrix.WebPlatform.PlayTest.Protocols.Chromium;

/// <summary>
/// The element half of the Chromium back end (phase 4): every read is a protocol command (DOM, CSS,
/// Accessibility, DOMSnapshot, Runtime.getProperties), following the proved recipe of the Chromium proof record.
/// The only script sent is a catalogue function (Internal/InjectedFunctions.cs) through <see cref="CallCatalogueAsync"/>,
/// or the developer's own text through <see cref="EvaluateOnElementsAsync"/>.
/// </summary>
internal sealed partial class ChromiumBackend
{
    private const string IsolatedWorldName = "codebrix-playtest";
    private const string CatalogueGroup = "codebrix-playtest-catalogue";
    private const string StateGroup = "codebrix-playtest-state";
    private const string DeveloperGroup = "codebrix-playtest-evaluate";

    private readonly ConditionalWeakTable<DomSnapshot, Task<IReadOnlyList<AccessibleNode>>> axTrees = new ConditionalWeakTable<DomSnapshot, Task<IReadOnlyList<AccessibleNode>>>();
    private readonly ConcurrentDictionary<string, Task> cssEnabled = new ConcurrentDictionary<string, Task>(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, (string Document, int Context)> isolatedWorlds = new ConcurrentDictionary<string, (string, int)>(StringComparer.Ordinal);

    /// <inheritdoc/>
    public async Task<DomSnapshot> GetDomSnapshotAsync(BackendPage page, CancellationToken cancellationToken)
    {
        var session = SessionOf(page);
        var result = await session.SendAsync("DOM.getDocument", new { depth = -1, pierce = true }, null, cancellationToken).ConfigureAwait(false);
        return new DomSnapshot(BuildNode(result.GetProperty("root")));
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<DomNode>> QuerySelectorAllAsync(BackendPage page, DomSnapshot snapshot, string selector, CancellationToken cancellationToken)
    {
        var session = SessionOf(page);
        var trees = new List<DomNode> { snapshot.Document };
        trees.AddRange(snapshot.ShadowRoots);
        var found = new List<DomNode>();
        bool rebound = false;
        for (int i = 0; i < trees.Count; i++)
        {
            int nodeId = trees[i].ProtocolNodeId;
            JsonElement result;
            try
            {
                result = await session.SendAsync("DOM.querySelectorAll", new { nodeId, selector }, null, cancellationToken).ConfigureAwait(false);
            }
            catch (ProtocolErrorException ex) when (!rebound && StaleElementException.IsNodeGone(ex))
            {
                // Another request of the page's document renumbered the nodes: number them again and retry.
                rebound = true;
                await PushNodeIdsAsync(session, trees, cancellationToken).ConfigureAwait(false);
                i--;
                continue;
            }
            catch (ProtocolErrorException ex) when (ex.ProtocolMessage != null && ex.ProtocolMessage.Contains("querying", StringComparison.OrdinalIgnoreCase))
            {
                throw new PlayTestException("\"" + selector + "\" is not a valid CSS selector (" + ex.ProtocolMessage + ").", ex);
            }
            foreach (var id in result.GetProperty("nodeIds").EnumerateArray())
            {
                var node = rebound ? null : snapshot.FindByNodeId(id.GetInt32());
                if (node == null)
                {
                    var described = await session.SendAsync("DOM.describeNode", new { nodeId = id.GetInt32() }, null, cancellationToken).ConfigureAwait(false);
                    node = snapshot.Find(described.GetProperty("node").GetProperty("backendNodeId").GetInt32().ToString(CultureInfo.InvariantCulture));
                }
                if (node != null)
                {
                    found.Add(node);
                }
            }
        }
        return found;
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<AccessibleNode>> FindByRoleAsync(BackendPage page, DomSnapshot snapshot, string role, CancellationToken cancellationToken)
    {
        var tree = await AccessibilityTreeAsync(page, snapshot, cancellationToken).ConfigureAwait(false);
        return role == "*" ? tree : tree.Where(n => string.Equals(n.Role, role, StringComparison.Ordinal)).ToList();
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyCollection<string>> ConfirmAccessibleNameAsync(BackendPage page, DomSnapshot snapshot, string role, string name, CancellationToken cancellationToken)
    {
        var tree = await AccessibilityTreeAsync(page, snapshot, cancellationToken).ConfigureAwait(false);
        return tree.Where(n => (role == null || n.Role == role) && string.Equals(n.Name, name, StringComparison.Ordinal)).Select(n => n.Key).ToHashSet(StringComparer.Ordinal);
    }

    /// <inheritdoc/>
    public async Task<AccessibleNode> GetAccessibleNodeAsync(BackendElement element, CancellationToken cancellationToken)
    {
        var session = SessionOf(element.Page);
        var result = await Element(session, element, "Accessibility.getPartialAXTree", new { backendNodeId = element.BackendNodeId, fetchRelatives = false }, cancellationToken).ConfigureAwait(false);
        foreach (var node in result.GetProperty("nodes").EnumerateArray())
        {
            if (node.TryGetProperty("backendDOMNodeId", out var id) && id.GetInt32() == element.BackendNodeId)
            {
                return ReadAxNode(node) ?? new AccessibleNode { Key = element.Key };
            }
        }
        return new AccessibleNode { Key = element.Key };
    }

    /// <inheritdoc/>
    public async Task<ElementBox> GetBoxAsync(BackendElement element, CancellationToken cancellationToken)
    {
        var session = SessionOf(element.Page);
        JsonElement result;
        try
        {
            result = await Element(session, element, "DOM.getContentQuads", new { backendNodeId = element.BackendNodeId }, cancellationToken).ConfigureAwait(false);
        }
        catch (ProtocolErrorException ex) when (ex.ProtocolMessage != null && ex.ProtocolMessage.Contains("Could not compute", StringComparison.OrdinalIgnoreCase))
        {
            // Not rendered (display: none, or not in the layout tree) - or no longer in the document at all: a node the
            // application replaced since the snapshot has no layout either (seen under load when a page re-renders right
            // after it appeared). That case is a stale element, so the locator resolves again, instead of "no box".
            if (!await IsConnectedAsync(session, element, cancellationToken).ConfigureAwait(false))
            {
                throw new StaleElementException("The element " + element.Node.Describe() + " is no longer attached to the page.", ex);
            }
            return null;
        }
        var rects = new List<double[]>();
        foreach (var quad in result.GetProperty("quads").EnumerateArray())
        {
            var p = quad.EnumerateArray().Select(v => v.GetDouble()).ToArray();
            double minX = Math.Min(Math.Min(p[0], p[2]), Math.Min(p[4], p[6]));
            double maxX = Math.Max(Math.Max(p[0], p[2]), Math.Max(p[4], p[6]));
            double minY = Math.Min(Math.Min(p[1], p[3]), Math.Min(p[5], p[7]));
            double maxY = Math.Max(Math.Max(p[1], p[3]), Math.Max(p[5], p[7]));
            rects.Add(new[] { minX, minY, maxX - minX, maxY - minY });
        }
        return BoxOf(rects);
    }

    /// <inheritdoc/>
    public async Task<(double Left, double Top)> GetBorderAsync(BackendElement element, CancellationToken cancellationToken)
    {
        var session = SessionOf(element.Page);
        var result = await Element(session, element, "DOM.getBoxModel", new { backendNodeId = element.BackendNodeId }, cancellationToken).ConfigureAwait(false);
        var model = result.GetProperty("model");
        var border = model.GetProperty("border").EnumerateArray().Select(v => v.GetDouble()).ToArray();
        var padding = model.GetProperty("padding").EnumerateArray().Select(v => v.GetDouble()).ToArray();
        return (padding[0] - border[0], padding[1] - border[1]);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<string>> GetComputedStyleAsync(BackendElement element, IReadOnlyList<string> names, CancellationToken cancellationToken, string pseudo = null)
    {
        var session = SessionOf(element.Page);
        // CSS.getComputedStyleForNode needs the DOM and CSS agents on, once per page session.
        await cssEnabled.GetOrAdd(session.SessionId, _ => EnableCssAsync(session)).ConfigureAwait(false);
        int nodeId = await NodeIdAsync(session, element, cancellationToken).ConfigureAwait(false);
        if (pseudo != null)
        {
            // A pseudo-element is a node of its own in the DOM agent: its id comes with the element's description.
            var described = await Element(session, element, "DOM.describeNode", new { nodeId, depth = 0 }, cancellationToken).ConfigureAwait(false);
            int pseudoId = 0;
            if (described.GetProperty("node").TryGetProperty("pseudoElements", out var pseudos))
            {
                foreach (var candidate in pseudos.EnumerateArray())
                {
                    if ("::" + candidate.GetProperty("pseudoType").GetString() == pseudo)
                    {
                        pseudoId = candidate.GetProperty("nodeId").GetInt32();
                    }
                }
            }
            if (pseudoId == 0)
            {
                return names.Select(_ => "").ToList();
            }
            nodeId = pseudoId;
        }
        var result = await Element(session, element, "CSS.getComputedStyleForNode", new { nodeId }, cancellationToken).ConfigureAwait(false);
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var property in result.GetProperty("computedStyle").EnumerateArray())
        {
            values[property.GetProperty("name").GetString()] = property.GetProperty("value").GetString();
        }
        return names.Select(n => values.TryGetValue(n, out var v) ? v : "").ToList();
    }

    /// <inheritdoc/>
    public async Task<ElementLiveState> GetLiveStateAsync(BackendElement element, CancellationToken cancellationToken)
    {
        // Runtime.getProperties reads the element's native accessors (value, checked, indeterminate) without calling
        // any function of ours (proved in phase 1).
        var session = SessionOf(element.Page);
        try
        {
            var objectId = await ResolveAsync(session, element, null, StateGroup, cancellationToken).ConfigureAwait(false);
            var properties = await PropertiesAsync(session, objectId, cancellationToken).ConfigureAwait(false);
            List<string> selected = null;
            if (element.Node.TagName == "SELECT" && properties.TryGetValue("selectedOptions", out var options) && options.TryGetProperty("objectId", out var optionsId))
            {
                selected = new List<string>();
                var list = await PropertiesAsync(session, optionsId.GetString(), cancellationToken, own: true).ConfigureAwait(false);
                foreach (var entry in list.Where(e => int.TryParse(e.Key, NumberStyles.Integer, CultureInfo.InvariantCulture, out _)).OrderBy(e => int.Parse(e.Key, CultureInfo.InvariantCulture)))
                {
                    if (entry.Value.TryGetProperty("objectId", out var optionId))
                    {
                        var option = await PropertiesAsync(session, optionId.GetString(), cancellationToken).ConfigureAwait(false);
                        selected.Add(StringValue(option, "value") ?? "");
                    }
                }
            }
            return new ElementLiveState
            {
                Value = StringValue(properties, "value"),
                Checked = BoolValue(properties, "checked"),
                Indeterminate = BoolValue(properties, "indeterminate"),
                SelectedValues = selected,
            };
        }
        finally
        {
            await ReleaseAsync(session, StateGroup).ConfigureAwait(false);
        }
    }

    /// <inheritdoc/>
    public async Task<bool> IsFocusedAsync(BackendElement element, CancellationToken cancellationToken)
    {
        // The element's tree (document or shadow root) names its focused element through its activeElement accessor.
        var session = SessionOf(element.Page);
        var root = DomSnapshot.TreeRoot(element.Node);
        try
        {
            var rootElement = new BackendElement(element.Page, root);
            var objectId = await ResolveAsync(session, rootElement, null, StateGroup, cancellationToken).ConfigureAwait(false);
            var properties = await PropertiesAsync(session, objectId, cancellationToken).ConfigureAwait(false);
            if (!properties.TryGetValue("activeElement", out var active) || !active.TryGetProperty("objectId", out var activeId))
            {
                return false;
            }
            var described = await session.SendAsync("DOM.describeNode", new { objectId = activeId.GetString() }, null, cancellationToken).ConfigureAwait(false);
            return described.GetProperty("node").GetProperty("backendNodeId").GetInt32() == element.BackendNodeId;
        }
        finally
        {
            await ReleaseAsync(session, StateGroup).ConfigureAwait(false);
        }
    }

    /// <inheritdoc/>
    public async Task<JsonElement?> GetPropertyAsync(BackendElement element, string name, CancellationToken cancellationToken)
    {
        var session = SessionOf(element.Page);
        try
        {
            var objectId = await ResolveAsync(session, element, null, StateGroup, cancellationToken).ConfigureAwait(false);
            var properties = await PropertiesAsync(session, objectId, cancellationToken).ConfigureAwait(false);
            if (!properties.TryGetValue(name, out var value))
            {
                return null;
            }
            var type = value.TryGetProperty("type", out var t) ? t.GetString() : null;
            if (type == "undefined" || (value.TryGetProperty("subtype", out var s) && s.GetString() == "null"))
            {
                return null;
            }
            if (value.TryGetProperty("value", out var plain))
            {
                return plain.Clone();
            }
            if (value.TryGetProperty("unserializableValue", out var unserializable))
            {
                using var document = JsonDocument.Parse(JsonSerializer.Serialize(unserializable.GetString()));
                return document.RootElement.Clone();
            }
            return null;
        }
        finally
        {
            await ReleaseAsync(session, StateGroup).ConfigureAwait(false);
        }
    }

    /// <inheritdoc/>
    public async Task<string> HitTestAsync(BackendElement element, DomSnapshot snapshot, double x, double y, CancellationToken cancellationToken)
    {
        var session = SessionOf(element.Page);
        // DOM.getNodeForLocation takes DOCUMENT coordinates: the viewport point plus the page's scroll position.
        var metrics = await session.SendAsync("Page.getLayoutMetrics", null, null, cancellationToken).ConfigureAwait(false);
        var viewport = metrics.GetProperty("cssVisualViewport");
        double scrollX = viewport.GetProperty("pageX").GetDouble();
        double scrollY = viewport.GetProperty("pageY").GetDouble();
        JsonElement result;
        try
        {
            result = await session.SendAsync("DOM.getNodeForLocation", new
            {
                x = (int)Math.Floor(x + scrollX),
                y = (int)Math.Floor(y + scrollY),
                includeUserAgentShadowDOM = false,
                ignorePointerEventsNone = false,
            }, null, cancellationToken).ConfigureAwait(false);
        }
        catch (ProtocolErrorException ex) when (ex.ProtocolMessage != null && ex.ProtocolMessage.Contains("No node found", StringComparison.OrdinalIgnoreCase))
        {
            return "nothing (the point is not over the page)";
        }
        var key = result.GetProperty("backendNodeId").GetInt32().ToString(CultureInfo.InvariantCulture);
        if (key == element.Key)
        {
            return null;
        }
        var hit = snapshot?.Find(key);
        var target = snapshot?.Find(element.Key);
        if (hit == null || target == null)
        {
            // The node is newer than the snapshot (an overlay that just appeared): decide on a fresh one.
            var fresh = await GetDomSnapshotAsync(element.Page, cancellationToken).ConfigureAwait(false);
            hit = fresh.Find(key);
            target = fresh.Find(element.Key);
            if (target == null)
            {
                throw new StaleElementException("The element is no longer attached to the page.");
            }
        }
        if (hit == null)
        {
            return "an element";
        }
        return target.ContainsComposed(hit) ? null : hit.Describe();
    }

    /// <inheritdoc/>
    public async Task ScrollIntoViewAsync(BackendElement element, CancellationToken cancellationToken)
    {
        var session = SessionOf(element.Page);
        await Element(session, element, "DOM.scrollIntoViewIfNeeded", new { backendNodeId = element.BackendNodeId }, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task FocusAsync(BackendElement element, CancellationToken cancellationToken)
    {
        var session = SessionOf(element.Page);
        await Element(session, element, "DOM.focus", new { backendNodeId = element.BackendNodeId }, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<string> GetInnerTextAsync(BackendElement element, CancellationToken cancellationToken)
    {
        // The rendered text from the layout tree (DOMSnapshot), assembled in C# by the innerText rules.
        var session = SessionOf(element.Page);
        var snapshot = await session.SendAsync("DOMSnapshot.captureSnapshot", new
        {
            computedStyles = ChromiumInnerText.Styles,
        }, null, cancellationToken).ConfigureAwait(false);
        var text = ChromiumInnerText.Compute(snapshot, element.BackendNodeId);
        if (text == null)
        {
            throw new StaleElementException("The element is no longer attached to the page.");
        }
        return text;
    }

    /// <inheritdoc/>
    public async Task<string> GetInnerHtmlAsync(BackendElement element, CancellationToken cancellationToken)
    {
        var session = SessionOf(element.Page);
        var result = await Element(session, element, "DOM.getOuterHTML", new { backendNodeId = element.BackendNodeId }, cancellationToken).ConfigureAwait(false);
        return Markup.InnerFromOuter(result.GetProperty("outerHTML").GetString(), element.Node.LocalName);
    }

    /// <inheritdoc/>
    public async Task<string> GetContentAsync(BackendPage page, CancellationToken cancellationToken)
    {
        var session = SessionOf(page);
        var document = await session.SendAsync("DOM.getDocument", new { depth = 1 }, null, cancellationToken).ConfigureAwait(false);
        var root = document.GetProperty("root");
        var content = new System.Text.StringBuilder();
        if (root.TryGetProperty("children", out var children))
        {
            foreach (var child in children.EnumerateArray())
            {
                int type = child.GetProperty("nodeType").GetInt32();
                if (type == 10)
                {
                    content.Append("<!DOCTYPE ").Append(child.GetProperty("nodeName").GetString()).Append('>');
                }
                else if (type == 1)
                {
                    var html = await session.SendAsync("DOM.getOuterHTML", new { backendNodeId = child.GetProperty("backendNodeId").GetInt32() }, null, cancellationToken).ConfigureAwait(false);
                    content.Append(html.GetProperty("outerHTML").GetString());
                }
            }
        }
        return content.ToString();
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<string>> SelectOptionsAsync(BackendElement element, IReadOnlyList<string> values, CancellationToken cancellationToken)
    {
        var array = new JsonArray();
        foreach (var value in values)
        {
            array.Add(value);
        }
        var result = await CallCatalogueAsync(element.Page, CatalogueFunction.SelectOptions, element, new JsonNode[] { array }, cancellationToken).ConfigureAwait(false);
        return result.ValueKind == JsonValueKind.Array ? result.EnumerateArray().Select(v => v.GetString()).ToList() : new List<string>();
    }

    /// <inheritdoc/>
    public async Task<string> SetInputValueAsync(BackendElement element, string value, CancellationToken cancellationToken)
    {
        var result = await CallCatalogueAsync(element.Page, CatalogueFunction.SetInputValue, element, new JsonNode[] { JsonValue.Create(value) }, cancellationToken).ConfigureAwait(false);
        return result.ValueKind == JsonValueKind.String ? result.GetString() : "";
    }

    /// <inheritdoc/>
    public async Task<BackendEvaluation> EvaluateOnElementsAsync(BackendPage page, IReadOnlyList<BackendElement> elements, bool asArray, string expression, JsonElement? argument, CancellationToken cancellationToken)
    {
        // The DEVELOPER's own script (plan 5.4), in the page's main world, with the element(s) by reference.
        var session = SessionOf(page);
        try
        {
            var evaluated = await session.Runtime.EvaluateDeepAsync(expression, DeveloperGroup, System.Threading.Timeout.InfiniteTimeSpan, cancellationToken).ConfigureAwait(false);
            if (evaluated.ExceptionDetails != null)
            {
                return new BackendEvaluation { PageError = ExceptionText(evaluated.ExceptionDetails) };
            }
            var function = evaluated.Result;
            if (function == null || !string.Equals(function.Type, "function", StringComparison.Ordinal) || string.IsNullOrEmpty(function.ObjectId))
            {
                // Not a function: the familiar rule evaluates the expression on its own.
                return function == null
                    ? new BackendEvaluation { RemoteValue = RemoteValues.Undefined() }
                    : new BackendEvaluation { RemoteValue = RemoteValues.FromChromium(function.Type, function.DeepSerializedValue, function.Value, function.UnserializableValue).Clone() };
            }
            string first = null;
            if (asArray && elements.Count == 0)
            {
                // No element: an empty array is a plain value.
            }
            else if (asArray)
            {
                var array = await CallCatalogueAsync(page, CatalogueFunction.ElementArray, null, Array.Empty<JsonNode>(), cancellationToken, elements, DeveloperGroup).ConfigureAwait(false);
                first = array.GetProperty("objectId").GetString();
            }
            else
            {
                first = await ResolveAsync(session, elements[0], null, DeveloperGroup, cancellationToken).ConfigureAwait(false);
            }
            var arguments = new JsonArray { first == null ? new JsonObject { ["value"] = new JsonArray() } : new JsonObject { ["objectId"] = first } };
            if (argument != null)
            {
                arguments.Add(new JsonObject { ["value"] = JsonNode.Parse(argument.Value.GetRawText()) });
            }
            var called = await session.SendAsync<ChromiumEvaluateResult>("Runtime.callFunctionOn", new JsonObject
            {
                ["functionDeclaration"] = expression.Trim(),
                ["objectId"] = function.ObjectId,
                ["arguments"] = arguments,
                ["objectGroup"] = DeveloperGroup,
                ["awaitPromise"] = true,
                ["userGesture"] = true,
                ["serializationOptions"] = new JsonObject { ["serialization"] = "deep", ["maxDepth"] = 64 },
            }, System.Threading.Timeout.InfiniteTimeSpan, cancellationToken).ConfigureAwait(false);
            if (called.ExceptionDetails != null)
            {
                return new BackendEvaluation { PageError = ExceptionText(called.ExceptionDetails) };
            }
            var result = called.Result;
            return result == null
                ? new BackendEvaluation { RemoteValue = RemoteValues.Undefined() }
                : new BackendEvaluation { RemoteValue = RemoteValues.FromChromium(result.Type, result.DeepSerializedValue, result.Value, result.UnserializableValue).Clone() };
        }
        catch (ProtocolErrorException ex) when (StaleElementException.IsNodeGone(ex))
        {
            throw new StaleElementException("The element is no longer attached to the page.", ex);
        }
        finally
        {
            await ReleaseAsync(session, DeveloperGroup).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// THE ONE PLACE the Chromium back end sends script of the library's own: a catalogue entry, by name, as the
    /// function declaration of <c>Runtime.callFunctionOn</c>, in the page's isolated world (or, for an entry marked
    /// main-world, the page's main world), with the element by reference as its first argument.
    /// </summary>
    private async Task<JsonElement> CallCatalogueAsync(BackendPage page, CatalogueFunction function, BackendElement element, IReadOnlyList<JsonNode> arguments,
                                                       CancellationToken cancellationToken, IReadOnlyList<BackendElement> elementArguments = null, string handleGroup = null)
    {
        var entry = InjectedFunctions.Get(function);
        if ((entry.BackEnds & CatalogueBackEnds.Chromium) == 0)
        {
            throw new InvalidOperationException("The catalogue function " + entry.Name + " is not approved for Chromium.");
        }
        var session = SessionOf(page);
        bool returnHandle = handleGroup != null;
        string group = handleGroup ?? CatalogueGroup;
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                int? context = entry.World == CatalogueWorld.Isolated ? await IsolatedWorldAsync(session, page, attempt > 1, cancellationToken).ConfigureAwait(false) : null;
                var callArguments = new JsonArray();
                string target = null;
                if (element != null)
                {
                    target = await ResolveAsync(session, element, context, group, cancellationToken).ConfigureAwait(false);
                    callArguments.Add(new JsonObject { ["objectId"] = target });
                }
                foreach (var other in elementArguments ?? Array.Empty<BackendElement>())
                {
                    var id = await ResolveAsync(session, other, context, group, cancellationToken).ConfigureAwait(false);
                    target ??= id;
                    callArguments.Add(new JsonObject { ["objectId"] = id });
                }
                foreach (var argument in arguments)
                {
                    callArguments.Add(new JsonObject { ["value"] = argument?.DeepClone() });
                }
                var parameters = new JsonObject
                {
                    ["functionDeclaration"] = entry.Code,
                    ["arguments"] = callArguments,
                    ["objectGroup"] = group,
                    ["awaitPromise"] = true,
                    ["returnByValue"] = !returnHandle,
                };
                if (target != null)
                {
                    parameters["objectId"] = target;
                }
                else
                {
                    parameters["executionContextId"] = context;
                }
                var result = await session.SendAsync<ChromiumEvaluateResult>("Runtime.callFunctionOn", parameters, null, cancellationToken).ConfigureAwait(false);
                if (result.ExceptionDetails != null)
                {
                    throw new PlayTestException("The page refused " + entry.Name + ": " + ExceptionText(result.ExceptionDetails));
                }
                if (returnHandle)
                {
                    return JsonSerializer.SerializeToElement(new { objectId = result.Result?.ObjectId });
                }
                return result.Result == null ? default : result.Result.Value.Clone();
            }
            catch (ProtocolErrorException ex) when (attempt == 1 && ex.ProtocolMessage != null && ex.ProtocolMessage.Contains("context", StringComparison.OrdinalIgnoreCase))
            {
                // The isolated world went with the document it belonged to: make a new one and try again.
                continue;
            }
            catch (ProtocolErrorException ex) when (StaleElementException.IsNodeGone(ex))
            {
                throw new StaleElementException("The element is no longer attached to the page.", ex);
            }
            finally
            {
                if (!returnHandle)
                {
                    await ReleaseAsync(session, group).ConfigureAwait(false);
                }
            }
        }
    }

    private async Task<int> IsolatedWorldAsync(ChromiumSession session, BackendPage page, bool renew, CancellationToken cancellationToken)
    {
        // One isolated world per document of the page; a new document (or a lost context) gets a new one.
        var document = page.Lifecycle.Snapshot().DocumentId ?? "";
        if (!renew && isolatedWorlds.TryGetValue(page.Id, out var known) && known.Document == document)
        {
            return known.Context;
        }
        var created = await session.SendAsync("Page.createIsolatedWorld", new { frameId = page.MainFrameId, worldName = IsolatedWorldName, grantUniveralAccess = false }, null, cancellationToken).ConfigureAwait(false);
        int context = created.GetProperty("executionContextId").GetInt32();
        isolatedWorlds[page.Id] = (document, context);
        return context;
    }

    /// <summary>The node's native isConnected accessor, read without calling a function (Runtime.getProperties).</summary>
    private async Task<bool> IsConnectedAsync(ChromiumSession session, BackendElement element, CancellationToken cancellationToken)
    {
        try
        {
            var objectId = await ResolveAsync(session, element, null, StateGroup, cancellationToken).ConfigureAwait(false);
            var properties = await PropertiesAsync(session, objectId, cancellationToken).ConfigureAwait(false);
            return !(properties.TryGetValue("isConnected", out var connected) && connected.TryGetProperty("value", out var value) && value.ValueKind == JsonValueKind.False);
        }
        finally
        {
            await ReleaseAsync(session, StateGroup).ConfigureAwait(false);
        }
    }

    private static async Task<string> ResolveAsync(ChromiumSession session, BackendElement element, int? executionContextId, string group, CancellationToken cancellationToken)
    {
        var parameters = new JsonObject { ["backendNodeId"] = element.BackendNodeId, ["objectGroup"] = group };
        if (executionContextId != null)
        {
            parameters["executionContextId"] = executionContextId.Value;
        }
        var result = await Element(session, element, "DOM.resolveNode", parameters, cancellationToken).ConfigureAwait(false);
        return result.GetProperty("object").GetProperty("objectId").GetString();
    }

    private static async Task<Dictionary<string, JsonElement>> PropertiesAsync(ChromiumSession session, string objectId, CancellationToken cancellationToken, bool own = false)
    {
        var result = await session.SendAsync("Runtime.getProperties", new { objectId, ownProperties = own, accessorPropertiesOnly = false, generatePreview = false }, null, cancellationToken).ConfigureAwait(false);
        var values = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var property in result.GetProperty("result").EnumerateArray())
        {
            var name = property.GetProperty("name").GetString();
            if (property.TryGetProperty("value", out var value) && !values.ContainsKey(name))
            {
                values[name] = value.Clone();
            }
        }
        return values;
    }

    private static string StringValue(Dictionary<string, JsonElement> properties, string name)
        => properties.TryGetValue(name, out var v) && v.TryGetProperty("value", out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static bool? BoolValue(Dictionary<string, JsonElement> properties, string name)
        => properties.TryGetValue(name, out var v) && v.TryGetProperty("value", out var value) && (value.ValueKind == JsonValueKind.True || value.ValueKind == JsonValueKind.False) ? value.GetBoolean() : null;

    private async Task ReleaseAsync(ChromiumSession session, string group)
    {
        if (session.IsDetached || client.Connection.IsClosed)
        {
            return;
        }
        try
        {
            await session.Runtime.ReleaseObjectGroupAsync(group, CancellationToken.None).ConfigureAwait(false);
        }
        catch (PlayTestException)
        {
            // The page went away; nothing to release.
        }
    }

    private static async Task<JsonElement> Element(ChromiumSession session, BackendElement element, string method, object parameters, CancellationToken cancellationToken)
    {
        try
        {
            return await session.SendAsync(method, parameters, null, cancellationToken).ConfigureAwait(false);
        }
        catch (ProtocolErrorException ex) when (StaleElementException.IsNodeGone(ex))
        {
            throw new StaleElementException("The element " + element.Node.Describe() + " is no longer attached to the page.", ex);
        }
    }

    private static async Task<int> NodeIdAsync(ChromiumSession session, BackendElement element, CancellationToken cancellationToken)
    {
        JsonElement pushed;
        try
        {
            pushed = await Element(session, element, "DOM.pushNodesByBackendIdsToFrontend", new { backendNodeIds = new[] { element.BackendNodeId } }, cancellationToken).ConfigureAwait(false);
        }
        catch (ProtocolErrorException)
        {
            // The document has not been requested in this session yet.
            await session.SendAsync("DOM.getDocument", new { depth = 0 }, null, cancellationToken).ConfigureAwait(false);
            pushed = await Element(session, element, "DOM.pushNodesByBackendIdsToFrontend", new { backendNodeIds = new[] { element.BackendNodeId } }, cancellationToken).ConfigureAwait(false);
        }
        int nodeId = pushed.GetProperty("nodeIds")[0].GetInt32();
        if (nodeId == 0)
        {
            throw new StaleElementException("The element " + element.Node.Describe() + " is no longer attached to the page.");
        }
        return nodeId;
    }

    private static async Task PushNodeIdsAsync(ChromiumSession session, List<DomNode> trees, CancellationToken cancellationToken)
    {
        await session.SendAsync("DOM.getDocument", new { depth = 0 }, null, cancellationToken).ConfigureAwait(false);
        var ids = trees.Select(t => int.Parse(t.Key, CultureInfo.InvariantCulture)).ToArray();
        var pushed = await session.SendAsync("DOM.pushNodesByBackendIdsToFrontend", new { backendNodeIds = ids }, null, cancellationToken).ConfigureAwait(false);
        var nodeIds = pushed.GetProperty("nodeIds").EnumerateArray().Select(v => v.GetInt32()).ToArray();
        for (int i = 0; i < trees.Count; i++)
        {
            // Stand-in tree roots carrying the new numbers (the snapshot's nodes keep their keys).
            trees[i] = new DomNode { Key = trees[i].Key, ProtocolNodeId = nodeIds[i], NodeType = trees[i].NodeType };
        }
    }

    private static async Task EnableCssAsync(ChromiumSession session)
    {
        await session.SendAsync("DOM.enable", null, null, CancellationToken.None).ConfigureAwait(false);
        await session.SendAsync("CSS.enable", null, null, CancellationToken.None).ConfigureAwait(false);
    }

    private async Task<IReadOnlyList<AccessibleNode>> AccessibilityTreeAsync(BackendPage page, DomSnapshot snapshot, CancellationToken cancellationToken)
    {
        // One full tree per snapshot (2-3 ms on application-sized pages, phase 1): matched in C# afterwards.
        var task = axTrees.GetValue(snapshot, _ => ReadAccessibilityTreeAsync(page, snapshot));
        try
        {
            return await task.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (PlayTestException)
        {
            axTrees.Remove(snapshot);
            throw;
        }
    }

    private async Task<IReadOnlyList<AccessibleNode>> ReadAccessibilityTreeAsync(BackendPage page, DomSnapshot snapshot)
    {
        var session = SessionOf(page);
        var result = await session.SendAsync("Accessibility.getFullAXTree", new { }, null, CancellationToken.None).ConfigureAwait(false);
        var nodes = new List<AccessibleNode>();
        foreach (var node in result.GetProperty("nodes").EnumerateArray())
        {
            if (node.TryGetProperty("ignored", out var ignored) && ignored.GetBoolean())
            {
                continue;
            }
            var read = ReadAxNode(node);
            if (read != null && snapshot.Find(read.Key) != null)
            {
                nodes.Add(read);
            }
        }
        return nodes;
    }

    private static AccessibleNode ReadAxNode(JsonElement node)
    {
        if (!node.TryGetProperty("backendDOMNodeId", out var id))
        {
            return null;
        }
        bool ignored = node.TryGetProperty("ignored", out var ig) && ig.GetBoolean();
        string role = null;
        if (!ignored && node.TryGetProperty("role", out var r) && r.TryGetProperty("value", out var rv))
        {
            role = ChromiumRoles.ToAria(rv.GetString());
        }
        var properties = new Dictionary<string, string>(StringComparer.Ordinal);
        if (node.TryGetProperty("properties", out var list))
        {
            foreach (var property in list.EnumerateArray())
            {
                if (property.TryGetProperty("value", out var value) && value.TryGetProperty("value", out var inner))
                {
                    properties[property.GetProperty("name").GetString()] = inner.ValueKind switch
                    {
                        JsonValueKind.String => inner.GetString(),
                        JsonValueKind.True => "true",
                        JsonValueKind.False => "false",
                        _ => inner.GetRawText(),
                    };
                }
            }
        }
        return new AccessibleNode
        {
            Key = id.GetInt32().ToString(CultureInfo.InvariantCulture),
            Role = role,
            Name = ignored ? null : (node.TryGetProperty("name", out var n) && n.TryGetProperty("value", out var nv) ? nv.GetString() ?? "" : ""),
            Description = ignored ? null : (node.TryGetProperty("description", out var d) && d.TryGetProperty("value", out var dv) ? dv.GetString() ?? "" : ""),
            Properties = properties,
        };
    }

    private static DomNode BuildNode(JsonElement json)
    {
        int type = json.GetProperty("nodeType").GetInt32();
        var node = new DomNode
        {
            Key = json.GetProperty("backendNodeId").GetInt32().ToString(CultureInfo.InvariantCulture),
            ProtocolNodeId = json.GetProperty("nodeId").GetInt32(),
            NodeType = type,
            LocalName = type == 1 ? (json.TryGetProperty("localName", out var l) ? l.GetString() : null) : null,
            NamespaceUri = null,
            NodeValue = type == 3 || type == 8 ? (json.TryGetProperty("nodeValue", out var v) ? v.GetString() : "") : null,
        };
        if (json.TryGetProperty("attributes", out var attributes))
        {
            var flat = attributes.EnumerateArray().Select(a => a.GetString()).ToArray();
            for (int i = 0; i + 1 < flat.Length; i += 2)
            {
                node.AddAttribute(flat[i], flat[i + 1]);
            }
        }
        if (json.TryGetProperty("children", out var children))
        {
            foreach (var child in children.EnumerateArray())
            {
                node.AddChild(BuildNode(child));
            }
        }
        if (json.TryGetProperty("shadowRoots", out var shadows))
        {
            foreach (var shadow in shadows.EnumerateArray())
            {
                // Only open shadow roots are reachable, as for the page's own code; user-agent roots are the browser's.
                if (shadow.TryGetProperty("shadowRootType", out var kind) && kind.GetString() == "open")
                {
                    node.SetShadowRoot(BuildNode(shadow));
                }
            }
        }
        return node;
    }

    private static ElementBox BoxOf(List<double[]> rects)
    {
        if (rects.Count == 0)
        {
            return null;
        }
        double left = rects.Min(r => r[0]);
        double top = rects.Min(r => r[1]);
        double right = rects.Max(r => r[0] + r[2]);
        double bottom = rects.Max(r => r[1] + r[3]);
        return new ElementBox { X = left, Y = top, Width = right - left, Height = bottom - top, Rects = rects };
    }
}
