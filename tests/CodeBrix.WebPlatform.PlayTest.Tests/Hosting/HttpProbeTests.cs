using System;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Hosting;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Hosting;

public class HttpProbeTests
{
    [Theory]
    [InlineData("http://127.0.0.1:5000", "http://127.0.0.1:5000/")]
    [InlineData("http://127.0.0.1:5000/", "http://127.0.0.1:5000/")]
    [InlineData("http://localhost:5000/app?x=1#top", "http://localhost:5000/app/")]
    [InlineData(" https://example.test/ ", "https://example.test/")]
    public void ToBaseAddress_gives_an_absolute_address_ending_in_a_slash(string url, string expected)
        => HttpProbe.ToBaseAddress(url, "url").ToString().Should().Be(expected);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("/forms")]
    [InlineData("ftp://127.0.0.1/")]
    public void ToBaseAddress_refuses_what_is_not_an_absolute_http_address(string url)
    {
        //Act
        Action act = () => HttpProbe.ToBaseAddress(url, "url");

        //Assert
        act.Should().Throw<ArgumentException>().Which.Message.Should().Contain("absolute http or https URL");
    }

    [Fact]
    public async Task IsListeningAsync_is_false_for_a_free_port()
        => (await HttpProbe.IsListeningAsync(HttpProbe.LoopbackAddress(HttpProbe.FreeLoopbackPort()))).Should().BeFalse();

    [Fact]
    public void FreeLoopbackPort_returns_a_port_number()
        => HttpProbe.FreeLoopbackPort().Should().BeInRange(1, 65535);
}
