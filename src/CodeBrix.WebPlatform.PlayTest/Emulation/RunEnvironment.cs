using System;
using CodeBrix.WebPlatform.PlayTest.Browsers;

namespace CodeBrix.WebPlatform.PlayTest.Emulation;

/// <summary>
/// The fixed environment of a run (plan sections 2 and 7.2), read from the run's resolved preferences when
/// the caller's options leave a setting unset: the viewport of the case's orientation (the test's
/// <see cref="PlayTestRun.CurrentOrientation"/>, else the run's preferred orientation), the run's theme as
/// the colour scheme, headless or headed, SlowMo, sound muted unless the run is audible, autoplay allowed.
/// </summary>
internal static class RunEnvironment
{
    /// <summary>The SlowMo default of a headed browser, in milliseconds (as on the desktop).</summary>
    public const float HeadedSlowMo = 250;

    /// <summary>The emulation settings a new context starts with.</summary>
    /// <param name="viewport">The caller's viewport, or null for the fixed viewport of the orientation.</param>
    /// <param name="colorScheme">The caller's colour scheme, or null for the run's theme.</param>
    /// <returns>The settings.</returns>
    public static EmulationSettings ContextSettings(ViewportSize viewport, ColorScheme? colorScheme)
    {
        var scheme = colorScheme ?? ThemeColorScheme();
        if (viewport != null)
        {
            return new EmulationSettings(viewport.Width, viewport.Height, scheme);
        }
        var orientation = PlayTestRun.CurrentOrientation ?? PlayTestRun.Preferences.Orientation;
        return EmulationSettings.For(orientation, scheme);
    }

    /// <summary>The run's theme as a colour scheme.</summary>
    /// <returns>Light or dark.</returns>
    public static ColorScheme ThemeColorScheme()
        => PlayTestRun.Preferences.Theme == ApplicationTheme.Dark ? ColorScheme.Dark : ColorScheme.Light;

    /// <summary>The launch settings of a browser.</summary>
    /// <param name="options">The caller's launch options (may be null).</param>
    /// <param name="slowMo">The resolved SlowMo, in milliseconds.</param>
    /// <returns>The launch options of the browser process.</returns>
    public static BrowserLaunchOptions LaunchSettings(BrowserTypeLaunchOptions options, out float slowMo)
    {
        var preferences = PlayTestRun.Preferences;
        bool headless = options?.Headless ?? preferences.Headless;
        if (options?.SlowMo != null)
        {
            slowMo = options.SlowMo.Value;
        }
        else if (preferences.SlowMoSource != PlayTestPreferenceSource.Default)
        {
            slowMo = preferences.SlowMo;
        }
        else
        {
            // The default follows the browser actually launched, which the code may have made headed.
            slowMo = headless ? 0 : HeadedSlowMo;
        }
        if (float.IsNaN(slowMo) || float.IsInfinity(slowMo) || slowMo < 0)
        {
            throw new ArgumentException("BrowserTypeLaunchOptions.SlowMo must be a finite, non-negative number of milliseconds.");
        }
        return new BrowserLaunchOptions
        {
            Headless = headless,
            Muted = !preferences.Audible,
            AllowAutoplay = true,
            DarkColorScheme = preferences.Theme == ApplicationTheme.Dark,
            ExecutablePath = options?.ExecutablePath,
        };
    }
}
