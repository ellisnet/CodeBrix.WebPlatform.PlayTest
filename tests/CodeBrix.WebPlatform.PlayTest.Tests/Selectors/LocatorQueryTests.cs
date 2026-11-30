using CodeBrix.WebPlatform.PlayTest.Engine;
using CodeBrix.WebPlatform.PlayTest.Selectors;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Selectors;

public class LocatorQueryTests
{
    [Fact]
    public void Describe_writes_the_query_in_the_familiar_notation()
    {
        //Arrange
        var query = LocatorQuery.Root
            .Then(LocatorSteps.Role(AriaRole.Button, "Save", null, true, null, null, null, null, null, null, null, null, null))
            .Then(new HasTextStep { Matcher = TextMatcher.ForText("x", exact: false) })
            .Then(new NthStep { Index = 0 });

        //Act
        var text = query.Describe();

        //Assert
        text.Should().Be("GetByRole(AriaRole.Button, new() { Name = \"Save\", Exact = true }).Filter(new() { HasText = \"x\" }).First");
    }

    [Fact]
    public void Css_accepts_css_and_refuses_other_selector_engines()
    {
        //Act
        var css = (CssStep)LocatorSteps.Css("css=div.a");

        //Assert
        css.Selector.Should().Be("div.a");
        FluentActions.Invoking(() => LocatorSteps.Css("text=Hello")).Should().Throw<PlayTestException>().WithMessage("*not a CSS selector*");
        FluentActions.Invoking(() => LocatorSteps.Css("div >> span")).Should().Throw<PlayTestException>();
        FluentActions.Invoking(() => LocatorSteps.Css("//div")).Should().Throw<PlayTestException>();
    }
}
