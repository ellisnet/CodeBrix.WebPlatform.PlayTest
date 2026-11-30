using System.Threading.Tasks;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Hosting;

/// <summary>
/// One in-process fixture application (default options, quiet logs) for the Hosting tests that only read from it, so
/// they share its backend and its Chrome. Tests that need options of their own launch their own application.
/// </summary>
public sealed class SharedApplicationFixture : IAsyncLifetime
{
    /// <summary>The application.</summary>
    public PlayTestApplication Application { get; private set; }

    /// <inheritdoc/>
    public async ValueTask InitializeAsync()
    {
        Application = await HostingSite.LaunchAsync();
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        if (Application != null)
        {
            await Application.DisposeAsync();
        }
    }
}
