using System;
using System.Linq;
using System.Text.RegularExpressions;
using CodeBrix.WebPlatform.PlayTest.Engine;
using CodeBrix.WebPlatform.PlayTest.Protocols;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Engine;

public class CookieRulesTests
{
    private static BackendCookie Make(string name, string domain, string path, bool secure = false)
        => new BackendCookie { Name = name, Value = "v", Domain = domain, Path = path, Secure = secure, SameSite = "Lax" };

    [Fact]
    public void ForUrls_keeps_every_cookie_without_urls()
        => CookieRules.ForUrls(new[] { Make("a", "example.com", "/") }, Array.Empty<string>()).Should().ContainSingle();

    [Fact]
    public void ForUrls_matches_host_only_and_domain_cookies_by_host_and_path()
    {
        //Arrange
        var cookies = new[]
        {
            Make("host", "example.com", "/"),
            Make("domain", ".example.com", "/"),
            Make("api", "example.com", "/api"),
            Make("other", "other.test", "/"),
            Make("secure", "example.com", "/", secure: true),
        };

        //Act
        var forSub = CookieRules.ForUrls(cookies, new[] { "http://sub.example.com/x" }).Select(c => c.Name);
        var forApi = CookieRules.ForUrls(cookies, new[] { "http://example.com/api/me" }).Select(c => c.Name);
        var forApiPrefix = CookieRules.ForUrls(cookies, new[] { "http://example.com/apix" }).Select(c => c.Name);

        //Assert
        forSub.Should().Equal("domain");
        forApi.Should().Equal("host", "domain", "api");
        forApiPrefix.Should().Equal("host", "domain");
    }

    [Fact]
    public void ForUrls_gives_a_secure_cookie_to_a_loopback_address_over_http()
        => CookieRules.ForUrls(new[] { Make("secure", "127.0.0.1", "/", secure: true) }, new[] { "http://127.0.0.1:5000/" }).Should().ContainSingle();

    [Fact]
    public void ToWrite_turns_a_url_into_domain_path_and_secure()
    {
        //Act
        var cookie = CookieRules.ToWrite(new Cookie { Name = "n", Value = "v", Url = "https://example.com/app/page" });

        //Assert
        cookie.Domain.Should().Be("example.com");
        cookie.Path.Should().Be("/app/");
        cookie.Secure.Should().BeTrue();
        cookie.Expires.Should().Be(-1);
        cookie.SameSite.Should().BeNull();
    }

    [Theory]
    [InlineData(null, null, null, "Cookie should have a url or a domain/path pair")]
    [InlineData("http://example.com/", "example.com", null, "Cookie should have either url or domain")]
    [InlineData("http://example.com/", null, "/", "Cookie should have either url or path")]
    [InlineData("about:blank", null, null, "Blank page can not have cookie \"n\"")]
    public void ToWrite_refuses_a_malformed_cookie(string url, string domain, string path, string message)
    {
        //Act
        Action act = () => CookieRules.ToWrite(new Cookie { Name = "n", Value = "v", Url = url, Domain = domain, Path = path });

        //Assert
        act.Should().Throw<ArgumentException>().Which.Message.Should().Be(message);
    }

    [Fact]
    public void MatchesClearFilter_needs_every_given_part_to_match()
    {
        //Arrange
        var cookie = Make("session", "example.com", "/api");

        //Assert
        CookieRules.MatchesClearFilter(cookie, new BrowserContextClearCookiesOptions { Name = "session" }).Should().BeTrue();
        CookieRules.MatchesClearFilter(cookie, new BrowserContextClearCookiesOptions { NameRegex = new Regex("^sess") , Path = "/api" }).Should().BeTrue();
        CookieRules.MatchesClearFilter(cookie, new BrowserContextClearCookiesOptions { Name = "session", Domain = "other.test" }).Should().BeFalse();
        CookieRules.HasClearFilter(new BrowserContextClearCookiesOptions()).Should().BeFalse();
        CookieRules.HasClearFilter(null).Should().BeFalse();
    }

    [Fact]
    public void ToResult_maps_the_same_site_value()
    {
        //Act
        var result = CookieRules.ToResult(new BackendCookie { Name = "n", Value = "v", Domain = "d", Path = "/", SameSite = "Strict", HttpOnly = true });

        //Assert
        result.SameSite.Should().Be(SameSiteAttribute.Strict);
        result.HttpOnly.Should().BeTrue();
        result.Expires.Should().Be(-1);
    }
}
