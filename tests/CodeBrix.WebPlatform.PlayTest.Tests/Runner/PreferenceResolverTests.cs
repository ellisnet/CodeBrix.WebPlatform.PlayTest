using System;
using System.Collections.Generic;
using System.IO;
using CodeBrix.WebPlatform.PlayTest;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Runner;

// Every row of the preference table against every source, through fake sources (the process environment and
// AppContext are never touched here).
public class PreferenceResolverTests
{
    /// <summary>One choice row: its sources and a valid value at each level (each different, so the winner shows).</summary>
    public sealed class ChoiceRow
    {
        public string Option;
        public Action<PlayTestOptions> SetCode;
        public Action<PlayTestOptions> SetInvalidCode;
        public string CodeValue;
        public string CommandLineKey;
        public string Switch;
        public string CommandLineValue;
        public string Variable;
        public string VariableValue;
        public string Property;
        public string PropertyValue;
        public string DefaultValue;
        public string Choices;
        public Func<PlayTestPreferences, (string Value, PlayTestPreferenceSource Source)> Read;
    }

    private static readonly Dictionary<string, ChoiceRow> Rows = new()
    {
        ["Browser"] = new ChoiceRow
        {
            Option = "PlayTestOptions.Browser",
            SetCode = o => o.Browser = Browser.Firefox,
            SetInvalidCode = o => o.Browser = (Browser)7,
            CodeValue = "Firefox",
            CommandLineKey = PlayTestRunnerHooks.CommandLineBrowserSetting, Switch = "--browser", CommandLineValue = "edge",
            Variable = "CODEBRIX_PLAYTEST_BROWSER", VariableValue = "FIREFOX",
            Property = "CodeBrixPlayTestBrowser", PropertyValue = "Edge",
            DefaultValue = "Chrome", Choices = "Chrome, Edge or Firefox",
            Read = p => (p.Browser.ToString(), p.BrowserSource),
        },
        ["MissingBrowser"] = new ChoiceRow
        {
            Option = "PlayTestOptions.MissingBrowser",
            SetCode = o => o.MissingBrowser = MissingBrowser.Skip,
            SetInvalidCode = o => o.MissingBrowser = (MissingBrowser)7,
            CodeValue = "Skip",
            CommandLineKey = PlayTestRunnerHooks.CommandLineMissingBrowserSetting, Switch = "--missing-browser", CommandLineValue = "fail",
            Variable = "CODEBRIX_PLAYTEST_MISSING_BROWSER", VariableValue = "skip",
            Property = "CodeBrixPlayTestMissingBrowser", PropertyValue = "Fail",
            DefaultValue = "per test", Choices = "Fail or Skip",
            Read = p => (p.MissingBrowser?.ToString() ?? "per test", p.MissingBrowserSource),
        },
        ["Orientation"] = new ChoiceRow
        {
            Option = "PlayTestOptions.Orientation",
            SetCode = o => o.Orientation = ScreenOrientation.Portrait,
            SetInvalidCode = o => o.Orientation = (ScreenOrientation)7,
            CodeValue = "Portrait",
            CommandLineKey = PlayTestRunnerHooks.CommandLineOrientationSetting, Switch = "--orientation", CommandLineValue = "portrait",
            Variable = "CODEBRIX_PLAYTEST_ORIENTATION", VariableValue = "Portrait",
            Property = "CodeBrixPlayTestPreferredOrientation", PropertyValue = "portrait",
            DefaultValue = "Landscape", Choices = "Landscape or Portrait",
            Read = p => (p.Orientation.ToString(), p.OrientationSource),
        },
        ["Theme"] = new ChoiceRow
        {
            Option = "PlayTestOptions.Theme",
            SetCode = o => o.Theme = ApplicationTheme.Dark,
            SetInvalidCode = o => o.Theme = (ApplicationTheme)7,
            CodeValue = "Dark",
            CommandLineKey = PlayTestRunnerHooks.CommandLineThemeSetting, Switch = "--theme", CommandLineValue = "dark",
            Variable = "CODEBRIX_PLAYTEST_THEME", VariableValue = "DARK",
            Property = "CodeBrixPlayTestPreferredTheme", PropertyValue = "Dark",
            DefaultValue = "Light", Choices = "Light or Dark",
            Read = p => (p.Theme.ToString(), p.ThemeSource),
        },
    };

