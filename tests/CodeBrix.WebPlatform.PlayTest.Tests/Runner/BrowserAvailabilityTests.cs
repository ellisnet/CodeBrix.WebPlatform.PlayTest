using System;
using System.Collections.Generic;
using System.IO;
using CodeBrix.WebPlatform.PlayTest;
using CodeBrix.WebPlatform.PlayTest.Tests.Browsers;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Runner;

/// <summary>
/// The runner's availability seam over the real browser discovery. The discovery rules themselves (install
/// paths, PATH names, wrapper scripts) are covered by BrowserFinderTests. In the process-environment
/// collection: one test sets a process-wide environment variable, which must not race the browser tests.
/// </summary>
[Collection(nameof(ProcessEnvironmentCollection))]
public class BrowserAvailabilityTests
{
    private const string Missing = "/nonexistent/codebrix-playtest/browser";

    private static Func<string, string> Environment(Dictionary<string, string> values)
        => name => values.TryGetValue(name, out var value) ? value : System.Environment.GetEnvironmentVariable(name);

    [Theory]
    [InlineData(Browser.Chrome)]
    [InlineData(Browser.Edge)]
    [InlineData(Browser.Firefox)]
    public void DefaultProbe_override_naming_a_missing_file_means_not_found_even_when_installed(Browser browser)
    {
        //Arrange
        var variable = BrowserAvailability.OverrideVariableName(browser);

        //Act
        var result = BrowserAvailability.DefaultProbe(browser, Environment(new() { [variable] = Missing }));

        //Assert
        result.Found.Should().BeFalse();
        result.ExecutablePath.Should().Be(Missing);
        result.Detail.Should().Contain(variable);
    }

    [Theory]
    [InlineData(Browser.Chrome)]
    [InlineData(Browser.Edge)]
    [InlineData(Browser.Firefox)]
    public void DefaultProbe_without_override_finds_the_installed_browser(Browser browser)
    {
        //Arrange
        var variable = BrowserAvailability.OverrideVariableName(browser);

        //Act
        var result = BrowserAvailability.DefaultProbe(browser, Environment(new() { [variable] = null }));

        //Assert
        result.Found.Should().BeTrue(result.Detail);
        File.Exists(result.ExecutablePath).Should().BeTrue();
    }

    [Fact]
    public void DefaultProbe_override_naming_an_installed_browser_is_found()
    {
        //Arrange
        var installed = BrowserAvailability.DefaultProbe(Browser.Chrome, Environment(new() { ["CODEBRIX_PLAYTEST_CHROME_PATH"] = null })).ExecutablePath;

        //Act
        var result = BrowserAvailability.DefaultProbe(Browser.Chrome, Environment(new() { ["CODEBRIX_PLAYTEST_CHROME_PATH"] = installed }));

        //Assert
        result.Found.Should().BeTrue();
        result.ExecutablePath.Should().Be(installed);
    }

    [Fact]
    public void DefaultProbe_empty_override_falls_through_to_discovery()
        => BrowserAvailability.DefaultProbe(Browser.Chrome, Environment(new() { ["CODEBRIX_PLAYTEST_CHROME_PATH"] = "" })).Found.Should().BeTrue();

    [Theory]
    [InlineData(Browser.Chrome, "CODEBRIX_PLAYTEST_CHROME_PATH")]
    [InlineData(Browser.Edge, "CODEBRIX_PLAYTEST_EDGE_PATH")]
    [InlineData(Browser.Firefox, "CODEBRIX_PLAYTEST_FIREFOX_PATH")]
    public void OverrideVariableName_is_per_browser(Browser browser, string name)
        => BrowserAvailability.OverrideVariableName(browser).Should().Be(name);

    [Fact]
    public void Find_caches_answers_until_the_probe_is_replaced()
    {
        //Arrange
        var calls = 0;
        try
        {
            BrowserAvailability.Probe = b => new BrowserProbeResult(b, ++calls % 2 == 1, null, "fake");

            //Act
            var first = BrowserAvailability.IsInstalled(Browser.Edge);
            var second = BrowserAvailability.IsInstalled(Browser.Edge);

            //Assert
            first.Should().BeTrue();
            second.Should().BeTrue();
            calls.Should().Be(1);
        }
        finally
        {
            BrowserAvailability.Probe = null;
        }
    }

    [Fact]
    public void IsInstalled_honours_the_real_override_environment_variable()
    {
        //Arrange
        var before = System.Environment.GetEnvironmentVariable("CODEBRIX_PLAYTEST_EDGE_PATH");
        try
        {
            System.Environment.SetEnvironmentVariable("CODEBRIX_PLAYTEST_EDGE_PATH", Missing);
            BrowserAvailability.Probe = null;

            //Act
            var withMissing = PlayTestBrowsers.IsInstalled(Browser.Edge);
            System.Environment.SetEnvironmentVariable("CODEBRIX_PLAYTEST_EDGE_PATH", null);
            BrowserAvailability.Probe = null;
            var withoutOverride = PlayTestBrowsers.IsInstalled(Browser.Edge);

            //Assert
            withMissing.Should().BeFalse();
            withoutOverride.Should().BeTrue();
        }
        finally
        {
            System.Environment.SetEnvironmentVariable("CODEBRIX_PLAYTEST_EDGE_PATH", before);
            BrowserAvailability.Probe = null;
        }
    }
}
