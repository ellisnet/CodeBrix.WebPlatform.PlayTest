using System;
using System.Threading;
using System.Threading.Tasks;

namespace CodeBrix.WebPlatform.PlayTest.Protocols.Chromium;

/// <summary>Typed <c>Browser</c> commands (browser session only).</summary>
internal readonly struct ChromiumBrowserDomain
{
    private readonly ChromiumSession session;

    /// <summary>Wraps a session.</summary>
    public ChromiumBrowserDomain(ChromiumSession session)
    {
        this.session = session;
    }

    /// <summary><c>Browser.getVersion</c>.</summary>
    public Task<ChromiumBrowserVersion> GetVersionAsync(CancellationToken cancellationToken)
        => session.SendAsync<ChromiumBrowserVersion>("Browser.getVersion", null, null, cancellationToken);

    /// <summary><c>Browser.close</c>: the graceful way to end the browser (it answers, then exits).</summary>
    public Task CloseAsync(TimeSpan timeout, CancellationToken cancellationToken)
        => session.SendAsync("Browser.close", null, timeout, cancellationToken);
}