    public static TheoryData<string> ChoiceRowNames => new() { "Browser", "MissingBrowser", "Orientation", "Theme" };

    private static PreferenceSources Sources(Dictionary<string, object> commandLine = null, Dictionary<string, string> environment = null,
        Dictionary<string, string> properties = null)
        => new(
            key => commandLine != null && commandLine.TryGetValue(key, out var v) ? v : null,
            key => environment != null && environment.TryGetValue(key, out var v) ? v : null,
            key => properties != null && properties.TryGetValue(key, out var v) ? v : null);

    private static PlayTestPreferences Resolve(PlayTestOptions options = null, Dictionary<string, object> commandLine = null,
        Dictionary<string, string> environment = null, Dictionary<string, string> properties = null)
        => PreferenceResolver.Resolve(options, Sources(commandLine, environment, properties));

    private static (Dictionary<string, object> CommandLine, Dictionary<string, string> Environment, Dictionary<string, string> Properties) AllSources(ChoiceRow row)
        => (new Dictionary<string, object> { [row.CommandLineKey] = row.CommandLineValue },
            new Dictionary<string, string> { [row.Variable] = row.VariableValue },
            new Dictionary<string, string> { [row.Property] = row.PropertyValue });

    [Theory]
    [MemberData(nameof(ChoiceRowNames))]
    public void Resolve_code_option_beats_every_other_source(string rowName)
    {
        //Arrange
        var row = Rows[rowName];
        var options = new PlayTestOptions();
        row.SetCode(options);
        var (commandLine, environment, properties) = AllSources(row);

        //Act
        var resolved = row.Read(Resolve(options, commandLine, environment, properties));

        //Assert
        resolved.Should().Be((row.CodeValue, PlayTestPreferenceSource.Code));
    }

    [Theory]
    [MemberData(nameof(ChoiceRowNames))]
    public void Resolve_command_line_beats_environment_and_project(string rowName)
    {
        //Arrange
        var row = Rows[rowName];
        var (commandLine, environment, properties) = AllSources(row);

        //Act
        var resolved = row.Read(Resolve(null, commandLine, environment, properties));

        //Assert
        resolved.Source.Should().Be(PlayTestPreferenceSource.CommandLine);
        resolved.Value.Should().BeEquivalentTo(row.CommandLineValue);
    }

    [Theory]
    [MemberData(nameof(ChoiceRowNames))]
    public void Resolve_environment_beats_project(string rowName)
    {
        //Arrange
        var row = Rows[rowName];
        var (_, environment, properties) = AllSources(row);

        //Act
        var resolved = row.Read(Resolve(null, null, environment, properties));

        //Assert
        resolved.Source.Should().Be(PlayTestPreferenceSource.EnvironmentVariable);
        resolved.Value.Should().BeEquivalentTo(row.VariableValue);
    }

    [Theory]
    [MemberData(nameof(ChoiceRowNames))]
    public void Resolve_project_property_beats_default(string rowName)
    {
        //Arrange
        var row = Rows[rowName];
        var (_, _, properties) = AllSources(row);

        //Act
        var resolved = row.Read(Resolve(null, null, null, properties));

        //Assert
        resolved.Source.Should().Be(PlayTestPreferenceSource.ProjectProperty);
        resolved.Value.Should().BeEquivalentTo(row.PropertyValue);
    }

