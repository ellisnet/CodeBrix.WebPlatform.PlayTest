using System.Collections.Generic;

namespace CodeBrix.WebPlatform.PlayTest.Protocols.BiDi;

/// <summary>What <c>session.new</c> reported about the session and the browser.</summary>
internal sealed class BiDiSessionInfo
{
    /// <summary>The session id.</summary>
    public string SessionId { get; set; }

    /// <summary>"firefox".</summary>
    public string BrowserName { get; set; }

    /// <summary>The browser version, such as "161.0".</summary>
    public string BrowserVersion { get; set; }

    /// <summary>The user agent.</summary>
    public string UserAgent { get; set; }

    /// <summary>The browser's main process id (Firefox's <c>moz:processID</c>), or 0.</summary>
    public int ProcessId { get; set; }
}

/// <summary>The result of <c>browsingContext.navigate</c>.</summary>
internal sealed class BiDiNavigateResult
{
    /// <summary>The navigation id (null for a fragment navigation).</summary>
    public string Navigation { get; set; }

    /// <summary>The URL navigated to.</summary>
    public string Url { get; set; }
}

/// <summary><c>browsingContext.Info</c> from <c>browsingContext.getTree</c>.</summary>
internal sealed class BiDiBrowsingContextInfo
{
    /// <summary>The browsing context id (a tab or a frame).</summary>
    public string Context { get; set; }

    /// <summary>The current URL.</summary>
    public string Url { get; set; }

    /// <summary>The user context the browsing context lives in.</summary>
    public string UserContext { get; set; }

    /// <summary>The parent context (frames), or null for a top-level one.</summary>
    public string Parent { get; set; }

    /// <summary>The context that opened this one (popups), or null.</summary>
    public string OriginalOpener { get; set; }

    /// <summary>Child contexts (frames), to the depth asked for.</summary>
    public List<BiDiBrowsingContextInfo> Children { get; set; }
}

/// <summary>A serialised DOM node (<c>script.NodeRemoteValue</c>).</summary>
internal sealed class BiDiNode
{
    /// <summary>"node".</summary>
    public string Type { get; set; }

    /// <summary>The node's id, stable for the document; the handle for later calls on it.</summary>
    public string SharedId { get; set; }

    /// <summary>The node's properties.</summary>
    public BiDiNodeProperties Value { get; set; }
}

/// <summary><c>script.NodeProperties</c>.</summary>
internal sealed class BiDiNodeProperties
{
    /// <summary>1 element, 3 text, 9 document, 11 fragment, ...</summary>
    public int NodeType { get; set; }

    /// <summary>The element's namespace (http://www.w3.org/1999/xhtml for HTML elements).</summary>
    public string NamespaceUri { get; set; }

    /// <summary>The element's local name.</summary>
    public string LocalName { get; set; }

    /// <summary>The value of a text node.</summary>
    public string NodeValue { get; set; }

    /// <summary>The number of children.</summary>
    public int ChildNodeCount { get; set; }

    /// <summary>Children, to the serialisation depth asked for.</summary>
    public List<BiDiNode> Children { get; set; }

    /// <summary>Attribute values (never live properties).</summary>
    public Dictionary<string, string> Attributes { get; set; }
}
