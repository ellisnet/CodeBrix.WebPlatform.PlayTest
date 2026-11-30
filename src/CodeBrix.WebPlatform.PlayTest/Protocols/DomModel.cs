using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace CodeBrix.WebPlatform.PlayTest.Protocols;

/// <summary>
/// One node of a <see cref="DomSnapshot"/>: the page's DOM as the protocol reported it at one moment (plan 5.7:
/// plain data, shaped to become public later). Elements, text nodes, comments, the document, the doctype and
/// OPEN shadow roots are kept; user-agent and closed shadow roots, frame documents and template contents are not.
/// </summary>
internal sealed class DomNode
{
    private readonly List<KeyValuePair<string, string>> attributes = new List<KeyValuePair<string, string>>();
    private readonly List<DomNode> children = new List<DomNode>();

    /// <summary>The back end's stable identity of the node (Chromium backend node id as text, BiDi shared id).</summary>
    public string Key { get; init; }

    /// <summary>Chromium's node id within the snapshot's document request (0 for BiDi).</summary>
    public int ProtocolNodeId { get; init; }

    /// <summary>The DOM node type: 1 element, 3 text, 8 comment, 9 document, 10 doctype, 11 shadow root.</summary>
    public int NodeType { get; init; }

    /// <summary>The element's local name in lower case (HTML), or null for other nodes.</summary>
    public string LocalName { get; init; }

    /// <summary>The element's namespace, or null.</summary>
    public string NamespaceUri { get; init; }

    /// <summary>A text or comment node's value, or null.</summary>
    public string NodeValue { get; init; }

    /// <summary>The attributes in the order the protocol gave them.</summary>
    public IReadOnlyList<KeyValuePair<string, string>> Attributes => attributes;

    /// <summary>The child nodes (for a host element: its light children; the shadow root is <see cref="ShadowRoot"/>).</summary>
    public IReadOnlyList<DomNode> Children => children;

    /// <summary>The element's open shadow root, or null.</summary>
    public DomNode ShadowRoot { get; private set; }

    /// <summary>The parent node; for a shadow root, its host element; null for the document.</summary>
    public DomNode Parent { get; private set; }

    /// <summary>The position in tree order (a host's shadow tree comes right after the host, before its light children).</summary>
    public int Order { get; internal set; }

    /// <summary>True for an element.</summary>
    public bool IsElement => NodeType == 1;

    /// <summary>True for an open shadow root.</summary>
    public bool IsShadowRoot => NodeType == 11;

    /// <summary>The upper-case tag name of an element (the familiar nodeName of HTML elements), or "".</summary>
    public string TagName => IsElement ? (LocalName ?? "").ToUpperInvariant() : "";

    /// <summary>The parent element, crossing a shadow root to its host; null at the top.</summary>
    public DomNode ParentElementOrHost
    {
        get
        {
            var parent = Parent;
            while (parent != null && !parent.IsElement)
            {
                if (parent.NodeType == 9)
                {
                    return null;
                }
                parent = parent.Parent;
            }
            return parent;
        }
    }

    /// <summary>An attribute's value, or null when absent (names compare ignoring case).</summary>
    /// <param name="name">The attribute name.</param>
    /// <returns>The value, or null.</returns>
    public string GetAttribute(string name)
    {
        foreach (var attribute in attributes)
        {
            if (string.Equals(attribute.Key, name, StringComparison.OrdinalIgnoreCase))
            {
                return attribute.Value;
            }
        }
        return null;
    }

    /// <summary>True when the attribute is present.</summary>
    /// <param name="name">The attribute name.</param>
    /// <returns>True when present.</returns>
    public bool HasAttribute(string name) => GetAttribute(name) != null;

