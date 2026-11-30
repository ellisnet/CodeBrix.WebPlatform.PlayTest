using System.Linq;
using System.Text.Json;
using CodeBrix.WebPlatform.PlayTest.Engine;
using CodeBrix.WebPlatform.PlayTest.Protocols;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Engine;

public class StorageStateTests
{
    [Fact]
    public void ToJson_writes_the_familiar_property_names()
    {
        //Arrange
        var state = new StorageState();
        state.Cookies.Add(StorageState.FromBackend(new BackendCookie { Name = "n", Value = "v", Domain = "example.com", Path = "/", Expires = -1, HttpOnly = true, SameSite = "Strict" }));
        state.Origins.Add(new StorageStateOrigin { Origin = "http://example.com", LocalStorage = { new StorageStateItem { Name = "k", Value = "x" } } });

        //Act
        using var json = JsonDocument.Parse(state.ToJson());

        //Assert
        json.RootElement.EnumerateObject().Select(p => p.Name).Should().Equal("cookies", "origins");
        json.RootElement.GetProperty("cookies")[0].EnumerateObject().Select(p => p.Name).Should().Equal("name", "value", "domain", "path", "expires", "httpOnly", "secure", "sameSite");
        json.RootElement.GetProperty("origins")[0].EnumerateObject().Select(p => p.Name).Should().Equal("origin", "localStorage");
        json.RootElement.GetProperty("origins")[0].GetProperty("localStorage")[0].EnumerateObject().Select(p => p.Name).Should().Equal("name", "value");
    }

    [Fact]
    public void Parse_reads_the_familiar_shape_and_ignores_what_it_does_not_know()
    {
        //Arrange
        const string json = "{\"cookies\":[{\"name\":\"n\",\"value\":\"v\",\"domain\":\".example.com\",\"path\":\"/\",\"expires\":1767225600.5,\"httpOnly\":false,"
                            + "\"secure\":true,\"sameSite\":\"None\",\"partitionKey\":\"x\"}],\"origins\":[{\"origin\":\"http://example.com\",\"localStorage\":"
                            + "[{\"name\":\"k\",\"value\":\"x\"}],\"indexedDB\":[]}]}";

        //Act
        var state = StorageState.Parse(json, null);
        var cookie = state.BackendCookies().Single();

        //Assert
        cookie.Domain.Should().Be(".example.com");
        cookie.Expires.Should().Be(1767225600.5);
        cookie.Secure.Should().BeTrue();
        cookie.SameSite.Should().Be("None");
        state.Origins.Single().Items().Single().Should().Be(new System.Collections.Generic.KeyValuePair<string, string>("k", "x"));
    }

    [Fact]
    public void Parse_refuses_text_that_is_not_json_naming_its_source()
    {
        //Act
        System.Action act = () => StorageState.Parse("{", "/tmp/state.json");

        //Assert
        act.Should().Throw<PlayTestException>().Which.Message.Should().StartWith("The saved storage state in /tmp/state.json is not valid JSON");
    }

    [Theory]
    [InlineData("http://127.0.0.1:5000/", "http://127.0.0.1:5000")]
    [InlineData("https://example.com/path?q", "https://example.com")]
    [InlineData("about:blank", null)]
    [InlineData("data:text/html,x", null)]
    public void Normalize_gives_the_origin_of_an_http_address(string url, string origin)
        => StorageStateOrigin.Normalize(url).Should().Be(origin);
}
