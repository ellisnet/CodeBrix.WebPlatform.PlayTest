using System.Globalization;

namespace CodeBrix.WebPlatform.PlayTest;

/// <summary>
/// The resolved preferences of a run, each with where it came from. Each preference is resolved once, highest
/// priority first: code option (<see cref="PlayTestOptions"/>) &gt; command-line switch &gt; environment variable &gt;
/// MSBuild property in the test project &gt; default.
/// </summary>
/// <remarks>
/// <para>The run's own preferences (no code options) are <see cref="PlayTestRun.Preferences"/>; the runner
/// adapter uses those, for example for the project default browser at discovery. Code that launches with
/// options resolves them with <see cref="Resolve(PlayTestOptions)"/>.</para>
/// <list type="table">
/// <listheader><term>Preference</term><description>Switch / environment variable / MSBuild property / default</description></listheader>
/// <item><term><see cref="Browser"/></term><description><c>--browser=chrome|edge|firefox</c> / <c>CODEBRIX_PLAYTEST_BROWSER</c> /
/// <c>CodeBrixPlayTestBrowser</c> / Chrome</description></item>
/// <item><term><see cref="MissingBrowser"/></term><description><c>--missing-browser=skip|fail</c> / <c>CODEBRIX_PLAYTEST_MISSING_BROWSER</c> /
/// <c>CodeBrixPlayTestMissingBrowser</c> / per test (null)</description></item>
/// <item><term><see cref="Orientation"/></term><description><c>--orientation=landscape|portrait</c> / <c>CODEBRIX_PLAYTEST_ORIENTATION</c> /
/// <c>CodeBrixPlayTestPreferredOrientation</c> / Landscape</description></item>
/// <item><term><see cref="Theme"/></term><description><c>--theme=light|dark</c> / <c>CODEBRIX_PLAYTEST_THEME</c> /
/// <c>CodeBrixPlayTestPreferredTheme</c> / Light</description></item>
/// <item><term><see cref="Headless"/></term><description><c>--headed</c>, <c>--nonheadless</c>, <c>--headless</c> /
/// <c>CODEBRIX_PLAYTEST_HEADED=1|0</c> / none / headless</description></item>
/// <item><term><see cref="Audible"/></term><description><c>--audible</c>, <c>--muted</c> / <c>CODEBRIX_PLAYTEST_AUDIBLE</c> /
/// <c>CodeBrixPlayTestAudible</c> / silent</description></item>
/// <item><term><see cref="SlowMo"/></term><description>none / <c>CODEBRIX_PLAYTEST_SLOWMO</c> (milliseconds) / none /
/// 250 headed, 0 headless</description></item>
/// <item><term><see cref="ScreenshotFolder"/></term><description><c>--screenshotfolder=&lt;path&gt;</c> / none / none / off (null)</description></item>
/// </list>
/// <para>Values are case-insensitive. An unset or empty environment variable falls through to the next level.
/// An invalid SELECTED value fails with an <see cref="System.ArgumentException"/> whose message names its source,
/// for example "CODEBRIX_PLAYTEST_THEME must be Light or Dark; received 'blue'."</para>
/// </remarks>
public sealed class PlayTestPreferences
{
    internal PlayTestPreferences(
        Browser browser, PlayTestPreferenceSource browserSource,
        MissingBrowser? missingBrowser, PlayTestPreferenceSource missingBrowserSource,
        ScreenOrientation orientation, PlayTestPreferenceSource orientationSource,
        ApplicationTheme theme, PlayTestPreferenceSource themeSource,
        bool headless, PlayTestPreferenceSource headlessSource,
        bool audible, PlayTestPreferenceSource audibleSource,
        float slowMo, PlayTestPreferenceSource slowMoSource,
        string screenshotFolder, PlayTestPreferenceSource screenshotFolderSource)
    {
        Browser = browser;
        BrowserSource = browserSource;
        MissingBrowser = missingBrowser;
        MissingBrowserSource = missingBrowserSource;
        Orientation = orientation;
        OrientationSource = orientationSource;
        Theme = theme;
        ThemeSource = themeSource;
        Headless = headless;
        HeadlessSource = headlessSource;
        Audible = audible;
        AudibleSource = audibleSource;
        SlowMo = slowMo;
        SlowMoSource = slowMoSource;
        ScreenshotFolder = screenshotFolder;
        ScreenshotFolderSource = screenshotFolderSource;
    }

