using System;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Engine;
using CodeBrix.WebPlatform.PlayTest.Hosting;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Hosting;

public partial class PlayTestApplicationTests
{
    [Theory]
    [MemberData(nameof(EachBrowser))]
    public async Task AttachAsync_tests_a_site_that_is_already_running(Browser browser)
    {
        //Arrange
        var attached = await PlayTestApplication.AttachAsync(shared.BaseUrl.TrimEnd('/'), new PlayTestOptions { Browser = browser });

        //Act
        var page = await attached.NewPageAsync();
        var status = await HostingSite.OpenAsync(page, "/forms", "Forms");
        await attached.DisposeAsync();

        //Assert
        attached.HostingMode.Should().Be(PlayTestHostingMode.Attached);
        attached.BaseUrl.Should().Be(shared.BaseUrl);
        attached.EnvironmentName.Should().BeNull();
        ((BrowserImpl)page.Context.Browser).Kind.Should().Be(browser);
        status.Should().Be(200);
        page.IsClosed.Should().BeTrue();
        // The attached site keeps running.
        (await HttpProbe.AnswersAsync(new Uri(shared.BaseUrl))).Should().BeTrue();
    }

    [Fact]
    public async Task Services_is_refused_for_an_attached_site()
    {
        //Arrange
        await using var attached = await PlayTestApplication.AttachAsync(shared.BaseUrl);

        //Act
        Action act = () => _ = attached.Services;

        //Assert
        act.Should().Throw<PlayTestException>().Which.Message.Should().Contain("LaunchAsync<TEntryPoint>");
    }

    [Fact]
    public async Task AttachAsync_rejects_an_address_that_is_not_absolute_http()
    {
        //Act
        Func<Task> relative = () => PlayTestApplication.AttachAsync("/forms");
        Func<Task> file = () => PlayTestApplication.AttachAsync("file:///tmp/site");

        //Assert
        await relative.Should().ThrowAsync<ArgumentException>();
        await file.Should().ThrowAsync<ArgumentException>();
    }
}
