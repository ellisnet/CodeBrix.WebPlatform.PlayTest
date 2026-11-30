using System;
using System.Globalization;
using System.IO;
using System.Linq;

namespace CodeBrix.WebPlatform.PlayTest;

/// <summary>
/// Resolves each preference row, highest priority first: code option &gt; command-line switch &gt; environment
/// variable &gt; project property (assembly metadata) &gt; default. Only the SELECTED value is parsed, so an invalid
/// value at a lower level that is overridden never fails; an invalid selected value throws an
/// <see cref="ArgumentException"/> naming its source.
/// </summary>
internal static class PreferenceResolver
{
    // Environment variables. The orientation, theme, headed, audible and slow-motion names are the desktop
    // PlayTest package's own, on purpose, so one habit serves both packages.
    internal const string BrowserVariable = "CODEBRIX_PLAYTEST_BROWSER";
    internal const string MissingBrowserVariable = "CODEBRIX_PLAYTEST_MISSING_BROWSER";
    internal const string OrientationVariable = "CODEBRIX_PLAYTEST_ORIENTATION";
    internal const string ThemeVariable = "CODEBRIX_PLAYTEST_THEME";
    internal const string HeadedVariable = "CODEBRIX_PLAYTEST_HEADED";
    internal const string AudibleVariable = "CODEBRIX_PLAYTEST_AUDIBLE";
    internal const string SlowMoVariable = "CODEBRIX_PLAYTEST_SLOWMO";

    // MSBuild properties of the test project, turned into assembly metadata by the package's targets.
    internal const string BrowserProperty = "CodeBrixPlayTestBrowser";
    internal const string MissingBrowserProperty = "CodeBrixPlayTestMissingBrowser";
    internal const string OrientationProperty = "CodeBrixPlayTestPreferredOrientation";
    internal const string ThemeProperty = "CodeBrixPlayTestPreferredTheme";
    internal const string AudibleProperty = "CodeBrixPlayTestAudible";
    internal const string RootNamespaceProperty = "CodeBrixPlayTestRootNamespace";

    // Command-line switch names, as they appear in messages.
    internal const string BrowserSwitch = "--browser";
    internal const string MissingBrowserSwitch = "--missing-browser";
    internal const string OrientationSwitch = "--orientation";
    internal const string ThemeSwitch = "--theme";
    internal const string HeadedSwitch = "--headed/--nonheadless/--headless";
    internal const string AudibleSwitch = "--audible/--muted";
    internal const string ScreenshotFolderSwitch = "--screenshotfolder";

    internal const float HeadedSlowMo = 250;

    internal static PlayTestPreferences Resolve(PlayTestOptions options, PreferenceSources sources)
    {
        options ??= new PlayTestOptions();
        var browser = Choice(options.Browser, "PlayTestOptions.Browser", PlayTestRunnerHooks.CommandLineBrowserSetting, BrowserSwitch,
            BrowserVariable, BrowserProperty, sources) ?? (Browser.Chrome, PlayTestPreferenceSource.Default);
        var missing = Choice(options.MissingBrowser, "PlayTestOptions.MissingBrowser", PlayTestRunnerHooks.CommandLineMissingBrowserSetting,
            MissingBrowserSwitch, MissingBrowserVariable, MissingBrowserProperty, sources);
        var orientation = ResolveOrientation(options, sources);
        var theme = ResolveTheme(options, sources);
        var headless = ResolveHeadless(options, sources);
        var audible = ResolveAudible(options, sources);
        var slowMo = ResolveSlowMo(options, headless.Value, sources);
        var folder = ResolveScreenshotFolder(options, sources);
        return new PlayTestPreferences(
            browser.Value, browser.Source,
            missing?.Value, missing?.Source ?? PlayTestPreferenceSource.Default,
            orientation.Value, orientation.Source,
            theme.Value, theme.Source,
            headless.Value, headless.Source,
            audible.Value, audible.Source,
            slowMo.Value, slowMo.Source,
            folder.Value, folder.Source);
    }

    internal static (ScreenOrientation Value, PlayTestPreferenceSource Source) ResolveOrientation(PlayTestOptions options, PreferenceSources sources)
        => Choice(options.Orientation, "PlayTestOptions.Orientation", PlayTestRunnerHooks.CommandLineOrientationSetting, OrientationSwitch,
            OrientationVariable, OrientationProperty, sources) ?? (ScreenOrientation.Landscape, PlayTestPreferenceSource.Default);

    internal static (ApplicationTheme Value, PlayTestPreferenceSource Source) ResolveTheme(PlayTestOptions options, PreferenceSources sources)
        => Choice(options.Theme, "PlayTestOptions.Theme", PlayTestRunnerHooks.CommandLineThemeSetting, ThemeSwitch,
            ThemeVariable, ThemeProperty, sources) ?? (ApplicationTheme.Light, PlayTestPreferenceSource.Default);

    internal static (bool Value, PlayTestPreferenceSource Source) ResolveHeadless(PlayTestOptions options, PreferenceSources sources)
    {
        if (options.Headless is { } code)
        {
            return (code, PlayTestPreferenceSource.Code);
        }

        if (sources.CommandLine(PlayTestRunnerHooks.CommandLineHeadlessSetting) is bool commandLine)
        {
            return (commandLine, PlayTestPreferenceSource.CommandLine);
        }

        var environment = sources.Environment(HeadedVariable);
        if (!string.IsNullOrEmpty(environment))
        {
            return (!ParseBoolean(environment, HeadedVariable), PlayTestPreferenceSource.EnvironmentVariable);
        }

        return (true, PlayTestPreferenceSource.Default);
    }

