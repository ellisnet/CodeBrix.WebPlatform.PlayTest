using System.Collections.Generic;
using System.Text.Json;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest;
using Xunit;

namespace ControlGallery.Tests;

/// <summary>
/// The base of every test class, and the small helpers the shared tests use, written for
/// CodeBrix.WebPlatform.PlayTest. Every test starts with the backend's memory cleared and a fresh browser context and
/// page (landscape 1920x1080, light colour scheme); everything a test opens is closed after it.
/// </summary>
public abstract partial class ApplicationTests : IAsyncLifetime
{
    private readonly List<IBrowserContext> contexts = new List<IBrowserContext>();

    /// <summary>Creates the test class around the shared fixture.</summary>
    /// <param name="fixture">The backend and browser of the run.</param>
    protected ApplicationTests(GalleryFixture fixture)
    {
        Fixture = fixture;
    }

    /// <summary>The backend and browser of the run.</summary>
    protected GalleryFixture Fixture { get; }

    /// <summary>The test's browser context.</summary>
    protected IBrowserContext Context { get; private set; }

    /// <summary>The test's page.</summary>
    protected IPage Page { get; private set; }

    /// <summary>The backend's address, without a trailing slash.</summary>
    protected string BaseUrl => Fixture.BaseUrl;

    /// <summary>The element of a test id on the test's page.</summary>
    /// <param name="testId">The <c>data-testid</c>.</param>
    /// <returns>The locator.</returns>
    protected ILocator Id(string testId) => Page.GetByTestId(testId);

    /// <summary>The retrying assertions on a locator.</summary>
    /// <param name="locator">The locator.</param>
    /// <returns>The assertions.</returns>
    protected static ILocatorAssertions Expect(ILocator locator) => Assertions.Expect(locator);

    /// <summary>The retrying assertions on a page.</summary>
    /// <param name="page">The page.</param>
    /// <returns>The assertions.</returns>
    protected static IPageAssertions Expect(IPage page) => Assertions.Expect(page);

    /// <summary>
    /// Another browser context, for a second user: the gallery's settings unless the options say otherwise. It is
    /// closed after the test.
    /// </summary>
    /// <param name="options">Settings of the test's own, or null.</param>
    /// <returns>The context.</returns>
    protected async Task<IBrowserContext> NewContextAsync(BrowserNewContextOptions options = null)
    {
        var context = await Fixture.NewContextAsync(options);
        contexts.Add(context);
        return context;
    }

    /// <summary>Clears what the backend remembers.</summary>
    /// <returns>The reset.</returns>
    protected Task ResetAsync() => Fixture.ResetAsync();

    /// <summary>What the backend remembers, as JSON (camel-case names).</summary>
    /// <returns>The state.</returns>
    protected Task<JsonElement> BackendStateAsync() => Fixture.BackendStateAsync();

    /// <inheritdoc/>
    public async ValueTask InitializeAsync()
    {
        await ResetAsync();
        // The high-level shape: the application hands out a page in a fresh context of its own settings.
        Page = await Fixture.Application.NewPageAsync();
        Context = Page.Context;
        contexts.Add(Context);
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        foreach (var context in contexts)
        {
            await context.CloseAsync();
        }

        contexts.Clear();
    }
}
