using System;
using CodeBrix.WebPlatform.PlayTest.Emulation;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Emulation;

public class EmulationSettingsTests
{
    [Theory]
    [InlineData(ScreenOrientation.Landscape, 1920, 1080, false)]
    [InlineData(ScreenOrientation.Portrait, 1080, 1920, true)]
    public void For_gives_the_fixed_viewport_of_the_orientation(ScreenOrientation orientation, int width, int height, bool portrait)
    {
        //Act
        var settings = EmulationSettings.For(orientation, ColorScheme.Dark);

        //Assert
        settings.ViewportWidth.Should().Be(width);
        settings.ViewportHeight.Should().Be(height);
        settings.IsPortrait.Should().Be(portrait);
        settings.Scheme.Should().Be(ColorScheme.Dark);
    }

    [Fact]
    public void Null_colour_scheme_means_no_override()
        => new EmulationSettings(800, 600, ColorScheme.Null).Scheme.Should().BeNull();

    [Fact]
    public void With_methods_copy_and_change_one_setting()
    {
        //Arrange
        var settings = EmulationSettings.For(ScreenOrientation.Landscape, ColorScheme.Light);

        //Act
        var turned = settings.WithViewport(1080, 1920);
        var dark = settings.WithColorScheme(ColorScheme.Dark);

        //Assert
        turned.IsPortrait.Should().BeTrue();
        turned.Scheme.Should().Be(ColorScheme.Light);
        dark.ViewportWidth.Should().Be(1920);
        dark.Scheme.Should().Be(ColorScheme.Dark);
        settings.Scheme.Should().Be(ColorScheme.Light);
    }

    [Fact]
    public void Empty_viewport_is_refused()
    {
        //Act
        Action act = () => new EmulationSettings(0, 100, null);

        //Assert
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void RunEnvironment_defaults_are_the_landscape_viewport_and_light_theme()
    {
        //Act
        var settings = RunEnvironment.ContextSettings(null, null);

        //Assert
        settings.ViewportWidth.Should().Be(1920);
        settings.ViewportHeight.Should().Be(1080);
        settings.Scheme.Should().Be(ColorScheme.Light);
    }

    [Fact]
    public void RunEnvironment_launch_defaults_follow_the_run()
    {
        //Act
        var launch = RunEnvironment.LaunchSettings(null, out float slowMo);
        var headed = RunEnvironment.LaunchSettings(new BrowserTypeLaunchOptions { Headless = false }, out float headedSlowMo);
        RunEnvironment.LaunchSettings(new BrowserTypeLaunchOptions { SlowMo = 10 }, out float explicitSlowMo);

        //Assert
        launch.Headless.Should().BeTrue();
        launch.Muted.Should().BeTrue();
        launch.AllowAutoplay.Should().BeTrue();
        slowMo.Should().Be(0);
        headed.Headless.Should().BeFalse();
        headedSlowMo.Should().Be(250);
        explicitSlowMo.Should().Be(10);
    }

    [Fact]
    public void Locale_and_time_zone_survive_every_copy()
    {
        //Arrange
        var settings = EmulationSettings.Landscape.WithLocaleAndTimeZone("de-DE", "Europe/Berlin");

        //Act
        var copy = settings.WithViewport(1080, 1920).WithColorScheme(ColorScheme.Dark).WithTouch(true);

        //Assert
        copy.Locale.Should().Be("de-DE");
        copy.TimezoneId.Should().Be("Europe/Berlin");
        copy.ToString().Should().Contain("locale de-DE").And.Contain("time zone Europe/Berlin");
        EmulationSettings.Landscape.WithLocaleAndTimeZone("", null).Locale.Should().BeNull();
    }
}
