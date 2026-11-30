using System;
using CodeBrix.WebPlatform.PlayTest;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Runner;

public class PlayTestOrientationAttributeTests
{
    [PlayTestOrientation(ScreenOrientation.Portrait)]
    private class PortraitClass
    {
        [PlayTestOrientation(ScreenOrientation.Landscape)]
        public void LandscapeMethod()
        {
        }

        public void NoMethodAttribute()
        {
        }
    }

    private class DerivedFromPortrait : PortraitClass
    {
    }

    private class NoAttributes
    {
        public void Plain()
        {
        }
    }

    [Fact]
    public void Resolve_row_trait_wins_over_every_attribute()
        => PlayTestOrientationAttribute.Resolve(typeof(PortraitClass).GetMethod(nameof(PortraitClass.LandscapeMethod)), typeof(PortraitClass), new[] { "portrait" })
            .Should().Be(ScreenOrientation.Portrait);

    [Fact]
    public void Resolve_method_wins_over_class()
        => PlayTestOrientationAttribute.Resolve(typeof(PortraitClass).GetMethod(nameof(PortraitClass.LandscapeMethod)), typeof(PortraitClass), null)
            .Should().Be(ScreenOrientation.Landscape);

    [Fact]
    public void Resolve_class_applies_when_method_has_none()
        => PlayTestOrientationAttribute.Resolve(typeof(PortraitClass).GetMethod(nameof(PortraitClass.NoMethodAttribute)))
            .Should().Be(ScreenOrientation.Portrait);

    [Fact]
    public void Resolve_base_class_applies_when_derived_class_has_none()
        => PlayTestOrientationAttribute.Resolve(typeof(DerivedFromPortrait).GetMethod(nameof(PortraitClass.NoMethodAttribute)), typeof(DerivedFromPortrait), null)
            .Should().Be(ScreenOrientation.Portrait);

    [Fact]
    public void Resolve_returns_null_with_no_requirement_anywhere()
        => PlayTestOrientationAttribute.Resolve(typeof(NoAttributes).GetMethod(nameof(NoAttributes.Plain)), typeof(NoAttributes), Array.Empty<string>())
            .Should().BeNull();

    [Fact]
    public void Resolve_rejects_a_row_requiring_both_orientations()
    {
        //Act
        Action act = () => PlayTestOrientationAttribute.Resolve(typeof(NoAttributes).GetMethod(nameof(NoAttributes.Plain)), typeof(NoAttributes), new[] { "Landscape", "Portrait" });

        //Assert
        act.Should().Throw<ArgumentException>().WithMessage("A test case cannot require both Landscape and Portrait.*");
    }

    [Fact]
    public void Resolve_rejects_an_unknown_row_value_naming_the_trait()
    {
        //Act
        Action act = () => PlayTestOrientationAttribute.Resolve(typeof(NoAttributes).GetMethod(nameof(NoAttributes.Plain)), typeof(NoAttributes), new[] { "sideways" });

        //Assert
        act.Should().Throw<ArgumentException>().WithMessage("PlayTestOrientation must be Landscape or Portrait; received 'sideways'.");
    }

    [Fact]
    public void Constructor_rejects_an_undefined_orientation()
    {
        //Act
        Action act = () => _ = new PlayTestOrientationAttribute((ScreenOrientation)9);

        //Assert
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void CaseTraitName_is_PlayTestOrientation()
        => PlayTestOrientationAttribute.CaseTraitName.Should().Be("PlayTestOrientation");
}
