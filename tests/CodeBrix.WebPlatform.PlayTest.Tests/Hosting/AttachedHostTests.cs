using System;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Hosting;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Hosting;

public class AttachedHostTests
{
    [Fact]
    public async Task AttachAsync_fails_when_nothing_answers()
    {
        //Arrange
        var address = HttpProbe.LoopbackAddress(HttpProbe.FreeLoopbackPort());

        //Act
        Func<Task> act = () => AttachedHost.AttachAsync(address.ToString(), 300);

        //Assert
        var message = (await act.Should().ThrowAsync<PlayTestException>()).Which.Message;
        TestContext.Current.TestOutputHelper?.WriteLine(message);
        message.Should().StartWith("Nothing answered at " + address + " within 300 ms.");
        message.Should().Contain("LaunchProcessAsync");
    }
}
