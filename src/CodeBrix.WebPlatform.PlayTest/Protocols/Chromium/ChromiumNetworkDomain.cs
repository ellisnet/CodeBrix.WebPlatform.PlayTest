using System.Threading;
using System.Threading.Tasks;

namespace CodeBrix.WebPlatform.PlayTest.Protocols.Chromium;

/// <summary>Typed <c>Network</c> commands (page sessions).</summary>
internal readonly struct ChromiumNetworkDomain
{
    private readonly ChromiumSession session;

    /// <summary>Wraps a session.</summary>
    public ChromiumNetworkDomain(ChromiumSession session)
    {
        this.session = session;
    }

    /// <summary><c>Network.enable</c>: request and response events (the document's HTTP status comes from these).</summary>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The work.</returns>
    public Task EnableAsync(CancellationToken cancellationToken)
        => session.SendAsync("Network.enable", null, null, cancellationToken);
}
