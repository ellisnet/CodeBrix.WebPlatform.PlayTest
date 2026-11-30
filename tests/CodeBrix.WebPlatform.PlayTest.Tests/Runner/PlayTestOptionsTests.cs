using CodeBrix.WebPlatform.PlayTest;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Runner;

// Code options are the highest level, so these hold whatever the process environment says.
public class PlayTestOptionsTests
{
    [Fact]
    public void ResolveOrientation_returns_the_code_value()
        => new PlayTestOptions { Orientation = ScreenOrientation.Portrait }.ResolveOrientation().Should().Be(ScreenOrientation.Portrait);

    [Fact]
    public void ResolveTheme_returns_the_code_value()
        => new PlayTestOptions { Theme = ApplicationTheme.Dark }.ResolveTheme().Should().Be(ApplicationTheme.Dark);

    [Fact]
    public void ResolveAudible_returns_the_code_value()
        => new PlayTestOptions { Audible = true }.ResolveAudible().Should().BeTrue();

    [Fact]
    public void ResolvePreferences_marks_code_values_with_their_source()
    {
        //Act
        var preferences = new PlayTestOptions { Browser = Browser.Edge, Headless = false, SlowMo = 5 }.ResolvePreferences();

        //Assert
        (preferences.Browser, preferences.BrowserSource).Should().Be((Browser.Edge, PlayTestPreferenceSource.Code));
        (preferences.Headless, preferences.HeadlessSource).Should().Be((false, PlayTestPreferenceSource.Code));
        (preferences.SlowMo, preferences.SlowMoSource).Should().Be((5f, PlayTestPreferenceSource.Code));
    }

    [Fact]
    public void Preferences_are_unset_by_default()
    {
        //Act
        var options = new PlayTestOptions();

        //Assert
        options.Browser.Should().BeNull();
        options.Orientation.Should().BeNull();
        options.Theme.Should().BeNull();
        options.Headless.Should().BeNull();
        options.SlowMo.Should().BeNull();
        options.ScreenshotFolder.Should().BeNull();
    }
}
