using System;
using CodeBrix.WebPlatform.PlayTest.Evidence;
using CodeBrix.WebPlatform.PlayTest.Protocols;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Evidence;

public class ScreenshotsTests
{
    [Fact]
    public void Plan_defaults_to_a_png_with_the_caret_hidden()
    {
        //Act
        var plan = Screenshots.Plan(Browser.Chrome, null, null, null, null, null, null, null);

        //Assert
        plan.Format.Should().Be("png");
        plan.Quality.Should().BeNull();
        plan.HideCaret.Should().BeTrue();
        plan.OmitBackground.Should().BeFalse();
        plan.StopAnimations.Should().BeFalse();
        plan.Stable.Should().BeFalse();
        plan.Path.Should().BeNull();
    }

    [Theory]
    [InlineData("shot.png", "png")]
    [InlineData("shot.PNG", "png")]
    [InlineData("shot.jpg", "jpeg")]
    [InlineData("deeper/shot.jpeg", "jpeg")]
    public void Plan_takes_the_format_from_the_path(string path, string format)
        => Screenshots.Plan(Browser.Chrome, null, path, null, null, null, null, null).Format.Should().Be(format);

    [Fact]
    public void Plan_lets_the_type_win_over_the_path()
        => Screenshots.Plan(Browser.Chrome, ScreenshotType.Png, "shot.jpg", null, null, null, null, null).Format.Should().Be("png");

    [Theory]
    [InlineData("shot.webp", "image/webp")]
    [InlineData("shot.gif", "image/gif")]
    [InlineData("shot", "application/octet-stream")]
    public void TypeOfPath_refuses_other_extensions_with_the_familiar_message(string path, string mime)
    {
        //Act
        Action act = () => Screenshots.TypeOfPath(path);

        //Assert
        act.Should().Throw<ArgumentException>().WithMessage("path: unsupported mime type \"" + mime + "\"");
    }

    [Fact]
    public void Plan_gives_the_familiar_default_qualities()
    {
        //Act
        var jpeg = Screenshots.Plan(Browser.Chrome, ScreenshotType.Jpeg, null, null, null, null, null, null);
        var webp = Screenshots.Plan(Browser.Chrome, ScreenshotType.Webp, null, null, null, null, null, null);
        var chosen = Screenshots.Plan(Browser.Chrome, ScreenshotType.Jpeg, null, 33, null, null, null, null);

        //Assert
        jpeg.Quality.Should().Be(80);
        webp.Quality.Should().Be(100);
        chosen.Quality.Should().Be(33);
    }

    [Fact]
    public void Plan_refuses_a_quality_for_a_png()
    {
        //Act
        Action act = () => Screenshots.Plan(Browser.Chrome, null, null, 50, null, null, null, null);

        //Assert
        act.Should().Throw<PlayTestException>().WithMessage("options.quality is unsupported for the png screenshots");
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(101)]
    public void Plan_refuses_a_quality_out_of_range(int quality)
    {
        //Act
        Action act = () => Screenshots.Plan(Browser.Chrome, ScreenshotType.Jpeg, null, quality, null, null, null, null);

        //Assert
        act.Should().Throw<PlayTestException>().WithMessage("Expected options.quality to be between 0 and 100 (inclusive), got " + quality);
    }

    [Fact]
    public void Plan_never_omits_the_background_of_a_jpeg()
        => Screenshots.Plan(Browser.Firefox, ScreenshotType.Jpeg, null, null, true, null, null, null).OmitBackground.Should().BeFalse();

    [Fact]
    public void Plan_refuses_a_transparent_background_on_firefox()
    {
        //Act
        Action act = () => Screenshots.Plan(Browser.Firefox, null, null, null, true, null, null, null);

        //Assert
        act.Should().Throw<PlayTestNotSupportedException>()
            .WithMessage("Taking a screenshot without the page's default background is not supported on Firefox; this test cannot pass on Firefox.");
    }

    [Fact]
    public void Plan_refuses_to_stop_animations_on_firefox()
    {
        //Act
        Action act = () => Screenshots.Plan(Browser.Firefox, null, null, null, null, null, ScreenshotAnimations.Disabled, null);

        //Assert
        act.Should().Throw<PlayTestNotSupportedException>()
            .WithMessage("Stopping animations for a screenshot is not supported on Firefox; this test cannot pass on Firefox.");
    }

    [Fact]
    public void Plan_follows_the_options_on_chromium()
    {
        //Act
        var plan = Screenshots.Plan(Browser.Edge, null, "a.png", null, true, ScreenshotCaret.Initial, ScreenshotAnimations.Disabled, true);

        //Assert
        plan.OmitBackground.Should().BeTrue();
        plan.HideCaret.Should().BeFalse();
        plan.StopAnimations.Should().BeTrue();
        plan.Stable.Should().BeTrue();
        plan.Path.Should().Be("a.png");
    }

    [Fact]
    public void CheckClip_refuses_a_clip_without_an_area()
    {
        //Act
        Action width = () => Screenshots.CheckClip(new Clip { Width = 0, Height = 5 });
        Action height = () => Screenshots.CheckClip(new Clip { Width = 5, Height = -1 });

        //Assert
        width.Should().Throw<PlayTestException>().WithMessage("Expected options.clip.width to be greater than 0.");
        height.Should().Throw<PlayTestException>().WithMessage("Expected options.clip.height to be greater than 0.");
    }

    [Fact]
    public void ScreenshotRect_TrimTo_keeps_the_part_inside_the_area()
    {
        //Act
        var trimmed = new ScreenshotRect(-10, 1000, 100, 200).TrimTo(1920, 1080);
        var outside = new ScreenshotRect(2000, 0, 10, 10).TrimTo(1920, 1080);

        //Assert
        (trimmed.X, trimmed.Y, trimmed.Width, trimmed.Height).Should().Be((0d, 1000d, 90d, 80d));
        outside.Should().BeNull();
    }

    [Fact]
    public void ScreenshotRect_EnclosingWholePixels_encloses_a_fractional_box()
    {
        //Act
        var whole = new ScreenshotRect(930.92, 10.0004, 320, 180).EnclosingWholePixels();

        //Assert
        (whole.X, whole.Y, whole.Width, whole.Height).Should().Be((930d, 10d, 321d, 180d));
    }
}
