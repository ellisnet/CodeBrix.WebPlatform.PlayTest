using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;

namespace CodeBrix.WebPlatform.PlayTest.Protocols.Chromium;

/// <summary>
/// An element's innerText computed in C# from the layout tree of <c>DOMSnapshot.captureSnapshot</c> (the
/// rendered text of each text box, with the display and visibility of every node), following the rendered-text
/// collection rules of the HTML standard: text of hidden or unrendered nodes left out, one required line break
/// around block-level boxes, two around paragraphs, a line feed for <c>br</c>, a tab between table cells and a line
/// feed between table rows. An element that is not rendered gives its text content, as the browser does.
/// </summary>
internal static class ChromiumInnerText
{
    /// <summary>The computed styles requested from the snapshot, in this order.</summary>
    public static readonly string[] Styles = { "display", "visibility", "white-space" };

    /// <summary>Computes the innerText of the element with a backend node id, or null when it is not in the snapshot.</summary>
    /// <param name="snapshot">The <c>DOMSnapshot.captureSnapshot</c> result.</param>
    /// <param name="backendNodeId">The element.</param>
    /// <returns>The text, or null.</returns>
    public static string Compute(JsonElement snapshot, int backendNodeId)
    {
        var strings = new List<string>();
        foreach (var s in snapshot.GetProperty("strings").EnumerateArray())
        {
            strings.Add(s.GetString());
        }
        var documents = snapshot.GetProperty("documents");
        if (documents.GetArrayLength() == 0)
        {
            return null;
        }
        var document = documents[0];
        var nodes = document.GetProperty("nodes");
        var parents = Ints(nodes, "parentIndex");
        var types = Ints(nodes, "nodeType");
        var names = Ints(nodes, "nodeName");
        var values = Ints(nodes, "nodeValue");
        var ids = Ints(nodes, "backendNodeId");
        var children = new List<int>[parents.Length];
        for (int i = 0; i < parents.Length; i++)
        {
            children[i] = new List<int>();
            if (parents[i] >= 0)
            {
                children[parents[i]].Add(i);
            }
        }
        var layout = document.GetProperty("layout");
        var layoutNodes = Ints(layout, "nodeIndex");
        var layoutText = Ints(layout, "text");
        var layoutStyles = layout.GetProperty("styles");
        var boxes = new Dictionary<int, (string Display, string Visibility, string WhiteSpace, string Text)>();
        for (int i = 0; i < layoutNodes.Length; i++)
        {
            var style = layoutStyles[i];
            string Style(int index) => style.GetArrayLength() > index && style[index].GetInt32() >= 0 ? strings[style[index].GetInt32()] : "";
            boxes[layoutNodes[i]] = (Style(0), Style(1), Style(2), i < layoutText.Length && layoutText[i] >= 0 ? strings[layoutText[i]] : null);
        }
        int element = Array.IndexOf(ids, backendNodeId);
        if (element < 0)
        {
            return null;
        }
        string Name(int i) => names[i] >= 0 ? strings[names[i]] : "";
        if (!boxes.ContainsKey(element))
        {
            // Not being rendered: the element's text content.
            var text = new StringBuilder();
            void Collect(int i)
            {
                foreach (var child in children[i])
                {
                    if (types[child] == 3 && values[child] >= 0)
                    {
                        text.Append(strings[values[child]]);
                    }
                    else if (types[child] == 1)
                    {
                        Collect(child);
                    }
                }
            }
            Collect(element);
            return text.ToString();
        }

        var items = new List<object>();
        bool preserved = false;
        void Walk(int i)
        {
            if (types[i] == 3)
            {
                if (boxes.TryGetValue(i, out var textBox) && textBox.Text != null && textBox.Visibility == "visible")
                {
                    bool pre = textBox.WhiteSpace.StartsWith("pre", StringComparison.Ordinal) || textBox.WhiteSpace.StartsWith("break-spaces", StringComparison.Ordinal);
                    preserved |= pre;
                    items.Add(pre ? textBox.Text : Collapse(textBox.Text));
                }
                return;
            }
            if (types[i] != 1)
            {
                return;
            }
            var name = Name(i);
            if (name == "BR")
            {
                items.Add("\n");
                return;
            }
            boxes.TryGetValue(i, out var box);
            string display = box.Display ?? "";
            bool paragraph = name == "P" && box.Display != null;
            bool block = box.Display != null && IsBlockLevel(display);
            if (paragraph)
            {
                items.Add(2);
            }
            else if (block)
            {
                items.Add(1);
            }
            foreach (var child in children[i])
            {
                Walk(child);
            }
            if (display == "table-cell" && HasLaterSibling(i, "table-cell"))
            {
                items.Add("\t");
            }
            if (display == "table-row" && HasLaterSibling(i, "table-row"))
            {
                items.Add("\n");
            }
            if (paragraph)
            {
                items.Add(2);
            }
            else if (block)
            {
                items.Add(1);
            }
        }

        bool HasLaterSibling(int i, string display)
        {
            int parent = parents[i];
            if (parent < 0)
            {
                return false;
            }
            bool after = false;
            foreach (var sibling in children[parent])
            {
                if (sibling == i)
                {
                    after = true;
                    continue;
                }
                if (after && boxes.TryGetValue(sibling, out var b) && b.Display == display)
                {
                    return true;
                }
            }
            return false;
        }

        foreach (var child in children[element])
        {
            Walk(child);
        }

        // Required line breaks: none at the start or end, a run becomes the largest count of line feeds.
        var result = new StringBuilder();
        int pending = 0;
        foreach (var item in items)
        {
            if (item is int count)
            {
                pending = Math.Max(pending, count);
                continue;
            }
            var text = (string)item;
            if (text.Length == 0)
            {
                continue;
            }
            if (pending > 0 && result.Length > 0)
            {
                result.Append('\n', pending);
            }
            pending = 0;
            result.Append(text);
        }
        // Collapsible spaces at the ends of lines are not rendered.
        var lines = result.ToString().Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            lines[i] = preserved ? lines[i] : Collapse(lines[i]).Trim(' ');
        }
        return string.Join("\n", lines);
    }

    private static bool IsBlockLevel(string display)
        => display == "block" || display == "flow-root" || display == "flex" || display == "grid" || display == "list-item"
           || display == "table" || display == "table-caption" || display.StartsWith("block ", StringComparison.Ordinal);

    private static string Collapse(string text)
    {
        var builder = new StringBuilder(text.Length);
        bool space = false;
        foreach (var c in text)
        {
            if (c == ' ' || c == '\n' || c == '\t' || c == '\r' || c == '\f')
            {
                if (!space)
                {
                    builder.Append(' ');
                }
                space = true;
                continue;
            }
            space = false;
            builder.Append(c);
        }
        return builder.ToString();
    }

    private static int[] Ints(JsonElement parent, string name)
    {
        if (!parent.TryGetProperty(name, out var array) || array.ValueKind != JsonValueKind.Array)
        {
            return Array.Empty<int>();
        }
        var result = new int[array.GetArrayLength()];
        int i = 0;
        foreach (var value in array.EnumerateArray())
        {
            result[i++] = value.GetInt32();
        }
        return result;
    }
}
