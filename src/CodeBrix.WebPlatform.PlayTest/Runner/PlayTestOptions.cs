using System.Reflection;

namespace CodeBrix.WebPlatform.PlayTest;

/// <summary>
/// Options for a PlayTest launch. Leave a preference unset (null) to let the command line, the environment and
/// the project properties decide; an explicit value always wins.
/// </summary>
/// <remarks>
/// This part holds the preferences. The runner adapter decides a test's browser cases at discovery, before any
/// fixture runs, so it uses the run's own preferences (<see cref="PlayTestRun.Preferences"/>), which have no code
/// level; the values here apply to what a launch resolves with <see cref="ResolvePreferences"/>.
/// </remarks>
public sealed partial class PlayTestOptions
{
    /// <summary>
    /// Creates options with every preference unset.
    /// </summary>
    public PlayTestOptions()
    {
    }

    /// <summary>
    /// Creates a copy of other options, as every options class of the package can be copied. A later part of this
    /// class that adds properties copies them here too (a test checks every settable property is copied).
    /// </summary>
    /// <param name="clone">The options to copy; null gives unset options.</param>
    public PlayTestOptions(PlayTestOptions clone)
    {
        if (clone == null)
        {
            return;
        }

        Browser = clone.Browser;
        MissingBrowser = clone.MissingBrowser;
        Orientation = clone.Orientation;
        Theme = clone.Theme;
        Headless = clone.Headless;
        Audible = clone.Audible;
        SlowMo = clone.SlowMo;
        ScreenshotFolder = clone.ScreenshotFolder;
        ConfigurationAssembly = clone.ConfigurationAssembly;
        Port = clone.Port;
        EnvironmentName = clone.EnvironmentName;
        EnsureFrontendBuilt = clone.EnsureFrontendBuilt;
        ConfigureServices = clone.ConfigureServices;
        ConfigureWebHost = clone.ConfigureWebHost;
        WebGpu = clone.WebGpu;
    }

    /// <summary>
    /// Gets or sets the default browser, overriding <c>--browser</c>, <c>CODEBRIX_PLAYTEST_BROWSER</c> and
    /// <c>CodeBrixPlayTestBrowser</c>. Null: resolved (Chrome unless set elsewhere).
    /// </summary>
    public Browser? Browser { get; set; }

    /// <summary>
    /// Gets or sets the missing-browser mode, overriding <c>--missing-browser</c>,
    /// <c>CODEBRIX_PLAYTEST_MISSING_BROWSER</c> and <c>CodeBrixPlayTestMissingBrowser</c>. Null: resolved (each
    /// attribute decides unless set elsewhere).
    /// </summary>
    public MissingBrowser? MissingBrowser { get; set; }

    /// <summary>
    /// Gets or sets the preferred orientation, overriding <c>--orientation</c>, <c>CODEBRIX_PLAYTEST_ORIENTATION</c>
    /// and <c>CodeBrixPlayTestPreferredOrientation</c>. Null: resolved (Landscape unless set elsewhere).
    /// </summary>
    public ScreenOrientation? Orientation { get; set; }

    /// <summary>
    /// Gets or sets the simulated operating-system theme, overriding <c>--theme</c>, <c>CODEBRIX_PLAYTEST_THEME</c>
    /// and <c>CodeBrixPlayTestPreferredTheme</c>. Null: resolved (Light unless set elsewhere).
    /// </summary>
    public ApplicationTheme? Theme { get; set; }

    /// <summary>
    /// Gets or sets whether browsers run without a window, overriding <c>--headed</c> / <c>--nonheadless</c> /
    /// <c>--headless</c> and <c>CODEBRIX_PLAYTEST_HEADED</c>. Null: resolved (headless unless set elsewhere).
    /// </summary>
    public bool? Headless { get; set; }

    /// <summary>
    /// Gets or sets whether the page's sound reaches the speakers, overriding <c>--audible</c> / <c>--muted</c>,
    /// <c>CODEBRIX_PLAYTEST_AUDIBLE</c> and <c>CodeBrixPlayTestAudible</c>. Null: resolved (silent unless set
    /// elsewhere).
    /// </summary>
    public bool? Audible { get; set; }

    /// <summary>
    /// Gets or sets the delay after each action in milliseconds (an explicit 0 included), overriding
    /// <c>CODEBRIX_PLAYTEST_SLOWMO</c>. Null: resolved (250 headed, 0 headless, following the final headless
    /// value).
    /// </summary>
    public float? SlowMo { get; set; }

    /// <summary>
    /// Gets or sets the folder for screenshot recording, overriding <c>--screenshotfolder</c>. Null or blank:
    /// resolved (off unless set on the command line). Relative paths are taken from the working directory; a
    /// leading <c>~/</c> means the user profile.
    /// </summary>
    public string ScreenshotFolder { get; set; }

    /// <summary>
    /// Gets or sets the test assembly whose project properties (assembly metadata) take part in resolution.
    /// Null: <see cref="PlayTestRun.TestAssembly"/>. Set it to your fixture's assembly when a runner uses a
    /// different entry assembly.
    /// </summary>
    public Assembly ConfigurationAssembly { get; set; }

    /// <summary>
    /// Resolves every preference with these options as the code level.
    /// </summary>
    /// <returns>The resolved preferences.</returns>
    /// <exception cref="System.ArgumentException">A selected value is invalid; the message names its source.</exception>
    public PlayTestPreferences ResolvePreferences() => PlayTestPreferences.Resolve(this);

    /// <summary>
    /// Resolves the orientation a launch will use: code, command line, environment, project property, then
    /// Landscape.
    /// </summary>
    /// <returns>The orientation.</returns>
    /// <exception cref="System.ArgumentException">The selected value is not Landscape or Portrait; the message names its source.</exception>
    public ScreenOrientation ResolveOrientation() => PreferenceResolver.ResolveOrientation(this, Sources()).Value;

    /// <summary>
    /// Resolves the simulated operating-system theme a launch will use: code, command line, environment, project
    /// property, then Light.
    /// </summary>
    /// <returns>The theme.</returns>
    /// <exception cref="System.ArgumentException">The selected value is not Light or Dark; the message names its source.</exception>
    public ApplicationTheme ResolveTheme() => PreferenceResolver.ResolveTheme(this, Sources()).Value;

    /// <summary>
    /// Resolves whether a launch plays sound: code, command line, environment, project property, then silent.
    /// </summary>
    /// <returns>True when the page's sound should reach the speakers.</returns>
    /// <exception cref="System.ArgumentException">The selected value is not true/false or 1/0; the message names its source.</exception>
    public bool ResolveAudible() => PreferenceResolver.ResolveAudible(this, Sources()).Value;

    private PreferenceSources Sources() => PreferenceSources.ForAssembly(ConfigurationAssembly ?? PlayTestRun.TestAssembly);
}
