using System;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Tests.Runner;
using CodeBrix.WebPlatform.PlayTest.Tests.Support;
using SilverAssertions;
using Xunit;
using static CodeBrix.WebPlatform.PlayTest.Assertions;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Engine;

/// <summary>
/// The process-wide default time limit of the assertions. It runs alone (the runner-state collection): a changed default
/// would cut short the assertions of every test running at the same time (seen in the phase 7 gate: a network test's
/// assertion failed after 400 ms).
/// </summary>
[Trait("Category", "Integration")]
[Collection(RunnerStateCollection.Name)]
public class AssertionsTests
{
    [Fact]
    public async Task SetDefaultExpectTimeout_changes_the_time_limit_of_later_assertions()
    {
        //Arrange
        var (context, page) = await BrowserTest.OpenAsync(Browser.Chrome, "/locators", "Locators");
        await using var owner = context;
        Assertions.SetDefaultExpectTimeout(400);
        try
        {
            //Act
            Func<Task> wrong = () => Expect(page.GetByTestId("text-hello")).ToHaveTextAsync("Goodbye");

            //Assert
            (await wrong.Should().ThrowAsync<PlayTestAssertionException>()).Which.Message.Should().Contain("Timeout: 400 ms");
        }
        finally
        {
            Assertions.SetDefaultExpectTimeout(5000);
        }
    }
}
