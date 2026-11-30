using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Internal;

namespace CodeBrix.WebPlatform.PlayTest.Protocols.BiDi;

/// <summary>
/// The element half of the BiDi back end (phase 4). Protocol first: the DOM comes from the node serialisation of the
/// document, CSS and role queries from <c>browsingContext.locateNodes</c>. What BiDi cannot answer (boxes, styles,
/// hit tests, live form state, rendered text, scrolling, focus, choosing options, setting a date, inserting text)
/// is answered by a catalogue function (Internal/InjectedFunctions.cs) sent through <see cref="CallCatalogueAsync"/>,
/// the only place this back end sends script of the library's own.
/// </summary>
internal sealed partial class BiDiBackend
{
    private const string SandboxName = "codebrix-playtest";

    /// <inheritdoc/>
    public async Task<DomSnapshot> GetDomSnapshotAsync(BackendPage page, CancellationToken cancellationToken)
    {
        EnsureOpen(page);
        var result = await Connected().SendAsync("browsingContext.locateNodes", new JsonObject
        {
            ["context"] = page.Id,
            ["locator"] = new JsonObject { ["type"] = "xpath", ["value"] = "/" },
            ["serializationOptions"] = new JsonObject { ["maxDomDepth"] = null, ["includeShadowTree"] = "open" },
        }, null, cancellationToken).ConfigureAwait(false);
        var nodes = result.GetProperty("nodes");
        if (nodes.GetArrayLength() == 0)
        {
            throw new StaleElementException("The page has no document yet.");
        }
        return new DomSnapshot(BuildNode(nodes[0]));
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<DomNode>> QuerySelectorAllAsync(BackendPage page, DomSnapshot snapshot, string selector, CancellationToken cancellationToken)
    {
        EnsureOpen(page);
        var found = new List<DomNode>();
        try
        {
            await LocateIntoAsync(page, snapshot, new JsonObject { ["type"] = "css", ["value"] = selector }, null, found, cancellationToken).ConfigureAwait(false);
            if (snapshot.ShadowRoots.Count > 0)
            {
                await LocateIntoAsync(page, snapshot, new JsonObject { ["type"] = "css", ["value"] = selector }, snapshot.ShadowRoots, found, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (ProtocolErrorException ex) when (string.Equals(ex.Code, "invalid selector", StringComparison.Ordinal))
        {
            throw new PlayTestException("\"" + selector + "\" is not a valid CSS selector (" + ex.ProtocolMessage + ").", ex);
        }
        return found;
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<AccessibleNode>> FindByRoleAsync(BackendPage page, DomSnapshot snapshot, string role, CancellationToken cancellationToken)
    {
        EnsureOpen(page);
        var found = new List<DomNode>();
        var locator = new JsonObject { ["type"] = "accessibility", ["value"] = new JsonObject { ["role"] = FirefoxRole(role) } };
        await LocateIntoAsync(page, snapshot, locator, null, found, cancellationToken).ConfigureAwait(false);
        if (snapshot.ShadowRoots.Count > 0)
        {
            await LocateIntoAsync(page, snapshot, locator.DeepClone().AsObject(), snapshot.ShadowRoots, found, cancellationToken).ConfigureAwait(false);
        }
        // The accessibility locator answers which elements have the role; it cannot say their names (phase 1).
        return found.Distinct().Select(n => new AccessibleNode { Key = n.Key, Role = role }).ToList();
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyCollection<string>> ConfirmAccessibleNameAsync(BackendPage page, DomSnapshot snapshot, string role, string name, CancellationToken cancellationToken)
    {
        EnsureOpen(page);
        var value = new JsonObject { ["name"] = name };
        if (role != null)
        {
            value["role"] = FirefoxRole(role);
        }
        var found = new List<DomNode>();
        await LocateIntoAsync(page, snapshot, new JsonObject { ["type"] = "accessibility", ["value"] = value }, null, found, cancellationToken).ConfigureAwait(false);
        if (snapshot.ShadowRoots.Count > 0)
        {
            await LocateIntoAsync(page, snapshot, new JsonObject { ["type"] = "accessibility", ["value"] = value.DeepClone() }, snapshot.ShadowRoots, found, cancellationToken).ConfigureAwait(false);
        }
        return found.Select(n => n.Key).ToHashSet(StringComparer.Ordinal);
    }

    /// <inheritdoc/>
    public Task<AccessibleNode> GetAccessibleNodeAsync(BackendElement element, CancellationToken cancellationToken)
    {
        Capabilities.Require(Capability.AccessibleNameAndRole);
        return Task.FromResult<AccessibleNode>(null);
    }

    /// <inheritdoc/>
    public async Task<ElementBox> GetBoxAsync(BackendElement element, CancellationToken cancellationToken)
    {
        var box = RemoteValues.ToPlainJson(await CallCatalogueAsync(element.Page, CatalogueFunction.ElementBox, element, Array.Empty<JsonNode>(), cancellationToken).ConfigureAwait(false)) as JsonArray;
        if (box == null || box.Count < 5)
        {
            return null;
        }
        var rects = new List<double[]>();
        foreach (var rect in box[4].AsArray())
        {
            var r = rect.AsArray();
            rects.Add(new[] { Number(r[0]), Number(r[1]), Number(r[2]), Number(r[3]) });
        }
        if (rects.Count == 0)
        {
            // Not rendered (display: none): no boxes at all.
            return null;
        }
        return new ElementBox { X = Number(box[0]), Y = Number(box[1]), Width = Number(box[2]), Height = Number(box[3]), Rects = rects };
    }

    /// <inheritdoc/>
    public async Task<(double Left, double Top)> GetBorderAsync(BackendElement element, CancellationToken cancellationToken)
    {
        var values = await GetComputedStyleAsync(element, new[] { "border-left-width", "border-top-width" }, cancellationToken).ConfigureAwait(false);
        return (Pixels(values[0]), Pixels(values[1]));
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<string>> GetComputedStyleAsync(BackendElement element, IReadOnlyList<string> names, CancellationToken cancellationToken, string pseudo = null)
    {
        var array = new JsonArray();
        foreach (var name in names)
        {
            array.Add(name);
        }
        var values = RemoteValues.ToPlainJson(await CallCatalogueAsync(element.Page, CatalogueFunction.ComputedStyle, element, new JsonNode[] { array, pseudo == null ? null : JsonValue.Create(pseudo) }, cancellationToken).ConfigureAwait(false)) as JsonArray;
        return values == null ? names.Select(_ => "").ToList() : values.Select(v => v?.GetValue<string>() ?? "").ToList();
    }

    /// <inheritdoc/>
    public async Task<ElementLiveState> GetLiveStateAsync(BackendElement element, CancellationToken cancellationToken)
    {
        var state = await StateAsync(element, cancellationToken).ConfigureAwait(false);
        return new ElementLiveState
        {
            Value = state["value"] is JsonValue value && value.TryGetValue<string>(out var text) ? text : null,
            Checked = Bool(state["checked"]),
            Indeterminate = Bool(state["indeterminate"]),
            SelectedValues = state["selected"] is JsonArray selected ? selected.Select(v => v?.GetValue<string>() ?? "").ToList() : null,
        };
    }

    /// <inheritdoc/>
    public async Task<bool> IsFocusedAsync(BackendElement element, CancellationToken cancellationToken)
        => Bool((await StateAsync(element, cancellationToken).ConfigureAwait(false))["focused"]) == true;

    /// <inheritdoc/>
    public async Task<JsonElement?> GetPropertyAsync(BackendElement element, string name, CancellationToken cancellationToken)
    {
        // BiDi serialises attributes, not properties; elementState answers these three, nothing else is readable.
        if (name != "value" && name != "checked" && name != "indeterminate")
        {
            Capabilities.Require(Capability.ElementProperties);
        }
        var state = await StateAsync(element, cancellationToken).ConfigureAwait(false);
        var node = state[name];
        if (node == null)
        {
            return null;
        }
        using var document = JsonDocument.Parse(node.ToJsonString());
        return document.RootElement.Clone();
    }

    /// <inheritdoc/>
    public async Task<string> HitTestAsync(BackendElement element, DomSnapshot snapshot, double x, double y, CancellationToken cancellationToken)
    {
        var hit = await CallCatalogueAsync(element.Page, CatalogueFunction.HitTest, element, new JsonNode[] { JsonValue.Create(x), JsonValue.Create(y) }, cancellationToken).ConfigureAwait(false);
        var type = RemoteValues.TypeOf(hit);
        if (type == null || type == "null" || type == "undefined")
        {
            return null;
        }
        if (hit.TryGetProperty("sharedId", out var shared))
        {
            var node = snapshot?.Find(shared.GetString());
            if (node != null)
            {
                return node.Describe();
            }
        }
        if (hit.TryGetProperty("value", out var value) && value.TryGetProperty("localName", out var localName))
        {
            return "<" + localName.GetString() + ">";
        }
        return "an element";
    }

    /// <inheritdoc/>
    public Task ScrollIntoViewAsync(BackendElement element, CancellationToken cancellationToken)
        => CallCatalogueAsync(element.Page, CatalogueFunction.ScrollIntoView, element, Array.Empty<JsonNode>(), cancellationToken);

    /// <inheritdoc/>
    public Task FocusAsync(BackendElement element, CancellationToken cancellationToken)
        => CallCatalogueAsync(element.Page, CatalogueFunction.FocusElement, element, Array.Empty<JsonNode>(), cancellationToken);

    /// <inheritdoc/>
    public async Task<string> GetInnerTextAsync(BackendElement element, CancellationToken cancellationToken)
        => RemoteValues.ToPlainJson(await CallCatalogueAsync(element.Page, CatalogueFunction.ElementText, element, new JsonNode[] { JsonValue.Create("innerText") }, cancellationToken).ConfigureAwait(false))?.GetValue<string>() ?? "";

    /// <inheritdoc/>
    public async Task<string> GetInnerHtmlAsync(BackendElement element, CancellationToken cancellationToken)
        => RemoteValues.ToPlainJson(await CallCatalogueAsync(element.Page, CatalogueFunction.ElementText, element, new JsonNode[] { JsonValue.Create("innerHTML") }, cancellationToken).ConfigureAwait(false))?.GetValue<string>() ?? "";

    /// <inheritdoc/>
    public async Task<string> GetContentAsync(BackendPage page, CancellationToken cancellationToken)
    {
        // The doctype and the root element's tag come from the node serialisation; its inner markup from elementText.
        var snapshot = await GetDomSnapshotAsync(page, cancellationToken).ConfigureAwait(false);
        var content = new StringBuilder();
        foreach (var child in snapshot.Document.Children)
        {
            if (child.NodeType == 10)
            {
                content.Append("<!DOCTYPE html>");
            }
            else if (child.IsElement)
            {
                content.Append('<').Append(child.LocalName);
                foreach (var attribute in child.Attributes)
                {
                    content.Append(' ').Append(attribute.Key).Append("=\"").Append(attribute.Value.Replace("&", "&amp;").Replace("\"", "&quot;").Replace(" ", "&nbsp;")).Append('"');
                }
                content.Append('>');
                content.Append(await GetInnerHtmlAsync(new BackendElement(page, child), cancellationToken).ConfigureAwait(false));
                content.Append("</").Append(child.LocalName).Append('>');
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
        var chosen = RemoteValues.ToPlainJson(await CallCatalogueAsync(element.Page, CatalogueFunction.SelectOptions, element, new JsonNode[] { array }, cancellationToken).ConfigureAwait(false)) as JsonArray;
        return chosen == null ? new List<string>() : chosen.Select(v => v?.GetValue<string>() ?? "").ToList();
    }

    /// <inheritdoc/>
    public async Task<string> SetInputValueAsync(BackendElement element, string value, CancellationToken cancellationToken)
        => RemoteValues.ToPlainJson(await CallCatalogueAsync(element.Page, CatalogueFunction.SetInputValue, element, new JsonNode[] { JsonValue.Create(value) }, cancellationToken).ConfigureAwait(false))?.GetValue<string>() ?? "";

    /// <inheritdoc/>
    public async Task<BackendEvaluation> EvaluateOnElementsAsync(BackendPage page, IReadOnlyList<BackendElement> elements, bool asArray, string expression, JsonElement? argument, CancellationToken cancellationToken)
    {
        // The DEVELOPER's own script (plan 5.4), in the page realm; the elements go by reference (BiDi can pass an
        // array of references, so no script of ours is needed here).
        EnsureOpen(page);
        var connected = Connected();
        var evaluated = await connected.Script.EvaluateAsync(page.Id, expression, cancellationToken).ConfigureAwait(false);
        if (IsException(evaluated, out var error))
        {
            return new BackendEvaluation { PageError = error };
        }
        var value = evaluated.GetProperty("result");
        if (RemoteValues.TypeOf(value) != "function")
        {
            return new BackendEvaluation { RemoteValue = value.Clone() };
        }
        JsonNode first;
        if (asArray)
        {
            var items = new JsonArray();
            foreach (var element in elements)
            {
                items.Add(new JsonObject { ["sharedId"] = element.Key });
            }
            first = new JsonObject { ["type"] = "array", ["value"] = items };
        }
        else
        {
            first = new JsonObject { ["sharedId"] = elements[0].Key };
        }
        var arguments = new JsonArray { first };
        if (argument != null)
        {
            arguments.Add(RemoteValues.ToLocalValue(argument.Value));
        }
        JsonElement called;
        try
        {
            called = await connected.SendAsync("script.callFunction", new JsonObject
            {
                ["functionDeclaration"] = expression.Trim(),
                ["target"] = new JsonObject { ["context"] = page.Id },
                ["arguments"] = arguments,
                ["awaitPromise"] = true,
                ["resultOwnership"] = "none",
                ["userActivation"] = true,
                ["serializationOptions"] = new JsonObject { ["maxDomDepth"] = 0, ["includeShadowTree"] = "none" },
            }, System.Threading.Timeout.InfiniteTimeSpan, cancellationToken).ConfigureAwait(false);
        }
        catch (ProtocolErrorException ex) when (StaleElementException.IsNodeGone(ex))
        {
            throw new StaleElementException("The element is no longer attached to the page.", ex);
        }
        if (IsException(called, out error))
        {
            return new BackendEvaluation { PageError = error };
        }
        return new BackendEvaluation { RemoteValue = called.GetProperty("result").Clone() };
    }

    /// <summary>
    /// THE ONE PLACE the BiDi back end sends script of the library's own: a catalogue entry, by name, as the function
    /// declaration of <c>script.callFunction</c> in the page's sandbox realm, with the element by shared id as its
    /// first argument. Returns the remote value.
    /// </summary>
    private async Task<JsonElement> CallCatalogueAsync(BackendPage page, CatalogueFunction function, BackendElement element, IReadOnlyList<JsonNode> arguments, CancellationToken cancellationToken)
    {
        var entry = InjectedFunctions.Get(function);
        if ((entry.BackEnds & CatalogueBackEnds.Firefox) == 0)
        {
            throw new InvalidOperationException("The catalogue function " + entry.Name + " is not approved for Firefox.");
        }
        EnsureOpen(page);
        var callArguments = new JsonArray();
        if (element != null)
        {
            callArguments.Add(new JsonObject { ["sharedId"] = element.Key });
        }
        foreach (var argument in arguments)
        {
            using var document = JsonDocument.Parse(argument?.ToJsonString() ?? "null");
            callArguments.Add(RemoteValues.ToLocalValue(document.RootElement));
        }
        JsonElement result;
        try
        {
            result = await Connected().SendAsync("script.callFunction", new JsonObject
            {
                ["functionDeclaration"] = entry.Code,
                ["target"] = new JsonObject { ["context"] = page.Id, ["sandbox"] = SandboxName },
                ["arguments"] = callArguments,
                ["awaitPromise"] = true,
                ["resultOwnership"] = "none",
                ["serializationOptions"] = new JsonObject { ["maxDomDepth"] = 0, ["includeShadowTree"] = "none" },
            }, null, cancellationToken).ConfigureAwait(false);
        }
        catch (ProtocolErrorException ex) when (StaleElementException.IsNodeGone(ex))
        {
            throw new StaleElementException("The element " + element?.Node.Describe() + " is no longer attached to the page.", ex);
        }
        if (IsException(result, out var error))
        {
            if (error.Contains("dead object", StringComparison.OrdinalIgnoreCase) || error.Contains("not connected", StringComparison.OrdinalIgnoreCase))
            {
                throw new StaleElementException("The element is no longer attached to the page.");
            }
            throw new PlayTestException("The page refused " + entry.Name + ": " + error);
        }
        return result.GetProperty("result").Clone();
    }

    private async Task<JsonObject> StateAsync(BackendElement element, CancellationToken cancellationToken)
        => RemoteValues.ToPlainJson(await CallCatalogueAsync(element.Page, CatalogueFunction.ElementState, element, Array.Empty<JsonNode>(), cancellationToken).ConfigureAwait(false)) as JsonObject
           ?? new JsonObject();

    private async Task LocateIntoAsync(BackendPage page, DomSnapshot snapshot, JsonObject locator, IReadOnlyList<DomNode> startNodes, List<DomNode> found, CancellationToken cancellationToken)
    {
        var parameters = new JsonObject
        {
            ["context"] = page.Id,
            ["locator"] = locator,
            ["serializationOptions"] = new JsonObject { ["maxDomDepth"] = 0, ["includeShadowTree"] = "none" },
        };
        if (startNodes != null)
        {
            var starts = new JsonArray();
            foreach (var node in startNodes)
            {
                starts.Add(new JsonObject { ["sharedId"] = node.Key });
            }
            parameters["startNodes"] = starts;
        }
        JsonElement result;
        try
        {
            result = await Connected().SendAsync("browsingContext.locateNodes", parameters, null, cancellationToken).ConfigureAwait(false);
        }
        catch (ProtocolErrorException ex) when (StaleElementException.IsNodeGone(ex))
        {
            throw new StaleElementException("The page changed while it was searched.", ex);
        }
        foreach (var node in result.GetProperty("nodes").EnumerateArray())
        {
            if (node.TryGetProperty("sharedId", out var shared))
            {
                var found1 = snapshot.Find(shared.GetString());
                if (found1 != null && found1.IsElement)
                {
                    found.Add(found1);
                }
            }
        }
    }

    private static string FirefoxRole(string role) => role == "img" ? "image" : role;

    private static DomNode BuildNode(JsonElement json)
    {
        var value = json.TryGetProperty("value", out var v) ? v : default;
        int type = value.ValueKind == JsonValueKind.Object && value.TryGetProperty("nodeType", out var t) ? t.GetInt32() : 0;
        var node = new DomNode
        {
            Key = json.TryGetProperty("sharedId", out var shared) ? shared.GetString() : null,
            NodeType = type,
            LocalName = type == 1 && value.TryGetProperty("localName", out var l) ? l.GetString() : null,
            NamespaceUri = value.ValueKind == JsonValueKind.Object && value.TryGetProperty("namespaceURI", out var ns) ? ns.GetString() : null,
            NodeValue = (type == 3 || type == 8) && value.TryGetProperty("nodeValue", out var nv) ? nv.GetString() : null,
        };
        if (value.ValueKind != JsonValueKind.Object)
        {
            return node;
        }
        if (value.TryGetProperty("attributes", out var attributes) && attributes.ValueKind == JsonValueKind.Object)
        {
            foreach (var attribute in attributes.EnumerateObject())
            {
                node.AddAttribute(attribute.Name, attribute.Value.GetString());
            }
        }
        if (value.TryGetProperty("children", out var children) && children.ValueKind == JsonValueKind.Array)
        {
            foreach (var child in children.EnumerateArray())
            {
                node.AddChild(BuildNode(child));
            }
        }
        if (value.TryGetProperty("shadowRoot", out var shadow) && shadow.ValueKind == JsonValueKind.Object)
        {
            var shadowValue = shadow.TryGetProperty("value", out var sv) ? sv : default;
            bool open = shadowValue.ValueKind != JsonValueKind.Object || !shadowValue.TryGetProperty("mode", out var mode) || mode.GetString() == "open";
            if (open)
            {
                node.SetShadowRoot(BuildNode(shadow));
            }
        }
        return node;
    }

    private static double Number(JsonNode node) => node == null ? 0 : node.GetValue<double>();

    private static bool? Bool(JsonNode node) => node is JsonValue value && value.TryGetValue<bool>(out var b) ? b : null;

    private static double Pixels(string value)
        => value != null && value.EndsWith("px", StringComparison.Ordinal)
           && double.TryParse(value.AsSpan(0, value.Length - 2), NumberStyles.Float, CultureInfo.InvariantCulture, out var px) ? px : 0;
}
