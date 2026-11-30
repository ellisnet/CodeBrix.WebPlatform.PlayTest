using System;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Engine;
using CodeBrix.WebPlatform.PlayTest.Tests.Support;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Engine;

public class PlayTestTests
{
    [Fact]
    public async Task CreateAsync_offers_chromium_and_firefox_by_name()
    {
        //Act
        using var playTest = await PlayTest.CreateAsync();

        //Assert
        playTest.Chromium.Name.Should().Be("chromium");
        playTest.Firefox.Name.Should().Be("firefox");
        playTest.Selectors.Should().NotBeNull();
    }

    [Theory]
    [InlineData("chromium", "chromium")]
    [InlineData("CHROMIUM", "chromium")]
    [InlineData("firefox", "firefox")]
    public async Task Indexer_finds_a_browser_type_by_name(string name, string expected)
    {
        //Act
        using var playTest = await PlayTest.CreateAsync();

        //Assert
        playTest[name].Name.Should().Be(expected);
    }

    [Theory]
    [InlineData("webkit")]
    [InlineData("safari")]
    public async Task Indexer_returns_null_for_a_browser_type_it_does_not_offer(string name)
    {
        //Act
        using var playTest = await PlayTest.CreateAsync();

        //Assert
        playTest[name].Should().BeNull();
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task Dispose_closes_every_browser_it_launched()
    {
        //Arrange
        var playTest = await PlayTest.CreateAsync();
        var browser = await playTest.Chromium.LaunchAsync(SharedBrowsers.LaunchOptions(Browser.Chrome));

        //Act
        playTest.Dispose();

        //Assert
        browser.IsConnected.Should().BeFalse();
        ((PlayTestImpl)playTest).Browsers.Should().BeEmpty();
    }

    [Fact]
    public async Task LaunchAsync_after_dispose_fails()
    {
        //Arrange
        var playTest = await PlayTest.CreateAsync();
        playTest.Dispose();

        //Act
        Func<Task> act = () => playTest.Chromium.LaunchAsync();

        //Assert
        await act.Should().ThrowAsync<ObjectDisposedException>();
    }
}
