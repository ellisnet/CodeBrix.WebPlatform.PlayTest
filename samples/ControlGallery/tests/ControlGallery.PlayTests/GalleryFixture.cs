using System.Text.Json;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest;
using ControlGallery.Api.State;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace ControlGallery.Tests;

/// <summary>
/// Starts what every test needs ONCE for the whole run, the CodeBrix.WebPlatform.PlayTest way: one call hosts the
/// gallery's backend inside this process on a free loopback port and gets the browser ready (Chrome by default,
/// headless, landscape 1920x1080, light theme, sound allowed to start without a click - the project's preferences).
/// Because the backend runs in this process, its state is read and cleared through its own services.
/// </summary>
public sealed class GalleryFixture : IAsyncLifetime
{
    /// <summary>The application under test: the hosted backend and the browser.</summary>
    public PlayTestApplication Application { get; private set; }

    /// <summary>The backend's address, without a trailing slash (http://127.0.0.1:port).</summary>
    public string BaseUrl => Application.BaseUrl.TrimEnd('/');

    /// <inheritdoc/>
    public async ValueTask InitializeAsync()
    {
        Application = await PlayTestApplication.LaunchAsync<ControlGallery.Api.Program>(new PlayTestOptions
        {
            // The backend's own log, warnings and errors only (as in the other test project).
            ConfigureWebHost = builder => builder.ConfigureLogging(logging => logging.SetMinimumLevel(LogLevel.Warning)),
        });
    }

    /// <summary>
    /// A new browser context (its own cookies and storage) with the application's settings: the project's viewport and
    /// theme, and the backend's address as the base of relative addresses. Options the caller sets win.
    /// </summary>
    /// <param name="options">Settings of the caller's own, or null.</param>
    /// <returns>The context.</returns>
    public Task<IBrowserContext> NewContextAsync(BrowserNewContextOptions options) => Application.NewContextAsync(options);

    /// <summary>Clears what the backend remembers, directly through its state service.</summary>
    /// <returns>The reset.</returns>
    public Task ResetAsync()
    {
        Application.Services.GetRequiredService<GalleryState>().Reset();
        return Task.CompletedTask;
    }

    /// <summary>What the backend remembers, read directly from its state service, as JSON (camel-case names).</summary>
    /// <returns>The state.</returns>
    public Task<JsonElement> BackendStateAsync()
    {
        var snapshot = Application.Services.GetRequiredService<GalleryState>().Snapshot();
        return Task.FromResult(JsonSerializer.SerializeToElement(snapshot, JsonSerializerOptions.Web));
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

/// <summary>The one collection every test class belongs to: the tests share the fixture and run one at a time.</summary>
[CollectionDefinition(Name)]
public sealed class GalleryCollection : ICollectionFixture<GalleryFixture>
{
    /// <summary>The collection's name.</summary>
    public const string Name = "Control Gallery";
}
