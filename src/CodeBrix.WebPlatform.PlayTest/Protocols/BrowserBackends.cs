using System.Threading;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Browsers;
using CodeBrix.WebPlatform.PlayTest.Protocols.BiDi;
using CodeBrix.WebPlatform.PlayTest.Protocols.Chromium;

namespace CodeBrix.WebPlatform.PlayTest.Protocols;

/// <summary>Finds and launches a browser and returns the back end for its protocol.</summary>
internal static class BrowserBackends
{
    /// <summary>Discovers, launches and connects a browser.</summary>
    /// <param name="browser">Chrome, Edge or Firefox.</param>
    /// <param name="options">The launch options; null for the defaults.</param>
    /// <param name="cancellationToken">Cancels the launch (anything started is torn down).</param>
    /// <returns>The ready back end.</returns>
    /// <exception cref="PlayTestException">The browser is not installed, or could not be started or reached.</exception>
    public static async Task<IBrowserBackend> LaunchAsync(Browser browser, BrowserLaunchOptions options = null, CancellationToken cancellationToken = default)
    {
        options ??= new BrowserLaunchOptions();
        var discovery = BrowserFinder.Find(browser, options.ExecutablePath);
        if (!discovery.Found)
        {
            throw new PlayTestException(discovery.NotFoundMessage);
        }
        if (browser == Browser.Firefox)
        {
            return await BiDiBackend.LaunchAsync(discovery.Installation, options, cancellationToken).ConfigureAwait(false);
        }
        return await ChromiumBackend.LaunchAsync(discovery.Installation, options, cancellationToken).ConfigureAwait(false);
    }
}