    internal static (bool Value, PlayTestPreferenceSource Source) ResolveAudible(PlayTestOptions options, PreferenceSources sources)
    {
        if (options.Audible is { } code)
        {
            return (code, PlayTestPreferenceSource.Code);
        }

        if (sources.CommandLine(PlayTestRunnerHooks.CommandLineAudibleSetting) is bool commandLine)
        {
            return (commandLine, PlayTestPreferenceSource.CommandLine);
        }

        var environment = sources.Environment(AudibleVariable);
        if (!string.IsNullOrEmpty(environment))
        {
            return (ParseBoolean(environment, AudibleVariable), PlayTestPreferenceSource.EnvironmentVariable);
        }

        var property = sources.ProjectProperty(AudibleProperty);
        if (!string.IsNullOrEmpty(property))
        {
            return (ParseBoolean(property, AudibleProperty), PlayTestPreferenceSource.ProjectProperty);
        }

        return (false, PlayTestPreferenceSource.Default);
    }

    internal static (float Value, PlayTestPreferenceSource Source) ResolveSlowMo(PlayTestOptions options, bool headless, PreferenceSources sources)
    {
        if (options.SlowMo is { } code)
        {
            if (!float.IsFinite(code) || code < 0)
            {
                throw new ArgumentException($"PlayTestOptions.SlowMo must be a finite, non-negative number of milliseconds; received '{code.ToString(CultureInfo.InvariantCulture)}'.");
            }

            return (code, PlayTestPreferenceSource.Code);
        }

        var environment = sources.Environment(SlowMoVariable);
        if (!string.IsNullOrEmpty(environment))
        {
            if (float.TryParse(environment, NumberStyles.Float, CultureInfo.InvariantCulture, out var delay) && float.IsFinite(delay) && delay >= 0)
            {
                return (delay, PlayTestPreferenceSource.EnvironmentVariable);
            }

            throw new ArgumentException($"{SlowMoVariable} must be a finite, non-negative number of milliseconds; received '{environment}'.");
        }

        return (headless ? 0 : HeadedSlowMo, PlayTestPreferenceSource.Default);
    }

    internal static (string Value, PlayTestPreferenceSource Source) ResolveScreenshotFolder(PlayTestOptions options, PreferenceSources sources)
    {
        if (!string.IsNullOrWhiteSpace(options.ScreenshotFolder))
        {
            return (NormalizeFolder(options.ScreenshotFolder), PlayTestPreferenceSource.Code);
        }

        if (sources.CommandLine(PlayTestRunnerHooks.CommandLineScreenshotFolderSetting) is string commandLine && !string.IsNullOrWhiteSpace(commandLine))
        {
            return (NormalizeFolder(commandLine), PlayTestPreferenceSource.CommandLine);
        }

        return (null, PlayTestPreferenceSource.Default);
    }

    /// <summary>A full path, with a leading <c>~/</c> or <c>~\</c> meaning the user profile. Nothing is created.</summary>
    internal static string NormalizeFolder(string folder)
    {
        if (folder == "~" || folder.StartsWith("~/", StringComparison.Ordinal) || folder.StartsWith("~\\", StringComparison.Ordinal))
        {
            folder = Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile), folder.Length == 1 ? "" : folder.Substring(2));
        }

        return Path.GetFullPath(folder);
    }

    internal static (T Value, PlayTestPreferenceSource Source)? Choice<T>(T? code, string codeName, string commandLineKey, string switchName,
        string variable, string property, PreferenceSources sources)
        where T : struct, Enum
    {
        if (code is { } explicitValue)
        {
            if (!Enum.IsDefined(explicitValue))
            {
                throw new ArgumentException($"{codeName} must be {Choices<T>()}; received '{Convert.ToInt64(explicitValue, CultureInfo.InvariantCulture)}'.");
            }

            return (explicitValue, PlayTestPreferenceSource.Code);
        }

        if (commandLineKey != null && sources.CommandLine(commandLineKey) is string commandLine && commandLine.Length > 0)
        {
            return (ParseChoice<T>(commandLine, switchName), PlayTestPreferenceSource.CommandLine);
        }

        var environment = variable == null ? null : sources.Environment(variable);
        if (!string.IsNullOrEmpty(environment))
        {
            return (ParseChoice<T>(environment, variable), PlayTestPreferenceSource.EnvironmentVariable);
        }

        var projectValue = property == null ? null : sources.ProjectProperty(property);
        if (!string.IsNullOrEmpty(projectValue))
        {
            return (ParseChoice<T>(projectValue, property), PlayTestPreferenceSource.ProjectProperty);
        }

        return null;
    }

    /// <summary>Parses an enum member NAME, case-insensitively (numbers are refused).</summary>
    internal static T ParseChoice<T>(string value, string source)
        where T : struct, Enum
    {
        var name = Enum.GetNames<T>().FirstOrDefault(n => string.Equals(n, value, StringComparison.OrdinalIgnoreCase));
        if (name == null)
        {
            throw new ArgumentException($"{source} must be {Choices<T>()}; received '{value}'.");
        }

        return Enum.Parse<T>(name);
    }

    internal static bool ParseBoolean(string value, string source)
    {
        if (value == "1" || string.Equals(value, "true", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (value == "0" || string.Equals(value, "false", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        throw new ArgumentException($"{source} must be true or false (or 1 or 0); received '{value}'.");
    }

    internal static string Choices<T>()
        where T : struct, Enum
    {
        var names = Enum.GetNames<T>();
        return names.Length == 1 ? names[0] : string.Join(", ", names.Take(names.Length - 1)) + " or " + names[^1];
    }
}
