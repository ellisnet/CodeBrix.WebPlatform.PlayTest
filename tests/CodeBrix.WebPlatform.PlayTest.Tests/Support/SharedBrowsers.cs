using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Support;

/// <summary>
/// One browser of each kind for the whole test process (plan 7.3), launched on first need through the public
/// entry point and closed by <see cref="TestSession"/> at the end. Tests take a FRESH context each.
/// </summary>
internal static class SharedBrowsers
{
    private static readonly Lazy<Task<IPlayTest>> Launcher = new Lazy<Task<IPlayTest>>(PlayTest.CreateAsync, LazyThreadSafetyMode.ExecutionAndPublication);
    private static readonly ConcurrentDictionary<Browser, Lazy<Task<IBrowser>>> Browsers = new ConcurrentDictionary<Browser, Lazy<Task<IBrowser>>>();

    /// <summary>The shared launcher.</summary>
    /// <returns>The launcher.</returns>
    public static Task<IPlayTest> PlayTestAsync() => Launcher.Value;

    /// <summary>The shared browser of a kind (launched headless on first call).</summary>
    /// <param name="browser">Chrome, Edge or Firefox.</param>
    /// <returns>The browser.</returns>
    public static Task<IBrowser> GetAsync(Browser browser)
        => Browsers.GetOrAdd(browser, b => new Lazy<Task<IBrowser>>(() => LaunchAsync(b), LazyThreadSafetyMode.ExecutionAndPublication)).Value;

    /// <summary>
    /// True when a maintainer asked for a HEADED run of the suite to watch it (environment variable PLAYTEST_SUITE_HEADED=1;
    /// never set for the gate, which runs headless). The SlowMo then follows CODEBRIX_PLAYTEST_SLOWMO, else 250 ms.
    /// </summary>
    public static bool Headed => Environment.GetEnvironmentVariable("PLAYTEST_SUITE_HEADED") == "1";

    /// <summary>Launch options for a browser kind (headless unless <see cref="Headed"/>; the channel selects Chrome or Edge).</summary>
    /// <param name="browser">The browser.</param>
    /// <returns>The options.</returns>
    public static BrowserTypeLaunchOptions LaunchOptions(Browser browser)
        => browser switch
        {
            Browser.Edge => new BrowserTypeLaunchOptions { Channel = "msedge", Headless = !Headed },
            Browser.Firefox => new BrowserTypeLaunchOptions { Headless = !Headed },
            _ => new BrowserTypeLaunchOptions { Channel = "chrome", Headless = !Headed },
        };

    /// <summary>The browser type of a browser kind.</summary>
    /// <param name="playTest">The launcher.</param>
    /// <param name="browser">The browser.</param>
    /// <returns>Chromium or Firefox.</returns>
    public static IBrowserType TypeOf(IPlayTest playTest, Browser browser) => browser == Browser.Firefox ? playTest.Firefox : playTest.Chromium;

    /// <summary>Closes every shared browser that was launched.</summary>
    /// <returns>The work.</returns>
    public static async Task CloseAllAsync()
    {
        foreach (var lazy in Browsers.Values)
        {
            if (!lazy.IsValueCreated)
            {
                continue;
            }
            try
            {
                var browser = await lazy.Value.ConfigureAwait(false);
                await browser.CloseAsync().ConfigureAwait(false);
            }
            catch (PlayTestException)
            {
                // A failed launch has nothing to close.
            }
        }
        if (Launcher.IsValueCreated)
        {
            (await Launcher.Value.ConfigureAwait(false)).Dispose();
        }
    }

    private static async Task<IBrowser> LaunchAsync(Browser browser)
    {
        var playTest = await Launcher.Value.ConfigureAwait(false);
        return await TypeOf(playTest, browser).LaunchAsync(LaunchOptions(browser)).ConfigureAwait(false);
    }
}
