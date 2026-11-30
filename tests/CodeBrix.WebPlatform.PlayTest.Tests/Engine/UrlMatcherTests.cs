using System;
using System.Text.RegularExpressions;
using CodeBrix.WebPlatform.PlayTest.Engine;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Engine;

public class UrlMatcherTests
{
    [Theory]
    [InlineData("**/redirected", "http://127.0.0.1:5000/redirected", true)]
    [InlineData("**/redirected", "http://127.0.0.1:5000/redirected/more", false)]
    [InlineData("http://127.0.0.1:5000/*", "http://127.0.0.1:5000/forms", true)]
    [InlineData("http://127.0.0.1:5000/*", "http://127.0.0.1:5000/a/b", false)]
    [InlineData("http://127.0.0.1:5000/**", "http://127.0.0.1:5000/a/b", true)]
    [InlineData("**/api/**/fast", "http://h/api/network/fast", true)]
    [InlineData("http://h/a/**/b", "http://h/a/b", true)]
    [InlineData("http://h/a/**/b", "http://h/a//b", false)]
    [InlineData("**/*.{png,svg}", "http://h/assets/picture.svg", true)]
    [InlineData("**/*.{png,svg}", "http://h/assets/picture.jpg", false)]
    [InlineData("**/search?q=1", "http://h/search?q=1", true)]
    [InlineData("**/search?q=1", "http://h/searchXq=1", false)]
    [InlineData("**/a\\*b", "http://h/a*b", true)]
    [InlineData("**/a\\*b", "http://h/aXb", false)]
    [InlineData("", "http://anything/", true)]
    public void Glob_follows_the_documented_rules(string glob, string url, bool expected)
        => UrlMatcher.Glob(glob, null).Matches(url).Should().Be(expected);

    [Fact]
    public void Glob_is_resolved_against_the_base_url()
    {
        //Act
        var matcher = UrlMatcher.Glob("/environment", "http://127.0.0.1:5000/app/");

        //Assert
        matcher.Matches("http://127.0.0.1:5000/environment").Should().BeTrue();
        matcher.Description.Should().Contain("http://127.0.0.1:5000/environment");
    }

    [Theory]
    [InlineData("http://h:1/app/", "items", "http://h:1/app/items")]
    [InlineData("http://h:1/app/", "/items", "http://h:1/items")]
    [InlineData("http://h:1/app/", "http://other/x", "http://other/x")]
    [InlineData(null, "/items", "/items")]
    [InlineData("http://h:1/", "**/x", "**/x")]
    public void Resolve_works_like_a_link(string baseUrl, string url, string expected)
        => UrlMatcher.Resolve(baseUrl, url).Should().Be(expected);

    [Fact]
    public void Pattern_matches_anywhere_in_the_url()
        => UrlMatcher.Pattern(new Regex("network/f")).Matches("http://h/api/network/fast").Should().BeTrue();

    [Fact]
    public void Predicate_receives_the_url()
        => UrlMatcher.Predicate(u => u.EndsWith("/x", StringComparison.Ordinal)).Matches("http://h/x").Should().BeTrue();

    [Theory]
    [InlineData("**/{a,{b}}")]
    [InlineData("**/a}")]
    [InlineData("**/{a")]
    public void Glob_with_unbalanced_braces_is_refused(string glob)
    {
        //Act
        Action act = () => UrlMatcher.Glob(glob, null);

        //Assert
        act.Should().Throw<ArgumentException>();
    }
}
