using System;
using System.IO;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Browsers;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Browsers;

public class BrowserProcessTests
{
    [Fact]
    public async Task StartAsync_reports_an_early_exit_with_the_error_output_and_leaves_nothing_behind()
    {
        //Arrange
        // /bin/sh refuses Chromium's arguments at once ("Illegal option"), standing in for a browser that cannot start.
        Assert.SkipUnless(OperatingSystem.IsLinux() && File.Exists("/bin/sh"), "Linux only.");
        var root = Path.Combine(Path.GetTempPath(), "codebrix-playtest-tests-" + Guid.NewGuid().ToString("N"));
        var installation = BrowserFinder.Find(Browser.Chrome, "/bin/sh", _ => null).Installation;
        Func<Task> act = () => BrowserProcess.StartAsync(installation, new BrowserLaunchOptions { TemporaryRoot = root }, TestContext.Current.CancellationToken);

        try
        {
            //Act
            var thrown = (await act.Should().ThrowAsync<PlayTestException>()).And;

            //Assert
            thrown.Message.Should().Contain("before it opened its automation endpoint");
            thrown.Message.Should().Contain("Executable: ");
            thrown.Message.Should().Contain("Last lines of its error output:");
            Directory.GetDirectories(root).Should().BeEmpty();
        }
        finally
        {
            LaunchFolder.DeleteDirectory(root, 10);
        }
    }
}
