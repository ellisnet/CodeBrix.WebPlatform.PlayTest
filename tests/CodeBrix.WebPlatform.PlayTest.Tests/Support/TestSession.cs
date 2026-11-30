using System.Threading.Tasks;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Support;

/// <summary>
/// The end of the test process: closes the shared browsers and stops the fixture application, so nothing of the
/// run is left running. Starting them is lazy (first use), so a run of unit tests alone starts neither.
/// </summary>
public sealed class TestSession : IAsyncLifetime
{
    /// <summary>Nothing to start.</summary>
    /// <returns>The work.</returns>
    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    /// <summary>Closes the shared browsers and stops the fixture application.</summary>
    /// <returns>The work.</returns>
    public async ValueTask DisposeAsync()
    {
        await SharedBrowsers.CloseAllAsync();
        await PlayTestSite.StopAsync();
    }
}
