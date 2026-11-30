using CodeBrix.WebPlatform.PlayTest.Protocols;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Protocols;

public class BackendSupportTests
{
    [Theory]
    [InlineData("  PlayTest   protocol\n smoke ", "PlayTest protocol smoke")]
    [InlineData("\t\r\n", "")]
    [InlineData("One", "One")]
    [InlineData("a b", "a b")]
    public void NormalizeTitle_strips_and_collapses_ascii_whitespace(string text, string expected)
        => BackendSupport.NormalizeTitle(text).Should().Be(expected);
}
