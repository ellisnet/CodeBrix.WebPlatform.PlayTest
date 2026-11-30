using System;
using System.Collections.Generic;
using System.IO;
using CodeBrix.WebPlatform.PlayTest.Browsers;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Browsers;

public class BrowserFinderTests
{
    private const string Missing = "/nonexistent/codebrix-playtest/no-such-browser";

    [Theory]
    [InlineData(Browser.Chrome, "CODEBRIX_PLAYTEST_CHROME_PATH")]
    [InlineData(Browser.Edge, "CODEBRIX_PLAYTEST_EDGE_PATH")]
    [InlineData(Browser.Firefox, "CODEBRIX_PLAYTEST_FIREFOX_PATH")]
    public void EnvironmentVariableName_follows_the_family_pattern(Browser browser, string expected)
        => BrowserFinder.EnvironmentVariableName(browser).Should().Be(expected);

    [Theory]
    [InlineData(Browser.Chrome)]
    [InlineData(Browser.Edge)]
    [InlineData(Browser.Firefox)]
    public void Find_reports_not_found_when_the_variable_names_a_missing_file(Browser browser)
    {
        //Arrange
        var environment = new Dictionary<string, string> { [BrowserFinder.EnvironmentVariableName(browser)] = Missing, ["PATH"] = Environment.GetEnvironmentVariable("PATH") };

        //Act
        var result = BrowserFinder.Find(browser, null, name => environment.TryGetValue(name, out var value) ? value : null);

        //Assert
        result.Found.Should().BeFalse();
        result.Trace.Should().ContainSingle().Which.Should().Be(BrowserFinder.EnvironmentVariableName(browser) + ": " + Missing + " : absent");
        result.NotFoundMessage.Should().StartWith(browser + " was not found on this host.");
    }

    [Fact]
    public void Find_reports_not_found_for_a_missing_explicit_path_without_falling_back()
    {
        //Act
        var result = BrowserFinder.Find(Browser.Chrome, Missing, _ => null);

        //Assert
        result.Found.Should().BeFalse();
        result.Trace.Should().ContainSingle().Which.Should().StartWith("explicit executable path: " + Missing);
    }

    [Theory]
    [InlineData("Google Chrome 158.0.8127.88", "158.0.8127.88")]
    [InlineData("Microsoft Edge 158.0.4370.45 unknown", "158.0.4370.45")]
    [InlineData("Version=161.0", "161.0")]
    [InlineData("Mozilla Firefox 128.5.0esr", "128.5.0")]
    public void ParseVersion_reads_the_first_dotted_version(string text, string expected)
        => BrowserFinder.ParseVersion(text).Should().Be(Version.Parse(expected));

    [Fact]
    public void ParseVersion_returns_null_without_a_version()
        => BrowserFinder.ParseVersion("no version here").Should().BeNull();

    [Theory]
    [Trait("Category", "Integration")]
    [InlineData(Browser.Chrome)]
    [InlineData(Browser.Edge)]
    [InlineData(Browser.Firefox)]
    public void Find_finds_the_real_binary_of_each_installed_browser(Browser browser)
    {
        //Act
        var result = BrowserFinder.Find(browser, null, name => name.StartsWith("CODEBRIX_PLAYTEST_", StringComparison.Ordinal) ? null : Environment.GetEnvironmentVariable(name));

        //Assert
        result.Found.Should().BeTrue(string.Join(Environment.NewLine, result.Trace));
        var installation = result.Installation;
        File.Exists(installation.ExecutablePath).Should().BeTrue();
        installation.Version.Should().NotBeNull();
        installation.Version.Major.Should().BeGreaterThan(100);
        installation.VersionSource.Should().NotBeNullOrEmpty();
        if (OperatingSystem.IsLinux())
        {
            // Never a wrapper script.
            File.ReadAllBytes(installation.ExecutablePath).AsSpan(0, 4).ToArray().Should().Equal((byte)0x7F, (byte)'E', (byte)'L', (byte)'F');
        }
    }

    [Theory]
    [Trait("Category", "Integration")]
    [InlineData(Browser.Chrome, "/usr/bin/google-chrome")]
    [InlineData(Browser.Edge, "/usr/bin/microsoft-edge")]
    [InlineData(Browser.Firefox, "/usr/bin/firefox")]
    public void Find_resolves_an_explicit_wrapper_to_the_real_binary(Browser browser, string wrapper)
    {
        //Arrange
        Assert.SkipUnless(OperatingSystem.IsLinux() && File.Exists(wrapper), "Linux wrapper scripts only.");

        //Act
        var result = BrowserFinder.Find(browser, wrapper, _ => null);

        //Assert
        result.Found.Should().BeTrue();
        result.Installation.ExecutablePath.Should().NotBe(wrapper);
        result.Installation.FoundBy.Should().Be(BrowserFoundBy.ExplicitPath);
    }
}
