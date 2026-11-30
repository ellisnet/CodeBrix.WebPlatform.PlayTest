using System;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Browsers;
using CodeBrix.WebPlatform.PlayTest.Protocols;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Browsers;

/// <summary>Runs alone (no parallel collection): it sets a real environment variable of the test process.</summary>
[CollectionDefinition(nameof(ProcessEnvironmentCollection), DisableParallelization = true)]
public class ProcessEnvironmentCollection
{
}

/// <summary>The real environment variable override, as the phase 8 gate will use it to simulate a missing browser.</summary>
[Collection(nameof(ProcessEnvironmentCollection))]
public class BrowserFinderEnvironmentTests
{
    [Fact]
    public async Task LaunchAsync_fails_with_not_found_when_the_override_names_a_missing_file()
    {
        //Arrange
        var variable = BrowserFinder.EnvironmentVariableName(Browser.Firefox);
        var previous = Environment.GetEnvironmentVariable(variable);
        Environment.SetEnvironmentVariable(variable, "/nonexistent/codebrix-playtest/firefox");
        try
        {
            //Act
            var found = BrowserFinder.Find(Browser.Firefox);
            Func<Task> launch = () => BrowserBackends.LaunchAsync(Browser.Firefox, null, TestContext.Current.CancellationToken);

            //Assert
            found.Found.Should().BeFalse();
            (await launch.Should().ThrowAsync<PlayTestException>()).And.Message.Should().StartWith("Firefox was not found on this host.");
        }
        finally
        {
            Environment.SetEnvironmentVariable(variable, previous);
        }
    }
}
