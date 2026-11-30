using System;
using System.Linq;
using CodeBrix.WebPlatform.PlayTest;
using SilverAssertions;
using Xunit;

// Assembly level for the resolver tests: only classes and methods with no attribute of their own reach it.
[assembly: PlayTestBrowser(Browser.Edge, Browser.Firefox, WhenMissing = MissingBrowser.Skip)]

namespace CodeBrix.WebPlatform.PlayTest.Tests.Runner;

public class PlayTestBrowsersTests
{
    [PlayTestBrowser(Browser.Chrome)]
    private class ClassLevel
    {
        [PlayTestBrowser(Browser.Firefox)]
        public void MethodLevel()
        {
        }

        public void NoMethodAttribute()
        {
        }

        [PlayTestBrowser(Browser.Chrome)]
        [PlayTestBrowser(Browser.Firefox, WhenMissing = MissingBrowser.Skip)]
        public void ChromeRequiredFirefoxOptional()
        {
        }

        [PlayTestBrowser(Browser.Chrome, Browser.Firefox)]
        [PlayTestBrowser(Browser.Firefox)]
        public void FirefoxTwice()
        {
        }

        [PlayTestBrowser]
        public void NoBrowser()
        {
        }

        [PlayTestBrowser((Browser)42)]
        public void UnknownBrowser()
        {
        }
    }

    private class DerivedWithoutAttribute : ClassLevel
    {
    }

    private class NoAttributes
    {
        public void Plain()
        {
        }
    }

    private class BaseWithMethod
    {
        [PlayTestBrowser(Browser.Edge)]
        public virtual void Overridden()
        {
        }

        [PlayTestBrowser(Browser.Edge)]
        public virtual void InheritedOnly()
        {
        }
    }

    private class DerivedOverride : BaseWithMethod
    {
        [PlayTestBrowser(Browser.Firefox)]
        public override void Overridden()
        {
        }

        public override void InheritedOnly()
        {
        }
    }

    private static Browser[] Browsers(Type type, string method, Browser projectDefault = Browser.Chrome)
        => PlayTestBrowsers.Resolve(type.GetMethod(method), type, () => projectDefault).Select(r => r.Browser).ToArray();

    [Fact]
    public void Resolve_method_level_wins_over_class_level()
        => Browsers(typeof(ClassLevel), nameof(ClassLevel.MethodLevel)).Should().Equal(Browser.Firefox);

    [Fact]
    public void Resolve_class_level_applies_when_method_has_none()
        => Browsers(typeof(ClassLevel), nameof(ClassLevel.NoMethodAttribute)).Should().Equal(Browser.Chrome);

    [Fact]
    public void Resolve_base_class_level_applies_when_derived_class_has_none()
        => Browsers(typeof(DerivedWithoutAttribute), nameof(ClassLevel.NoMethodAttribute)).Should().Equal(Browser.Chrome);

    [Fact]
    public void Resolve_assembly_level_applies_when_class_and_method_have_none()
    {
        //Act
        var requests = PlayTestBrowsers.Resolve(typeof(NoAttributes).GetMethod(nameof(NoAttributes.Plain)), typeof(NoAttributes), () => Browser.Chrome);

        //Assert
        requests.Select(r => r.Browser).Should().Equal(Browser.Edge, Browser.Firefox);
        requests.Should().OnlyContain(r => r.WhenMissing == MissingBrowser.Skip && r.FromAttribute);
    }

    [Fact]
    public void Resolve_project_default_applies_when_no_level_has_an_attribute()
    {
        //Act
        var requests = PlayTestBrowsers.Resolve(typeof(object).GetMethod(nameof(ToString)), typeof(object), () => Browser.Edge);

        //Assert
        requests.Should().HaveCount(1);
        requests[0].Browser.Should().Be(Browser.Edge);
        requests[0].WhenMissing.Should().Be(MissingBrowser.Fail);
        requests[0].FromAttribute.Should().BeFalse();
    }

    [Fact]
    public void Resolve_merges_attributes_at_one_level_each_keeping_its_when_missing()
    {
        //Act
        var requests = PlayTestBrowsers.Resolve(typeof(ClassLevel).GetMethod(nameof(ClassLevel.ChromeRequiredFirefoxOptional)), typeof(ClassLevel), () => Browser.Chrome);

        //Assert
        requests.Select(r => r.Browser + ":" + r.WhenMissing).Should().Equal("Chrome:Fail", "Firefox:Skip");
    }

    [Fact]
    public void Resolve_override_attributes_beat_the_overridden_method()
        => Browsers(typeof(DerivedOverride), nameof(DerivedOverride.Overridden)).Should().Equal(Browser.Firefox);

    [Fact]
    public void Resolve_override_without_attributes_inherits_the_overridden_method()
        => Browsers(typeof(DerivedOverride), nameof(DerivedOverride.InheritedOnly)).Should().Equal(Browser.Edge);

    [Fact]
    public void Resolve_throws_when_a_browser_is_named_twice_at_one_level()
    {
        //Act
        Action act = () => Browsers(typeof(ClassLevel), nameof(ClassLevel.FirefoxTwice));

        //Assert
        act.Should().Throw<ArgumentException>().WithMessage("[PlayTestBrowser] on method FirefoxTwice names Firefox more than once.");
    }

    [Fact]
    public void Resolve_throws_when_an_attribute_names_no_browser()
    {
        //Act
        Action act = () => Browsers(typeof(ClassLevel), nameof(ClassLevel.NoBrowser));

        //Assert
        act.Should().Throw<ArgumentException>().WithMessage("[PlayTestBrowser] on method NoBrowser names no browser.");
    }

    [Fact]
    public void Resolve_throws_when_an_attribute_names_an_unknown_browser()
    {
        //Act
        Action act = () => Browsers(typeof(ClassLevel), nameof(ClassLevel.UnknownBrowser));

        //Assert
        act.Should().Throw<ArgumentException>().WithMessage("*unknown browser value 42*");
    }

    [Fact]
    public void Resolve_throws_on_a_null_method()
    {
        //Act
        Action act = () => PlayTestBrowsers.Resolve(null, typeof(ClassLevel));

        //Assert
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void MissingReason_is_the_documented_text()
        => PlayTestBrowsers.MissingReason(Browser.Firefox).Should().Be("This test requires Firefox, which was not found on this host.");

    [Fact]
    public void TraitName_is_PlayTestBrowser()
        => PlayTestBrowsers.TraitName.Should().Be("PlayTestBrowser");

    [Fact]
    public void Attribute_defaults_to_fail_when_missing()
        => new PlayTestBrowserAttribute(Browser.Chrome).WhenMissing.Should().Be(MissingBrowser.Fail);

    [Fact]
    public void Attribute_allows_multiple_on_method_class_and_assembly()
    {
        //Act
        var usage = (AttributeUsageAttribute)Attribute.GetCustomAttribute(typeof(PlayTestBrowserAttribute), typeof(AttributeUsageAttribute));

        //Assert
        usage.AllowMultiple.Should().BeTrue();
        usage.ValidOn.Should().Be(AttributeTargets.Method | AttributeTargets.Class | AttributeTargets.Assembly);
    }
}
