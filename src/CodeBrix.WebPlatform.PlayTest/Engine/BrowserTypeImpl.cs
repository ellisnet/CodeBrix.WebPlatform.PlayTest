using System;
using System.Diagnostics;
using System.Globalization;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Browsers;
using CodeBrix.WebPlatform.PlayTest.Emulation;
using CodeBrix.WebPlatform.PlayTest.Protocols;

namespace CodeBrix.WebPlatform.PlayTest.Engine;

/// <summary>
/// <see cref="IBrowserType"/>: "chromium" launches Chrome (channel "chrome", the default) or Edge (channel
/// "msedge"); "firefox" launches Firefox. Each launch starts the installed browser with a fresh temporary
/// profile.
/// </summary>
internal sealed class BrowserTypeImpl : IBrowserType
{
    /// <summary>The familiar launch time limit, in milliseconds (3 minutes).</summary>
    public const float DefaultLaunchTimeoutMilliseconds = 180000;

    private readonly PlayTestImpl playTest;

    /// <summary>Creates the browser type.</summary>
    /// <param name="playTest">The owner.</param>
    /// <param name="name">"chromium" or "firefox".</param>
    public BrowserTypeImpl(PlayTestImpl playTest, string name)
    {
        this.playTest = playTest;
        Name = name;
    }

    /// <inheritdoc/>
    public string Name { get; }

    /// <inheritdoc/>
    public string ExecutablePath
        => BrowserFinder.Find(Name == BrowserType.Firefox ? Browser.Firefox : Browser.Chrome).Installation?.ExecutablePath ?? "";

    /// <summary>The browser a launch with these options starts.</summary>
    /// <param name="options">The options, or null.</param>
    /// <returns>Chrome, Edge or Firefox.</returns>
    /// <exception cref="PlayTestException">The channel is not one this browser type offers.</exception>
    public Browser BrowserFor(BrowserTypeLaunchOptions options)
    {
        var channel = options?.Channel;
        if (Name == BrowserType.Firefox)
        {
            if (string.IsNullOrEmpty(channel) || string.Equals(channel, "firefox", StringComparison.OrdinalIgnoreCase))
            {
                return Browser.Firefox;
            }
            throw new PlayTestException("Firefox has no channel \"" + channel + "\": launch it without a channel.");
        }
        if (string.IsNullOrEmpty(channel) || string.Equals(channel, "chrome", StringComparison.OrdinalIgnoreCase))
        {
            return Browser.Chrome;
        }
        if (string.Equals(channel, "msedge", StringComparison.OrdinalIgnoreCase))
        {
            return Browser.Edge;
        }
        throw new PlayTestException("Unknown channel \"" + channel + "\": use \"chrome\" (Google Chrome) or \"msedge\" (Microsoft Edge).");
    }

    /// <inheritdoc/>
    public async Task<IBrowser> LaunchAsync(BrowserTypeLaunchOptions options = default)
    {
        playTest.ThrowIfDisposed();
        var browser = BrowserFor(options);
        var launch = RunEnvironment.LaunchSettings(options, out float slowMo);
        float timeout = options?.Timeout ?? DefaultLaunchTimeoutMilliseconds;
        if (float.IsNaN(timeout) || timeout < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(options), "BrowserTypeLaunchOptions.Timeout is a number of milliseconds, 0 or more (0 means no limit).");
        }
        launch.LaunchTimeout = timeout == 0 ? TimeSpan.FromDays(1) : TimeSpan.FromMilliseconds(timeout);
        launch.ProtocolLog = playTest.ProtocolLog;

        var discovery = BrowserFinder.Find(browser, launch.ExecutablePath);
        if (!discovery.Found)
        {
            throw new PlayTestException(discovery.NotFoundMessage);
        }
        var clock = Stopwatch.StartNew();
        IBrowserBackend backend;
        try
        {
            backend = await BrowserBackends.LaunchAsync(browser, launch).ConfigureAwait(false);
        }
        catch (PlayTestException ex) when (timeout > 0 && clock.Elapsed >= launch.LaunchTimeout)
        {
            throw new TimeoutException("Timeout " + timeout.ToString("0.##", CultureInfo.InvariantCulture) + "ms exceeded while launching "
                                       + browser + ": " + ex.Message, ex);
        }
        var result = new BrowserImpl(playTest, this, backend, slowMo);
        playTest.Add(result);
        return result;
    }
}
