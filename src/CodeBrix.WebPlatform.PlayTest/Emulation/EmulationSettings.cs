using System;

namespace CodeBrix.WebPlatform.PlayTest.Emulation;

/// <summary>
/// The emulated environment of a context or of one page, as ONE settings object (plan 5.7): the viewport
/// (CSS pixels, device scale factor always 1), the screen orientation that follows from it, the colour
/// scheme, touch, the locale and the time zone. Later phases add offline and the other emulation settings here,
/// so device presets can become named sets of these. Immutable: changes make a copy.
/// </summary>
internal sealed class EmulationSettings
{
    /// <summary>The fixed landscape viewport.</summary>
    public static readonly EmulationSettings Landscape = new EmulationSettings(1920, 1080, null);

    /// <summary>The fixed portrait viewport.</summary>
    public static readonly EmulationSettings Portrait = new EmulationSettings(1080, 1920, null);

    /// <summary>Creates the settings.</summary>
    /// <param name="viewportWidth">The viewport width in CSS pixels.</param>
    /// <param name="viewportHeight">The viewport height in CSS pixels.</param>
    /// <param name="colorScheme">The colour scheme override, or null for none (the browser's launch default).</param>
    /// <param name="hasTouch">True for a touch-enabled context (taps allowed; Chromium also emulates a touch screen).</param>
    /// <param name="locale">The locale ("de-DE"), or null for the browser's own.</param>
    /// <param name="timezoneId">The IANA time zone ("Europe/Berlin"), or null for the system's.</param>
    public EmulationSettings(int viewportWidth, int viewportHeight, ColorScheme? colorScheme, bool hasTouch = false, string locale = null, string timezoneId = null)
    {
        if (viewportWidth <= 0 || viewportHeight <= 0)
        {
            throw new ArgumentException("A viewport needs a positive width and height (got " + viewportWidth + "x" + viewportHeight + ").");
        }
        ViewportWidth = viewportWidth;
        ViewportHeight = viewportHeight;
        Scheme = colorScheme == ColorScheme.Null ? null : colorScheme;
        HasTouch = hasTouch;
        Locale = string.IsNullOrEmpty(locale) ? null : locale;
        TimezoneId = string.IsNullOrEmpty(timezoneId) ? null : timezoneId;
    }

    /// <summary>The emulated locale (navigator.language, Intl formats, the Accept-Language header), or null for the browser's own.</summary>
    public string Locale { get; }

    /// <summary>The emulated IANA time zone, or null for the system's.</summary>
    public string TimezoneId { get; }

    /// <summary>True for a touch-enabled context: taps are allowed, and Chromium emulates a touch screen.</summary>
    public bool HasTouch { get; }

    /// <summary>The viewport width in CSS pixels.</summary>
    public int ViewportWidth { get; }

    /// <summary>The viewport height in CSS pixels.</summary>
    public int ViewportHeight { get; }

    /// <summary>The colour scheme override (never <see cref="ColorScheme.Null"/>), or null for none.</summary>
    public ColorScheme? Scheme { get; }

    /// <summary>True when the viewport is taller than wide: the screen reports a portrait orientation.</summary>
    public bool IsPortrait => ViewportHeight > ViewportWidth;

    /// <summary>The fixed viewport of an orientation.</summary>
    /// <param name="orientation">The orientation.</param>
    /// <param name="colorScheme">The colour scheme override, or null.</param>
    /// <returns>The settings.</returns>
    public static EmulationSettings For(ScreenOrientation orientation, ColorScheme? colorScheme)
        => orientation == ScreenOrientation.Portrait
            ? new EmulationSettings(Portrait.ViewportWidth, Portrait.ViewportHeight, colorScheme)
            : new EmulationSettings(Landscape.ViewportWidth, Landscape.ViewportHeight, colorScheme);

    /// <summary>A copy with another viewport.</summary>
    /// <param name="width">The width.</param>
    /// <param name="height">The height.</param>
    /// <returns>The copy.</returns>
    public EmulationSettings WithViewport(int width, int height) => new EmulationSettings(width, height, Scheme, HasTouch, Locale, TimezoneId);

    /// <summary>A copy with another colour scheme (null or <see cref="ColorScheme.Null"/> for none).</summary>
    /// <param name="colorScheme">The scheme.</param>
    /// <returns>The copy.</returns>
    public EmulationSettings WithColorScheme(ColorScheme? colorScheme) => new EmulationSettings(ViewportWidth, ViewportHeight, colorScheme, HasTouch, Locale, TimezoneId);

    /// <summary>A copy with touch on or off.</summary>
    /// <param name="hasTouch">True for a touch-enabled context.</param>
    /// <returns>The copy.</returns>
    public EmulationSettings WithTouch(bool hasTouch) => new EmulationSettings(ViewportWidth, ViewportHeight, Scheme, hasTouch, Locale, TimezoneId);

    /// <summary>A copy with another locale and time zone (null for the browser's own).</summary>
    /// <param name="locale">The locale.</param>
    /// <param name="timezoneId">The IANA time zone.</param>
    /// <returns>The copy.</returns>
    public EmulationSettings WithLocaleAndTimeZone(string locale, string timezoneId) => new EmulationSettings(ViewportWidth, ViewportHeight, Scheme, HasTouch, locale, timezoneId);

    /// <inheritdoc/>
    public override string ToString()
        => ViewportWidth + "x" + ViewportHeight + (IsPortrait ? " portrait" : " landscape") + ", colour scheme " + (Scheme?.ToString() ?? "not overridden") + (HasTouch ? ", touch" : "")
           + (Locale != null ? ", locale " + Locale : "") + (TimezoneId != null ? ", time zone " + TimezoneId : "");
}
