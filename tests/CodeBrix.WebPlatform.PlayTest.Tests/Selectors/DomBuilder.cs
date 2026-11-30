using System.Collections.Generic;
using CodeBrix.WebPlatform.PlayTest.Protocols;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Selectors;

/// <summary>Builds small DOM snapshots for the rule tests (no browser).</summary>
internal static class DomBuilder
{
    private static int next;

    /// <summary>An element with attributes (name, value pairs) and children (nodes, or strings for text nodes).</summary>
    public static DomNode E(string localName, string[] attributes, params object[] children)
    {
        var node = new DomNode { Key = "n" + System.Threading.Interlocked.Increment(ref next), NodeType = 1, LocalName = localName };
        for (int i = 0; attributes != null && i + 1 < attributes.Length; i += 2)
        {
            node.AddAttribute(attributes[i], attributes[i + 1]);
        }
        foreach (var child in children)
        {
            node.AddChild(child as DomNode ?? T((string)child));
        }
        return node;
    }

    /// <summary>A text node.</summary>
    public static DomNode T(string text) => new DomNode { Key = "t" + System.Threading.Interlocked.Increment(ref next), NodeType = 3, NodeValue = text };

    /// <summary>Attribute pairs.</summary>
    public static string[] A(params string[] pairs) => pairs;

    /// <summary>A snapshot whose document holds an html element with a body holding the given nodes.</summary>
    public static DomSnapshot Page(params DomNode[] bodyChildren)
    {
        var document = new DomNode { Key = "doc", NodeType = 9 };
        var body = E("body", null);
        foreach (var child in bodyChildren)
        {
            body.AddChild(child);
        }
        document.AddChild(E("html", null, E("head", null), body));
        return new DomSnapshot(document);
    }

    /// <summary>The element with a test id (data-testid) in a snapshot.</summary>
    public static DomNode ById(DomSnapshot snapshot, string testId)
    {
        foreach (var element in snapshot.Document.DescendantElements())
        {
            if (element.GetAttribute("data-testid") == testId)
            {
                return element;
            }
        }
        throw new KeyNotFoundException(testId);
    }
}
