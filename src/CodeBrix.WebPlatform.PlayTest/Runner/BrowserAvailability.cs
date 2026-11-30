using System;
using System.Collections.Concurrent;
using CodeBrix.WebPlatform.PlayTest.Browsers;

namespace CodeBrix.WebPlatform.PlayTest;

/// <summary>
/// The runner's seam for "is this browser installed on this host?", asked once per browser case before any test
/// code runs and answered once per process. The default probe is the library's browser discovery
/// (<see cref="BrowserFinder"/>): the CODEBRIX_PLAYTEST_&lt;CHROME|EDGE|FIREFOX&gt;_PATH override decides alone (a
/// path to a missing file means NOT found), else the platform's install locations and PATH names.
/// </summary>
internal static class BrowserAvailability
{
    private static readonly ConcurrentDictionary<Browser, BrowserProbeResult> Cache = new();
    private static Func<Browser, BrowserProbeResult> probe = DefaultProbe;

    /// <summary>
    /// The function that answers for one browser. Setting it (null restores the default) clears the cached answers.
    /// </summary>
    internal static Func<Browser, BrowserProbeResult> Probe
    {
        get => probe;
        set
        {
            probe = value ?? DefaultProbe;
            Cache.Clear();
        }
    }

    /// <summary>The cached answer for a browser (probed on first request).</summary>
    internal static BrowserProbeResult Find(Browser browser) => Cache.GetOrAdd(browser, b => probe(b));

    /// <summary>True when the browser was found.</summary>
    internal static bool IsInstalled(Browser browser) => Find(browser).Found;

    /// <summary>The path-override environment variable of a browser, for example CODEBRIX_PLAYTEST_FIREFOX_PATH.</summary>
    internal static string OverrideVariableName(Browser browser) => BrowserFinder.EnvironmentVariableName(browser);

    /// <summary>The default answer: the browser discovery, reading the process's environment variables.</summary>
    internal static BrowserProbeResult DefaultProbe(Browser browser) => DefaultProbe(browser, Environment.GetEnvironmentVariable);

    /// <summary>The default answer, reading environment variables through <paramref name="environment"/> (tests).</summary>
    internal static BrowserProbeResult DefaultProbe(Browser browser, Func<string, string> environment)
    {
        var result = BrowserFinder.Find(browser, null, environment);
        var detail = string.Join("; ", result.Trace);
        if (result.Found)
        {
            return new BrowserProbeResult(browser, true, result.Installation.ExecutablePath, result.Installation.FoundByDetail);
        }
        var overridePath = environment(OverrideVariableName(browser));
        return new BrowserProbeResult(browser, false, string.IsNullOrWhiteSpace(overridePath) ? null : overridePath, detail);
    }
}
