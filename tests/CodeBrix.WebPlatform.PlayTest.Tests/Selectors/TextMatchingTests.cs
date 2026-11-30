using System.Text.RegularExpressions;
using CodeBrix.WebPlatform.PlayTest.Selectors;
using SilverAssertions;
using Xunit;
using static CodeBrix.WebPlatform.PlayTest.Tests.Selectors.DomBuilder;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Selectors;

public class TextMatchingTests
{
    [Fact]
    public void NormalizeWhiteSpace_trims_collapses_and_drops_invisible_characters()
        => TextRules.NormalizeWhiteSpace("  Extra \n\t spaces​ and soft­hyphen ").Should().Be("Extra spaces and softhyphen");

    [Fact]
    public void TextMatcher_lax_is_a_case_insensitive_substring_of_the_normalised_text()
        => TextMatcher.ForText("hello,   PLAYTEST", exact: false).MatchesString("Say Hello, PlayTest!").Should().BeTrue();

    [Fact]
    public void TextMatcher_strict_needs_the_whole_normalised_text_and_its_case()
    {
        //Arrange
        var matcher = TextMatcher.ForText("Hello, PlayTest", exact: true);

        //Act
        bool same = matcher.MatchesString("  Hello,  PlayTest ");
        bool part = matcher.MatchesString("Hello, PlayTest!");
        bool other = matcher.MatchesString("hello, playtest");

        //Assert
        same.Should().BeTrue();
        part.Should().BeFalse();
        other.Should().BeFalse();
    }

    [Fact]
    public void TextMatcher_regex_tests_the_whole_text()
        => TextMatcher.ForRegex(new Regex(@"text \d+$")).Matches(new TextCache().Of(E("p", null, "Unique text 42"))).Should().BeTrue();

    [Fact]
    public void AttributeMatcher_is_exact_or_a_case_insensitive_substring()
    {
        //Act
        bool exact = AttributeMatcher.ForText("save", exact: true).Matches("Save");
        bool loose = AttributeMatcher.ForText("NICK", exact: false).Matches("Type a nickname");
        bool missing = AttributeMatcher.ForText("x", exact: false).Matches(null);

        //Assert
        exact.Should().BeFalse();
        loose.Should().BeTrue();
        missing.Should().BeFalse();
    }

    [Fact]
    public void Matches_prefers_the_deepest_element_whose_text_matches()
    {
        //Arrange
        var strong = E("strong", null, "bold");
        var paragraph = E("p", null, "Nested ", strong, " text");
        var cache = new TextCache();

        //Act
        var whole = cache.Matches(paragraph, TextMatcher.ForText("Nested bold", exact: false));
        var outer = cache.Matches(paragraph, TextMatcher.ForText("bold", exact: false));
        var inner = cache.Matches(strong, TextMatcher.ForText("bold", exact: false));

        //Assert
        whole.Should().Be(TextMatch.Self);
        outer.Should().Be(TextMatch.SelfAndChildren);
        inner.Should().Be(TextMatch.Self);
    }

    [Fact]
    public void Element_text_skips_scripts_and_styles_and_takes_a_button_inputs_value()
    {
        //Arrange
        var cache = new TextCache();
        var div = E("div", null, "Shown", E("script", null, "hidden()"), E("style", null, "p{}"));
        var input = E("input", A("type", "submit", "value", "Send it"));

        //Act
        var text = cache.Of(div).Full;
        var value = cache.Of(input).Full;

        //Assert
        text.Should().Be("Shown");
        value.Should().Be("Send it");
    }

    [Fact]
    public void Labels_come_from_labelledby_aria_label_or_label_elements()
    {
        //Arrange
        var snapshot = Page(
            E("label", A("for", "a"), "First name"), E("input", A("id", "a", "data-testid", "for")),
            E("label", null, "Last name", E("input", A("data-testid", "wrapped"))),
            E("span", A("id", "c"), "City"), E("input", A("aria-labelledby", "c", "data-testid", "labelledby")),
            E("ul", A("aria-label", "Fruits", "data-testid", "list")));
        var cache = new TextCache();

        //Act
        string Label(string id) => TextRules.NormalizeWhiteSpace(cache.Labels(snapshot, ById(snapshot, id))[0].Full);

        //Assert
        Label("for").Should().Be("First name");
        Label("wrapped").Should().Be("Last name");
        Label("labelledby").Should().Be("City");
        Label("list").Should().Be("Fruits");
    }
}
