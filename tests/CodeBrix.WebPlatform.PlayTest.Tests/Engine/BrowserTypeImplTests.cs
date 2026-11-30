using System;
using System.IO;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Engine;
using CodeBrix.WebPlatform.PlayTest.Tests.Support;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Engine;

[Trait("Category", "Integration")]
public class BrowserTypeImplTests
{
    private const string Missing = "/nonexistent/codebrix-playtest/browser-program";

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task LaunchAsync_with_a_missing_executable_fails_with_the_not_found_reason(Browser browser)
    {
        //Arrange
        using var playTest = await PlayTest.CreateAsync();
        var options = SharedBrowsers.LaunchOptions(browser);
        options.ExecutablePath = Missing;

        //Act
        Func<Task> act = () => SharedBrowsers.TypeOf(playTest, browser).LaunchAsync(options);

        //Assert
        var thrown = await act.Should().ThrowAsync<PlayTestException>();
        thrown.Which.Message.Should().StartWith(browser + " was not found on this host.");
        thrown.Which.Message.Should().Contain(Missing);
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task LaunchAsync_starts_the_browser_and_close_ends_it(Browser browser)
    {
        //Arrange
        using var playTest = await PlayTest.CreateAsync();

        //Act
        var launched = await SharedBrowsers.TypeOf(playTest, browser).LaunchAsync(SharedBrowsers.LaunchOptions(browser));
        var connected = launched.IsConnected;
        var version = launched.Version;
        var process = ((BrowserImpl)launched).Backend.Process;
        await launched.CloseAsync();

        //Assert
        connected.Should().BeTrue();
        version.Should().MatchRegex(@"^\d+\.\d+");
        ((BrowserImpl)launched).Kind.Should().Be(browser);
        launched.IsConnected.Should().BeFalse();
        process.GetLeftovers().Should().BeEmpty();
        Directory.Exists(process.Folder.FullPath).Should().BeFalse();
    }

    [Theory]
    [InlineData("chromium", null, Browser.Chrome)]
    [InlineData("chromium", "chrome", Browser.Chrome)]
    [InlineData("chromium", "msedge", Browser.Edge)]
    [InlineData("firefox", null, Browser.Firefox)]
    public async Task BrowserFor_maps_the_channel_to_the_browser(string type, string channel, Browser expected)
    {
        //Arrange
        using var playTest = await PlayTest.CreateAsync();

        //Act
        var browser = ((BrowserTypeImpl)playTest[type]).BrowserFor(new BrowserTypeLaunchOptions { Channel = channel });

        //Assert
        browser.Should().Be(expected);
    }

    [Theory]
    [InlineData("chromium", "chrome-beta")]
    [InlineData("firefox", "msedge")]
    public async Task LaunchAsync_with_an_unknown_channel_fails(string type, string channel)
    {
        //Arrange
        using var playTest = await PlayTest.CreateAsync();

        //Act
        Func<Task> act = () => playTest[type].LaunchAsync(new BrowserTypeLaunchOptions { Channel = channel });

        //Assert
        (await act.Should().ThrowAsync<PlayTestException>()).Which.Message.Should().Contain(channel);
    }

    [Theory]
    [InlineData("chromium")]
    [InlineData("firefox")]
    public async Task ExecutablePath_is_the_installed_program(string type)
    {
        //Arrange
        using var playTest = await PlayTest.CreateAsync();

        //Act
        var path = playTest[type].ExecutablePath;

        //Assert
        File.Exists(path).Should().BeTrue(path);
    }
}
