using System.Threading;
using System.Threading.Tasks;

namespace CodeBrix.WebPlatform.PlayTest.Protocols.Chromium;

/// <summary>Typed <c>Emulation</c> commands (page sessions).</summary>
internal readonly struct ChromiumEmulationDomain
{
    private readonly ChromiumSession session;

    /// <summary>Wraps a session.</summary>
    public ChromiumEmulationDomain(ChromiumSession session)
    {
        this.session = session;
    }

    /// <summary>
    /// <c>Emulation.setDeviceMetricsOverride</c>: the viewport (CSS pixels), scale factor, the screen's size
    /// and orientation. REQUIRED for the fixed viewport: the window size alone gives a shorter viewport.
    /// </summary>
    /// <param name="width">The viewport width.</param>
    /// <param name="height">The viewport height.</param>
    /// <param name="portrait">True for a portrait screen.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The work.</returns>
    public Task SetDeviceMetricsOverrideAsync(int width, int height, bool portrait, CancellationToken cancellationToken)
        => session.SendAsync("Emulation.setDeviceMetricsOverride", new
        {
            width,
            height,
            deviceScaleFactor = 1,
            mobile = false,
            screenWidth = width,
            screenHeight = height,
            // A desktop screen is naturally landscape: portrait is the primary portrait position, turned 90 degrees.
            screenOrientation = portrait ? new { type = "portraitPrimary", angle = 90 } : new { type = "landscapePrimary", angle = 0 },
        }, null, cancellationToken);

    /// <summary><c>Emulation.setEmulatedMedia</c> with the <c>prefers-color-scheme</c> feature ("" removes the override).</summary>
    /// <param name="colorScheme">"light", "dark", "no-preference" or "".</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The work.</returns>
    public Task SetEmulatedColorSchemeAsync(string colorScheme, CancellationToken cancellationToken)
        => session.SendAsync("Emulation.setEmulatedMedia", new
        {
            features = new[] { new { name = "prefers-color-scheme", value = colorScheme } },
        }, null, cancellationToken);
}