    [Theory]
    [MemberData(nameof(ChoiceRowNames))]
    public void Resolve_uses_the_default_when_nothing_is_set(string rowName)
        => Rows[rowName].Read(Resolve()).Should().Be((Rows[rowName].DefaultValue, PlayTestPreferenceSource.Default));

    [Theory]
    [MemberData(nameof(ChoiceRowNames))]
    public void Resolve_empty_environment_value_falls_through(string rowName)
    {
        //Arrange
        var row = Rows[rowName];
        var environment = new Dictionary<string, string> { [row.Variable] = "" };

        //Act
        var resolved = row.Read(Resolve(null, null, environment, null));

        //Assert
        resolved.Source.Should().Be(PlayTestPreferenceSource.Default);
    }

    [Theory]
    [MemberData(nameof(ChoiceRowNames))]
    public void Resolve_invalid_code_value_names_the_option(string rowName)
    {
        //Arrange
        var row = Rows[rowName];
        var options = new PlayTestOptions();
        row.SetInvalidCode(options);

        //Act
        Action act = () => Resolve(options);

        //Assert
        act.Should().Throw<ArgumentException>().WithMessage($"{row.Option} must be {row.Choices}; received '7'.");
    }

    [Theory]
    [MemberData(nameof(ChoiceRowNames))]
    public void Resolve_invalid_command_line_value_names_the_switch(string rowName)
    {
        //Arrange
        var row = Rows[rowName];
        var commandLine = new Dictionary<string, object> { [row.CommandLineKey] = "bogus" };

        //Act
        Action act = () => Resolve(null, commandLine);

        //Assert
        act.Should().Throw<ArgumentException>().WithMessage($"{row.Switch} must be {row.Choices}; received 'bogus'.");
    }

    [Theory]
    [MemberData(nameof(ChoiceRowNames))]
    public void Resolve_invalid_environment_value_names_the_variable(string rowName)
    {
        //Arrange
        var row = Rows[rowName];
        var environment = new Dictionary<string, string> { [row.Variable] = "bogus" };

        //Act
        Action act = () => Resolve(null, null, environment);

        //Assert
        act.Should().Throw<ArgumentException>().WithMessage($"{row.Variable} must be {row.Choices}; received 'bogus'.");
    }

    [Theory]
    [MemberData(nameof(ChoiceRowNames))]
    public void Resolve_invalid_project_value_names_the_property(string rowName)
    {
        //Arrange
        var row = Rows[rowName];
        var properties = new Dictionary<string, string> { [row.Property] = "bogus" };

        //Act
        Action act = () => Resolve(null, null, null, properties);

        //Assert
        act.Should().Throw<ArgumentException>().WithMessage($"{row.Property} must be {row.Choices}; received 'bogus'.");
    }

    [Theory]
    [MemberData(nameof(ChoiceRowNames))]
    public void Resolve_invalid_lower_level_values_are_ignored_when_a_higher_level_is_set(string rowName)
    {
        //Arrange
        var row = Rows[rowName];
        var commandLine = new Dictionary<string, object> { [row.CommandLineKey] = row.CommandLineValue };
        var environment = new Dictionary<string, string> { [row.Variable] = "bogus" };
        var properties = new Dictionary<string, string> { [row.Property] = "bogus" };

        //Act
        var resolved = row.Read(Resolve(null, commandLine, environment, properties));

        //Assert
        resolved.Source.Should().Be(PlayTestPreferenceSource.CommandLine);
    }

    [Fact]
    public void Resolve_numbers_are_not_accepted_as_choices()
    {
        //Act
        Action act = () => Resolve(null, null, new Dictionary<string, string> { ["CODEBRIX_PLAYTEST_BROWSER"] = "1" });

        //Assert
        act.Should().Throw<ArgumentException>().WithMessage("CODEBRIX_PLAYTEST_BROWSER must be Chrome, Edge or Firefox; received '1'.");
    }

