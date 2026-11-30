using System.Collections.Generic;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Internal;

namespace CodeBrix.WebPlatform.PlayTest.Protocols.Chromium;

/// <summary>Typed <c>DOM</c> commands.</summary>
internal readonly struct ChromiumDomDomain
{
    private readonly ChromiumSession session;

    /// <summary>Wraps a session.</summary>
    public ChromiumDomDomain(ChromiumSession session)
    {
        this.session = session;
    }

    /// <summary><c>DOM.getDocument</c>: the document node (fresh node ids for this document).</summary>
    public async Task<ChromiumDomNode> GetDocumentAsync(int depth, bool pierce, CancellationToken cancellationToken)
    {
        var result = await session.SendAsync("DOM.getDocument", new { depth, pierce }, null, cancellationToken).ConfigureAwait(false);
        return JsonSerializer.Deserialize<ChromiumDomNode>(result.GetProperty("root"), JsonDefaults.Protocol);
    }

    /// <summary><c>DOM.querySelector</c>; returns 0 when nothing matches.</summary>
    public async Task<int> QuerySelectorAsync(int nodeId, string selector, CancellationToken cancellationToken)
    {
        var result = await session.SendAsync("DOM.querySelector", new { nodeId, selector }, null, cancellationToken).ConfigureAwait(false);
        return result.GetProperty("nodeId").GetInt32();
    }

    /// <summary><c>DOM.querySelectorAll</c>; node ids in document order.</summary>
    public async Task<IReadOnlyList<int>> QuerySelectorAllAsync(int nodeId, string selector, CancellationToken cancellationToken)
    {
        var result = await session.SendAsync("DOM.querySelectorAll", new { nodeId, selector }, null, cancellationToken).ConfigureAwait(false);
        var ids = new List<int>();
        foreach (var id in result.GetProperty("nodeIds").EnumerateArray())
        {
            ids.Add(id.GetInt32());
        }
        return ids;
    }

    /// <summary><c>DOM.describeNode</c> with children to <paramref name="depth"/>.</summary>
    public async Task<ChromiumDomNode> DescribeNodeAsync(int nodeId, int depth, CancellationToken cancellationToken)
    {
        var result = await session.SendAsync("DOM.describeNode", new { nodeId, depth }, null, cancellationToken).ConfigureAwait(false);
        return JsonSerializer.Deserialize<ChromiumDomNode>(result.GetProperty("node"), JsonDefaults.Protocol);
    }
}
