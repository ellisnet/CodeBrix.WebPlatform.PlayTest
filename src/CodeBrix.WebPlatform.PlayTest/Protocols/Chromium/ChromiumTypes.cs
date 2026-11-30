using System.Collections.Generic;
using System.Text.Json;

namespace CodeBrix.WebPlatform.PlayTest.Protocols.Chromium;

/// <summary><c>Target.TargetInfo</c>.</summary>
internal sealed class ChromiumTargetInfo
{
    /// <summary>The target id (for a page, also its main frame id).</summary>
    public string TargetId { get; set; }

    /// <summary>"page", "iframe", "worker", "service_worker", "browser", "tab", ...</summary>
    public string Type { get; set; }

    /// <summary>The document title as the browser shows it (the URL when the document has none).</summary>
    public string Title { get; set; }

    /// <summary>The current URL.</summary>
    public string Url { get; set; }

    /// <summary>True when some client is attached.</summary>
    public bool Attached { get; set; }

    /// <summary>The target that opened this one (popups), or null.</summary>
    public string OpenerId { get; set; }

    /// <summary>The browser context the target lives in.</summary>
    public string BrowserContextId { get; set; }
}

/// <summary>A filter entry for <c>Target.setAutoAttach</c> / <c>setDiscoverTargets</c>.</summary>
internal sealed class ChromiumTargetFilter
{
    /// <summary>The target type the entry matches, or null for any.</summary>
    public string Type { get; set; }

    /// <summary>True to exclude matching targets.</summary>
    public bool? Exclude { get; set; }
}

/// <summary>The result of <c>Browser.getVersion</c>.</summary>
internal sealed class ChromiumBrowserVersion
{
    /// <summary>The protocol version, such as "1.3".</summary>
    public string ProtocolVersion { get; set; }

    /// <summary>The product, such as "HeadlessChrome/158.0.8127.88" or "Chrome/158.0.8127.88".</summary>
    public string Product { get; set; }

    /// <summary>The source revision.</summary>
    public string Revision { get; set; }

    /// <summary>The user agent.</summary>
    public string UserAgent { get; set; }

    /// <summary>The V8 version.</summary>
    public string JsVersion { get; set; }
}

/// <summary>The result of <c>Page.navigate</c>.</summary>
internal sealed class ChromiumNavigateResult
{
    /// <summary>The frame that navigated.</summary>
    public string FrameId { get; set; }

    /// <summary>The new document's loader id; absent for a same-document (fragment) navigation.</summary>
    public string LoaderId { get; set; }

    /// <summary>A network error such as "net::ERR_CONNECTION_REFUSED"; null when the navigation started.</summary>
    public string ErrorText { get; set; }
}

/// <summary><c>Runtime.RemoteObject</c> (the parts PlayTest reads).</summary>
internal sealed class ChromiumRemoteObject
{
    /// <summary>"object", "function", "undefined", "string", "number", "boolean", "symbol", "bigint".</summary>
    public string Type { get; set; }

    /// <summary>"node", "array", "error", "null", ... for objects.</summary>
    public string Subtype { get; set; }

    /// <summary>The class name for objects.</summary>
    public string ClassName { get; set; }

    /// <summary>The value, when returned by value.</summary>
    public JsonElement Value { get; set; }

    /// <summary>A text description.</summary>
    public string Description { get; set; }

    /// <summary>The remote reference, when not returned by value.</summary>
    public string ObjectId { get; set; }

    /// <summary>The deep (WebDriver BiDi-shaped) serialisation of the value, when it was asked for.</summary>
    public JsonElement DeepSerializedValue { get; set; }

    /// <summary>A value JSON cannot carry: NaN, Infinity, -Infinity, -0, or a bigint such as "12n".</summary>
    public string UnserializableValue { get; set; }
}

/// <summary><c>Runtime.ExceptionDetails</c> (the parts PlayTest reads).</summary>
internal sealed class ChromiumExceptionDetails
{
    /// <summary>The message text.</summary>
    public string Text { get; set; }

    /// <summary>The thrown value.</summary>
    public ChromiumRemoteObject Exception { get; set; }

    /// <summary>The line of the throw.</summary>
    public int LineNumber { get; set; }

    /// <summary>The column of the throw.</summary>
    public int ColumnNumber { get; set; }
}

/// <summary>The result of <c>Runtime.evaluate</c> and <c>Runtime.callFunctionOn</c>.</summary>
internal sealed class ChromiumEvaluateResult
{
    /// <summary>The value.</summary>
    public ChromiumRemoteObject Result { get; set; }

    /// <summary>Set when the expression threw.</summary>
    public ChromiumExceptionDetails ExceptionDetails { get; set; }
}

/// <summary><c>DOM.Node</c> (the parts PlayTest reads).</summary>
internal sealed class ChromiumDomNode
{
    /// <summary>The front-end node id (valid until the document changes).</summary>
    public int NodeId { get; set; }

    /// <summary>The stable backend node id (the bridge to the accessibility tree).</summary>
    public int BackendNodeId { get; set; }

    /// <summary>1 element, 3 text, 9 document, 11 fragment, ...</summary>
    public int NodeType { get; set; }

    /// <summary>The node name.</summary>
    public string NodeName { get; set; }

    /// <summary>The local name.</summary>
    public string LocalName { get; set; }

    /// <summary>The value of a text node.</summary>
    public string NodeValue { get; set; }

    /// <summary>The number of children.</summary>
    public int? ChildNodeCount { get; set; }

    /// <summary>Children, to the depth asked for.</summary>
    public List<ChromiumDomNode> Children { get; set; }

    /// <summary>The frame id, on a document node.</summary>
    public string FrameId { get; set; }

    /// <summary>The document URL, on a document node.</summary>
    public string DocumentUrl { get; set; }
}