    /// <summary>True when <paramref name="other"/> is this node or inside it (crossing shadow roots to their hosts).</summary>
    /// <param name="other">The node.</param>
    /// <returns>True when contained.</returns>
    public bool ContainsComposed(DomNode other)
    {
        for (var node = other; node != null; node = node.Parent)
        {
            if (ReferenceEquals(node, this))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>True when <paramref name="other"/> is this node or inside it within the same tree (not crossing into a host's shadow tree from outside).</summary>
    /// <param name="other">The node.</param>
    /// <returns>True when contained.</returns>
    public bool Contains(DomNode other)
    {
        for (var node = other; node != null; node = node.Parent)
        {
            if (ReferenceEquals(node, this))
            {
                return true;
            }
            if (node.IsShadowRoot)
            {
                return false;
            }
        }
        return false;
    }

    /// <summary>The closest element (this one or an ancestor in the same tree) whose tag is one of <paramref name="tags"/>.</summary>
    /// <param name="tags">Upper-case tag names.</param>
    /// <returns>The element, or null.</returns>
    public DomNode Closest(params string[] tags)
    {
        for (var node = this; node != null && !node.IsShadowRoot && node.NodeType != 9; node = node.Parent)
        {
            if (node.IsElement && Array.IndexOf(tags, node.TagName) >= 0)
            {
                return node;
            }
        }
        return null;
    }

    /// <summary>Every element below this node in tree order, including open shadow trees (not this node).</summary>
    /// <returns>The elements.</returns>
    public IEnumerable<DomNode> DescendantElements()
    {
        var stack = new Stack<DomNode>();
        PushChildren(stack, this);
        while (stack.Count > 0)
        {
            var node = stack.Pop();
            if (node.IsElement)
            {
                yield return node;
            }
            PushChildren(stack, node);
        }
    }

    /// <summary>A short description for messages, such as <c>&lt;button data-testid="save"&gt;Save&lt;/button&gt;</c>.</summary>
    /// <returns>The description.</returns>
    public string Describe()
    {
        if (!IsElement)
        {
            return NodeType == 3 ? "#text \"" + Shorten(NodeValue ?? "", 40) + "\"" : "#node";
        }
        var text = new StringBuilder("<").Append(LocalName);
        int shown = 0;
        foreach (var attribute in attributes)
        {
            if (shown == 4 || attribute.Key == "class" || attribute.Key.StartsWith("data-dioxus", StringComparison.Ordinal) || attribute.Key == "style")
            {
                continue;
            }
            text.Append(' ').Append(attribute.Key);
            if (attribute.Value.Length > 0)
            {
                text.Append("=\"").Append(Shorten(attribute.Value, 40)).Append('"');
            }
            shown++;
        }
        text.Append('>');
        var content = new StringBuilder();
        AppendText(this, content);
        var inner = Normalize(content.ToString());
        if (inner.Length > 0)
        {
            text.Append(Shorten(inner, 50));
        }
        else if (children.Count > 0)
        {
            text.Append('…');
        }
        text.Append("</").Append(LocalName).Append('>');
        return text.ToString();
    }

    /// <inheritdoc/>
    public override string ToString() => Describe();

    internal void AddAttribute(string name, string value) => attributes.Add(new KeyValuePair<string, string>(name, value ?? ""));

    internal void AddChild(DomNode child)
    {
        child.Parent = this;
        children.Add(child);
    }

    internal void SetShadowRoot(DomNode root)
    {
        root.Parent = this;
        ShadowRoot = root;
    }

    private static void PushChildren(Stack<DomNode> stack, DomNode node)
    {
        // Pushed in reverse so the first child pops first; the shadow root comes before the light children.
        for (int i = node.children.Count - 1; i >= 0; i--)
        {
            stack.Push(node.children[i]);
        }
        if (node.ShadowRoot != null)
        {
            stack.Push(node.ShadowRoot);
        }
    }

    private static void AppendText(DomNode node, StringBuilder text)
    {
        foreach (var child in node.children)
        {
            if (child.NodeType == 3)
            {
                text.Append(child.NodeValue);
            }
            else if (child.IsElement)
            {
                AppendText(child, text);
            }
        }
    }

    private static string Normalize(string text)
    {
        var builder = new StringBuilder();
        bool space = false;
        foreach (var c in text)
        {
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

    private static string Shorten(string text, int length) => text.Length <= length ? text : text.Substring(0, length) + "…";
}

/// <summary>
/// The page's DOM at one moment, as the protocol reported it in one request (Chromium <c>DOM.getDocument</c> with
/// shadow roots, BiDi node serialisation of the document). The engine's locators match against it in C#.
/// </summary>
internal sealed class DomSnapshot
{
    private readonly Dictionary<string, DomNode> byKey = new Dictionary<string, DomNode>(StringComparer.Ordinal);
    private readonly Dictionary<int, DomNode> byNodeId = new Dictionary<int, DomNode>();
    private readonly List<DomNode> shadowRoots = new List<DomNode>();

    /// <summary>Creates a snapshot around its document node and numbers every node in tree order.</summary>
    /// <param name="document">The document node.</param>
    public DomSnapshot(DomNode document)
    {
        Document = document;
        int order = 0;
        var stack = new Stack<DomNode>();
        stack.Push(document);
        while (stack.Count > 0)
        {
            var node = stack.Pop();
            node.Order = order++;
            if (node.Key != null)
            {
                byKey[node.Key] = node;
            }
            if (node.ProtocolNodeId != 0)
            {
                byNodeId[node.ProtocolNodeId] = node;
            }
            if (node.IsShadowRoot)
            {
                shadowRoots.Add(node);
            }
            for (int i = node.Children.Count - 1; i >= 0; i--)
            {
                stack.Push(node.Children[i]);
            }
            if (node.ShadowRoot != null)
            {
                stack.Push(node.ShadowRoot);
            }
        }
    }

    /// <summary>The document node.</summary>
    public DomNode Document { get; }

    /// <summary>The open shadow roots, in tree order.</summary>
    public IReadOnlyList<DomNode> ShadowRoots => shadowRoots;

    /// <summary>The document's root element (html), or null.</summary>
    public DomNode DocumentElement
    {
        get
        {
            foreach (var child in Document.Children)
            {
                if (child.IsElement)
                {
                    return child;
                }
            }
            return null;
        }
    }

    /// <summary>The node with a back-end key, or null.</summary>
    /// <param name="key">The key.</param>
    /// <returns>The node, or null.</returns>
    public DomNode Find(string key) => key != null && byKey.TryGetValue(key, out var node) ? node : null;

    /// <summary>The node with a Chromium node id of this snapshot, or null.</summary>
    /// <param name="nodeId">The node id.</param>
    /// <returns>The node, or null.</returns>
    public DomNode FindByNodeId(int nodeId) => byNodeId.TryGetValue(nodeId, out var node) ? node : null;

    /// <summary>The first element (tree order, open shadow roots included) whose id attribute is <paramref name="id"/> within the tree of <paramref name="scope"/>.</summary>
    /// <param name="scope">A node of the tree (document or shadow root) to search.</param>
    /// <param name="id">The id.</param>
    /// <returns>The element, or null.</returns>
    public DomNode FindById(DomNode scope, string id)
    {
        var root = TreeRoot(scope);
        foreach (var element in ElementsOfTree(root))
        {
            if (string.Equals(element.GetAttribute("id"), id, StringComparison.Ordinal))
            {
                return element;
            }
        }
        return null;
    }

    /// <summary>The root of the node's tree: the document or the shadow root that holds it.</summary>
    /// <param name="node">The node.</param>
    /// <returns>The root.</returns>
    public static DomNode TreeRoot(DomNode node)
    {
        var current = node;
        while (current.Parent != null && !current.IsShadowRoot)
        {
            current = current.Parent;
        }
        return current;
    }

    /// <summary>The elements of one tree (document or shadow root), not entering nested shadow roots.</summary>
    /// <param name="root">The root.</param>
    /// <returns>The elements in tree order.</returns>
    public static IEnumerable<DomNode> ElementsOfTree(DomNode root)
    {
        var stack = new Stack<DomNode>();
        for (int i = root.Children.Count - 1; i >= 0; i--)
        {
            stack.Push(root.Children[i]);
        }
        while (stack.Count > 0)
        {
            var node = stack.Pop();
            if (node.IsElement)
            {
                yield return node;
            }
            for (int i = node.Children.Count - 1; i >= 0; i--)
            {
                stack.Push(node.Children[i]);
            }
        }
    }
}

/// <summary>An element the engine acts on: its page, its back-end key and the snapshot node it was found as.</summary>
internal sealed class BackendElement
{
    /// <summary>Creates the handle.</summary>
    /// <param name="page">The page (and through it the frame: version 1 searches the main frame only).</param>
    /// <param name="node">The node in the snapshot the element was resolved from.</param>
    public BackendElement(BackendPage page, DomNode node)
    {
        Page = page;
        Node = node;
        Key = node.Key;
        BackendNodeId = int.TryParse(node.Key, NumberStyles.Integer, CultureInfo.InvariantCulture, out var id) ? id : 0;
    }

    /// <summary>The page.</summary>
    public BackendPage Page { get; }

    /// <summary>The node as resolved.</summary>
    public DomNode Node { get; }

    /// <summary>The back end's key.</summary>
    public string Key { get; }

    /// <summary>Chromium's backend node id (0 for BiDi).</summary>
    public int BackendNodeId { get; }

    /// <inheritdoc/>
    public override string ToString() => Node.Describe();
}

/// <summary>An element's box in CSS pixels relative to the main frame's viewport, with its fragments.</summary>
internal sealed class ElementBox
{
    /// <summary>The left edge of the bounding box.</summary>
    public double X { get; init; }

    /// <summary>The top edge of the bounding box.</summary>
    public double Y { get; init; }

    /// <summary>The width of the bounding box.</summary>
    public double Width { get; init; }

    /// <summary>The height of the bounding box.</summary>
    public double Height { get; init; }

    /// <summary>The fragments (one per line box of an inline element), each as x, y, width, height.</summary>
    public IReadOnlyList<double[]> Rects { get; init; } = Array.Empty<double[]>();

    /// <summary>True when the box has an area.</summary>
    public bool HasArea => Width > 0 && Height > 0;

    /// <summary>True when another box has the same position and size (to a hundredth of a pixel).</summary>
    /// <param name="other">The other box.</param>
    /// <returns>True when equal.</returns>
    public bool SameAs(ElementBox other)
        => other != null && Math.Abs(X - other.X) < 0.01 && Math.Abs(Y - other.Y) < 0.01
           && Math.Abs(Width - other.Width) < 0.01 && Math.Abs(Height - other.Height) < 0.01;

    /// <inheritdoc/>
    public override string ToString()
        => string.Create(CultureInfo.InvariantCulture, $"{X:0.##},{Y:0.##} {Width:0.##}x{Height:0.##}");
}

/// <summary>An element's live form state: what the protocol's attributes do not carry.</summary>
internal sealed class ElementLiveState
{
    /// <summary>The value property (inputs, text areas, selects), or null when the element has none.</summary>
    public string Value { get; init; }

    /// <summary>The checked property of a checkbox or radio button, or null.</summary>
    public bool? Checked { get; init; }

    /// <summary>The indeterminate property of a checkbox, or null.</summary>
    public bool? Indeterminate { get; init; }

    /// <summary>The values of a select's chosen options, or null for other elements.</summary>
    public IReadOnlyList<string> SelectedValues { get; init; }
}

/// <summary>An element as the accessibility tree describes it.</summary>
internal sealed class AccessibleNode
{
    /// <summary>The element's back-end key.</summary>
    public string Key { get; init; }

    /// <summary>The browser's role (null when the back end cannot read it).</summary>
    public string Role { get; init; }

    /// <summary>The accessible name (null when the back end cannot read it).</summary>
    public string Name { get; init; }

    /// <summary>The accessible description (null when the back end cannot read it).</summary>
    public string Description { get; init; }

    /// <summary>The states and properties the browser reports (checked, pressed, expanded, selected, disabled, level, focused, ...), as text; null when the back end reports none.</summary>
    public IReadOnlyDictionary<string, string> Properties { get; init; }
}

/// <summary>A mouse event to dispatch, in viewport CSS pixels.</summary>
internal sealed class MouseInput
{
    /// <summary>"move", "down" or "up".</summary>
    public string Type { get; init; }

    /// <summary>The x coordinate.</summary>
    public double X { get; init; }

    /// <summary>The y coordinate.</summary>
    public double Y { get; init; }

    /// <summary>"none", "left", "right" or "middle".</summary>
    public string Button { get; init; } = "none";

    /// <summary>The buttons held, as the DOM's bit mask (1 left, 2 right, 4 middle).</summary>
    public int Buttons { get; init; }

    /// <summary>The click count of a down or up.</summary>
    public int ClickCount { get; init; }

    /// <summary>The modifiers held, as Chromium's bit mask (1 Alt, 2 Control, 4 Meta, 8 Shift).</summary>
    public int Modifiers { get; init; }
}

/// <summary>A key event to dispatch.</summary>
internal sealed class KeyInput
{
    /// <summary>True for a key down, false for a key up.</summary>
    public bool Down { get; init; }

    /// <summary>The key as the caller named it, with ControlOrMeta resolved (BiDi sends this).</summary>
    public string KeyName { get; init; }

    /// <summary>The DOM key value.</summary>
    public string Key { get; init; }

    /// <summary>The DOM code.</summary>
    public string Code { get; init; }

    /// <summary>The Windows virtual key code.</summary>
    public int KeyCode { get; init; }

    /// <summary>The text the key types ("" for none).</summary>
    public string Text { get; init; } = "";

    /// <summary>The key's location (0 standard, 1 left, 2 right, 3 numpad).</summary>
    public int Location { get; init; }

    /// <summary>The modifiers held, as Chromium's bit mask.</summary>
    public int Modifiers { get; init; }

    /// <summary>True when the key is already held (a repeat).</summary>
    public bool AutoRepeat { get; init; }

    /// <summary>Editing commands for the key (macOS shortcuts on Chromium), or empty.</summary>
    public IReadOnlyList<string> Commands { get; init; } = Array.Empty<string>();
}
