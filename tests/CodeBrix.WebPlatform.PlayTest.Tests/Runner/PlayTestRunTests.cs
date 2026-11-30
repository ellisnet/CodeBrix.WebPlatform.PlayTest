using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Runner;

public class PlayTestRunTests
{
    private static async Task<(Browser? Browser, ScreenOrientation? Orientation)> ReadLaterAsync()
    {
        await Task.Delay(1, TestContext.Current.CancellationToken);
        return (PlayTestRun.CurrentBrowser, PlayTestRun.CurrentOrientation);
    }

    private static async Task SetInsideAsync()
    {
        await Task.Yield();
        PlayTestRunnerHooks.SetCurrentCase(Browser.Edge, ScreenOrientation.Landscape);
    }

    [Fact]
    public void CurrentBrowser_is_null_outside_a_case()
        => PlayTestRun.CurrentBrowser.Should().BeNull();

    [Fact]
    public async Task SetCurrentCase_flows_into_awaited_code()
    {
        //Arrange
        PlayTestRunnerHooks.SetCurrentCase(Browser.Firefox, ScreenOrientation.Portrait);
        try
        {
            //Act
            var seen = await ReadLaterAsync();

            //Assert
            seen.Should().Be((Browser.Firefox, ScreenOrientation.Portrait));
        }
        finally
        {
            PlayTestRunnerHooks.SetCurrentCase(null, null);
        }
    }

    [Fact]
    public async Task SetCurrentCase_inside_an_async_method_does_not_leak_to_the_caller()
    {
        //Act
        await SetInsideAsync();

        //Assert
        PlayTestRun.CurrentBrowser.Should().BeNull();
    }

    [Fact]
    public void SetCurrentCase_with_nulls_clears_the_case()
    {
        //Arrange
        PlayTestRunnerHooks.SetCurrentCase(Browser.Chrome, null);

        //Act
        PlayTestRunnerHooks.SetCurrentCase(null, null);

        //Assert
        PlayTestRun.CurrentBrowser.Should().BeNull();
        PlayTestRun.CurrentOrientation.Should().BeNull();
    }

    [Fact]
    public void TestAssembly_falls_back_to_the_entry_assembly()
        => PlayTestRun.TestAssembly.Should().NotBeNull();
}