    /// <summary>
    /// Gets the default browser: the browser of a test with no <see cref="PlayTestBrowserAttribute"/>, and of code
    /// that runs outside a browser case.
    /// </summary>
    public Browser Browser { get; }

    /// <summary>Gets where <see cref="Browser"/> came from.</summary>
    public PlayTestPreferenceSource BrowserSource { get; }

    /// <summary>
    /// Gets the run-level missing-browser mode that overrides every attribute's
    /// <see cref="PlayTestBrowserAttribute.WhenMissing"/>, or null when each attribute decides (the default).
    /// </summary>
    public MissingBrowser? MissingBrowser { get; }

    /// <summary>Gets where <see cref="MissingBrowser"/> came from.</summary>
    public PlayTestPreferenceSource MissingBrowserSource { get; }

    /// <summary>
    /// Gets the preferred orientation of the viewport; a test's own <see cref="PlayTestOrientationAttribute"/> wins
    /// over it.
    /// </summary>
    public ScreenOrientation Orientation { get; }

    /// <summary>Gets where <see cref="Orientation"/> came from.</summary>
    public PlayTestPreferenceSource OrientationSource { get; }

    /// <summary>Gets the simulated operating-system theme, fixed for the run.</summary>
    public ApplicationTheme Theme { get; }

    /// <summary>Gets where <see cref="Theme"/> came from.</summary>
    public PlayTestPreferenceSource ThemeSource { get; }

    /// <summary>
    /// Gets a value indicating whether browsers run without a window (true by default; false shows the real
    /// browser window).
    /// </summary>
    public bool Headless { get; }

    /// <summary>Gets where <see cref="Headless"/> came from.</summary>
    public PlayTestPreferenceSource HeadlessSource { get; }

    /// <summary>
    /// Gets a value indicating whether the page's sound reaches the speakers (false by default: the browser is
    /// muted).
    /// </summary>
    public bool Audible { get; }

    /// <summary>Gets where <see cref="Audible"/> came from.</summary>
    public PlayTestPreferenceSource AudibleSource { get; }

    /// <summary>
    /// Gets the delay after each action, in milliseconds. Unless set, it follows the FINAL
    /// <see cref="Headless"/> value: 250 headed, 0 headless.
    /// </summary>
    public float SlowMo { get; }

    /// <summary>Gets where <see cref="SlowMo"/> came from.</summary>
    public PlayTestPreferenceSource SlowMoSource { get; }

    /// <summary>
    /// Gets the full path of the folder the run records its screenshots in, or null when recording is off (the
    /// default).
    /// </summary>
    public string ScreenshotFolder { get; }

    /// <summary>Gets where <see cref="ScreenshotFolder"/> came from.</summary>
    public PlayTestPreferenceSource ScreenshotFolderSource { get; }

    /// <summary>
    /// Resolves every preference for a launch: the explicit values in <paramref name="options"/> first, then the
    /// command line, the environment, the project properties of the configuration assembly
    /// (<see cref="PlayTestOptions.ConfigurationAssembly"/>, else <see cref="PlayTestRun.TestAssembly"/>) and the
    /// defaults.
    /// </summary>
    /// <param name="options">The code options, or null for none.</param>
    /// <returns>The resolved preferences.</returns>
    /// <exception cref="System.ArgumentException">A selected value is invalid; the message names its source.</exception>
    public static PlayTestPreferences Resolve(PlayTestOptions options)
        => PreferenceResolver.Resolve(options, PreferenceSources.ForAssembly(options?.ConfigurationAssembly ?? PlayTestRun.TestAssembly));

    /// <summary>
    /// Returns every preference with its source, for a run log.
    /// </summary>
    /// <returns>For example "Browser=Chrome (Default), MissingBrowser=per test (Default), Orientation=Landscape (Default), ...".</returns>
    public override string ToString()
        => $"Browser={Browser} ({BrowserSource}), MissingBrowser={(MissingBrowser?.ToString() ?? "per test")} ({MissingBrowserSource}), "
            + $"Orientation={Orientation} ({OrientationSource}), Theme={Theme} ({ThemeSource}), Headless={Headless} ({HeadlessSource}), "
            + $"Audible={Audible} ({AudibleSource}), SlowMo={SlowMo.ToString(CultureInfo.InvariantCulture)} ({SlowMoSource}), "
            + $"ScreenshotFolder={ScreenshotFolder ?? "off"} ({ScreenshotFolderSource})";
}