    // Headless: code > --headed/--nonheadless/--headless > CODEBRIX_PLAYTEST_HEADED > headless (no project property).

    [Fact]
    public void Resolve_headless_code_beats_command_line_and_environment()
    {
        //Arrange
        var commandLine = new Dictionary<string, object> { [PlayTestRunnerHooks.CommandLineHeadlessSetting] = true };
        var environment = new Dictionary<string, string> { ["CODEBRIX_PLAYTEST_HEADED"] = "0" };

        //Act
        var preferences = Resolve(new PlayTestOptions { Headless = false }, commandLine, environment);

        //Assert
        (preferences.Headless, preferences.HeadlessSource).Should().Be((false, PlayTestPreferenceSource.Code));
    }

    [Fact]
    public void Resolve_headless_command_line_beats_environment()
    {
        //Arrange
        var commandLine = new Dictionary<string, object> { [PlayTestRunnerHooks.CommandLineHeadlessSetting] = false };
        var environment = new Dictionary<string, string> { ["CODEBRIX_PLAYTEST_HEADED"] = "0" };

        //Act
        var preferences = Resolve(null, commandLine, environment);

        //Assert
        (preferences.Headless, preferences.HeadlessSource).Should().Be((false, PlayTestPreferenceSource.CommandLine));
    }

    [Theory]
    [InlineData("1", false)]
    [InlineData("true", false)]
    [InlineData("0", true)]
    [InlineData("FALSE", true)]
    public void Resolve_headed_environment_variable_sets_headless(string value, bool headless)
    {
        //Act
        var preferences = Resolve(null, null, new Dictionary<string, string> { ["CODEBRIX_PLAYTEST_HEADED"] = value });

        //Assert
        (preferences.Headless, preferences.HeadlessSource).Should().Be((headless, PlayTestPreferenceSource.EnvironmentVariable));
    }

    [Fact]
    public void Resolve_headless_is_the_default()
        => (Resolve().Headless, Resolve().HeadlessSource).Should().Be((true, PlayTestPreferenceSource.Default));

    [Fact]
    public void Resolve_invalid_headed_variable_names_it()
    {
        //Act
        Action act = () => Resolve(null, null, new Dictionary<string, string> { ["CODEBRIX_PLAYTEST_HEADED"] = "yes" });

        //Assert
        act.Should().Throw<ArgumentException>().WithMessage("CODEBRIX_PLAYTEST_HEADED must be true or false (or 1 or 0); received 'yes'.");
    }

    // Audible: code > --audible/--muted > CODEBRIX_PLAYTEST_AUDIBLE > CodeBrixPlayTestAudible > silent.

    [Fact]
    public void Resolve_audible_code_beats_every_other_source()
    {
        //Arrange
        var commandLine = new Dictionary<string, object> { [PlayTestRunnerHooks.CommandLineAudibleSetting] = true };
        var environment = new Dictionary<string, string> { ["CODEBRIX_PLAYTEST_AUDIBLE"] = "true" };
        var properties = new Dictionary<string, string> { ["CodeBrixPlayTestAudible"] = "true" };

        //Act
        var preferences = Resolve(new PlayTestOptions { Audible = false }, commandLine, environment, properties);

        //Assert
        (preferences.Audible, preferences.AudibleSource).Should().Be((false, PlayTestPreferenceSource.Code));
    }

    [Fact]
    public void Resolve_audible_command_line_beats_environment_and_project()
    {
        //Arrange
        var commandLine = new Dictionary<string, object> { [PlayTestRunnerHooks.CommandLineAudibleSetting] = false };
        var environment = new Dictionary<string, string> { ["CODEBRIX_PLAYTEST_AUDIBLE"] = "true" };
        var properties = new Dictionary<string, string> { ["CodeBrixPlayTestAudible"] = "true" };

        //Act
        var preferences = Resolve(null, commandLine, environment, properties);

        //Assert
        (preferences.Audible, preferences.AudibleSource).Should().Be((false, PlayTestPreferenceSource.CommandLine));
    }

