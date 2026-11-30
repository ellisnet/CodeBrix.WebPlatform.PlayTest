using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Contracts;

public class BrowserTypeTests
{
    [Fact]
    public void BrowserType_names_match_the_familiar_values()
    {
        //Assert
        BrowserType.Chromium.Should().Be("chromium");
        BrowserType.Firefox.Should().Be("firefox");
    }
}