    [Fact]
    public void Resolve_audible_environment_beats_project()
    {
        //Arrange
        var environment = new Dictionary<string, string> { ["CODEBRIX_PLAYTEST_AUDIBLE"] = "1" };
        var properties = new Dictionary<string, string> { ["CodeBrixPlayTestAudible"] = "false" };

        //Act
        var preferences = Resolve(null, null, environment, properties);

        //Assert
        (preferences.Audible, preferences.AudibleSource).Should().Be((true, PlayTestPreferenceSource.EnvironmentVariable));
    }

    [Fact]
    public void Resolve_audible_project_property_beats_default()
    {
        //Act
        var preferences = Resolve(null, null, null, new Dictionary<string, string> { ["CodeBrixPlayTestAudible"] = "true" });

        //Assert
        (preferences.Audible, preferences.AudibleSource).Should().Be((true, PlayTestPreferenceSource.ProjectProperty));
    }

    [Fact]
    public void Resolve_silent_is_the_default()
        => (Resolve().Audible, Resolve().AudibleSource).Should().Be((false, PlayTestPreferenceSource.Default));

    [Fact]
    public void Resolve_invalid_audible_variable_names_it()
    {
        //Act
        Action act = () => Resolve(null, null, new Dictionary<string, string> { ["CODEBRIX_PLAYTEST_AUDIBLE"] = "loud" });

        //Assert
        act.Should().Throw<ArgumentException>().WithMessage("CODEBRIX_PLAYTEST_AUDIBLE must be true or false (or 1 or 0); received 'loud'.");
    }

    [Fact]
    public void Resolve_invalid_audible_property_names_it()
    {
        //Act
        Action act = () => Resolve(null, null, null, new Dictionary<string, string> { ["CodeBrixPlayTestAudible"] = "loud" });

        //Assert
        act.Should().Throw<ArgumentException>().WithMessage("CodeBrixPlayTestAudible must be true or false (or 1 or 0); received 'loud'.");
    }

    // SlowMo: code > CODEBRIX_PLAYTEST_SLOWMO > 250 headed, 0 headless (following the FINAL headless value).

    [Fact]
    public void Resolve_slow_mo_code_beats_environment_including_zero()
    {
        //Act
        var preferences = Resolve(new PlayTestOptions { SlowMo = 0, Headless = false }, null, new Dictionary<string, string> { ["CODEBRIX_PLAYTEST_SLOWMO"] = "40" });

        //Assert
        (preferences.SlowMo, preferences.SlowMoSource).Should().Be((0f, PlayTestPreferenceSource.Code));
    }

    [Fact]
    public void Resolve_slow_mo_environment_beats_default()
    {
        //Act
        var preferences = Resolve(null, null, new Dictionary<string, string> { ["CODEBRIX_PLAYTEST_SLOWMO"] = "12.5" });

        //Assert
        (preferences.SlowMo, preferences.SlowMoSource).Should().Be((12.5f, PlayTestPreferenceSource.EnvironmentVariable));
    }

    [Fact]
    public void Resolve_slow_mo_defaults_to_250_when_headed()
    {
        //Act
        var preferences = Resolve(null, new Dictionary<string, object> { [PlayTestRunnerHooks.CommandLineHeadlessSetting] = false });

        //Assert
        (preferences.SlowMo, preferences.SlowMoSource).Should().Be((250f, PlayTestPreferenceSource.Default));
    }

    [Fact]
    public void Resolve_slow_mo_defaults_to_zero_when_headless()
        => (Resolve().SlowMo, Resolve().SlowMoSource).Should().Be((0f, PlayTestPreferenceSource.Default));

    [Theory]
    [InlineData("-1")]
    [InlineData("fast")]
    [InlineData("NaN")]
    public void Resolve_invalid_slow_mo_variable_names_it(string value)
    {
        //Act
        Action act = () => Resolve(null, null, new Dictionary<string, string> { ["CODEBRIX_PLAYTEST_SLOWMO"] = value });

        //Assert
        act.Should().Throw<ArgumentException>().WithMessage($"CODEBRIX_PLAYTEST_SLOWMO must be a finite, non-negative number of milliseconds; received '{value}'.");
    }

    [Fact]
    public void Resolve_invalid_slow_mo_code_names_the_option()
    {
        //Act
        Action act = () => Resolve(new PlayTestOptions { SlowMo = -5 });

        //Assert
        act.Should().Throw<ArgumentException>().WithMessage("PlayTestOptions.SlowMo must be*received '-5'.");
    }

    // Screenshot folder: code > --screenshotfolder > off (no environment variable or project property).

    [Fact]
    public void Resolve_screenshot_folder_code_beats_command_line()
    {
        //Arrange
        var commandLine = new Dictionary<string, object> { [PlayTestRunnerHooks.CommandLineScreenshotFolderSetting] = "/tmp/from-switch" };

        //Act
        var preferences = Resolve(new PlayTestOptions { ScreenshotFolder = "/tmp/from-code" }, commandLine);

        //Assert
        (preferences.ScreenshotFolder, preferences.ScreenshotFolderSource).Should().Be((Path.GetFullPath("/tmp/from-code"), PlayTestPreferenceSource.Code));
    }

    [Fact]
    public void Resolve_screenshot_folder_from_command_line()
    {
        //Act
        var preferences = Resolve(null, new Dictionary<string, object> { [PlayTestRunnerHooks.CommandLineScreenshotFolderSetting] = "/tmp/from-switch" });

        //Assert
        (preferences.ScreenshotFolder, preferences.ScreenshotFolderSource).Should().Be((Path.GetFullPath("/tmp/from-switch"), PlayTestPreferenceSource.CommandLine));
    }

    [Fact]
    public void Resolve_screenshot_folder_is_off_by_default()
        => (Resolve().ScreenshotFolder, Resolve().ScreenshotFolderSource).Should().Be(((string)null, PlayTestPreferenceSource.Default));

    [Fact]
    public void NormalizeFolder_expands_a_leading_tilde()
        => PreferenceResolver.NormalizeFolder("~/shots").Should().Be(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "shots"));

    [Fact]
    public void Resolve_names_shared_with_the_desktop_package_are_kept()
    {
        //Assert
        PreferenceResolver.OrientationVariable.Should().Be("CODEBRIX_PLAYTEST_ORIENTATION");
        PreferenceResolver.ThemeVariable.Should().Be("CODEBRIX_PLAYTEST_THEME");
        PreferenceResolver.HeadedVariable.Should().Be("CODEBRIX_PLAYTEST_HEADED");
        PreferenceResolver.AudibleVariable.Should().Be("CODEBRIX_PLAYTEST_AUDIBLE");
        PreferenceResolver.SlowMoVariable.Should().Be("CODEBRIX_PLAYTEST_SLOWMO");
        PreferenceResolver.OrientationProperty.Should().Be("CodeBrixPlayTestPreferredOrientation");
        PreferenceResolver.ThemeProperty.Should().Be("CodeBrixPlayTestPreferredTheme");
        PreferenceResolver.AudibleProperty.Should().Be("CodeBrixPlayTestAudible");
    }

    [Fact]
    public void ToString_lists_every_preference_with_its_source()
        => Resolve(new PlayTestOptions { Theme = ApplicationTheme.Dark }).ToString().Should()
            .Be("Browser=Chrome (Default), MissingBrowser=per test (Default), Orientation=Landscape (Default), Theme=Dark (Code), "
                + "Headless=True (Default), Audible=False (Default), SlowMo=0 (Default), ScreenshotFolder=off (Default)");
}
