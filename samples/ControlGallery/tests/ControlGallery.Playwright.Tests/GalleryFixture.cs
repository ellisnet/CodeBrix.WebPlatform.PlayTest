using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Playwright;
using Xunit;

namespace ControlGallery.Tests;

/// <summary>
/// Starts what every test needs ONCE for the whole run, the Microsoft Playwright way: the gallery's backend inside
/// this process (Microsoft's WebApplicationFactory, with Kestrel on a free loopback port so that a real browser can
/// reach it), then the Playwright driver and the Google Chrome installed on this machine (headless).
/// </summary>
public sealed class GalleryFixture : IAsyncLifetime
{
    /// <summary>The fixed viewport of every page: landscape full HD at scale 1.</summary>
    public static readonly ViewportSize Landscape = new ViewportSize { Width = 1920, Height = 1080 };

    private GalleryBackend backend;
    private IPlaywright playwright;
    private HttpClient http;

    /// <summary>The backend's address, without a trailing slash (http://127.0.0.1:port).</summary>
    public string BaseUrl { get; private set; }

    /// <summary>The browser every test opens its contexts in.</summary>
    public IBrowser Browser { get; private set; }

    /// <inheritdoc/>
    public async ValueTask InitializeAsync()
    {
        backend = new GalleryBackend();
        backend.StartServer();
        var addresses = backend.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>().Addresses;
        BaseUrl = addresses.First().TrimEnd('/');
        http = new HttpClient { BaseAddress = new Uri(BaseUrl + "/") };

        playwright = await Playwright.CreateAsync();
        Browser = await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions
        {
            // The Google Chrome installed on this machine; Playwright's own browsers are never installed.
            Channel = "chrome",
            Headless = true,
            // The audio page starts its tone without a click when it is opened with ?autostart.
            Args = new[] { "--autoplay-policy=no-user-gesture-required" },
        });
    }

    /// <summary>
    /// A new browser context (a fresh browser profile: its own cookies and storage) with the gallery's settings:
    /// the landscape viewport, the light colour scheme and the backend's address as the base of relative addresses.
    /// Options the caller sets win.
    /// </summary>
    /// <param name="options">Settings of the caller's own, or null.</param>
    /// <returns>The context.</returns>
    public Task<IBrowserContext> NewContextAsync(BrowserNewContextOptions options)
    {
        var settings = options == null ? new BrowserNewContextOptions() : new BrowserNewContextOptions(options);
        settings.ViewportSize ??= Landscape;
        settings.ColorScheme ??= ColorScheme.Light;
        settings.BaseURL ??= BaseUrl;
        return Browser.NewContextAsync(settings);
    }

    /// <summary>Clears what the backend remembers (POST /api/test/reset).</summary>
    /// <returns>The reset.</returns>
    public async Task ResetAsync()
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "api/test/reset");
        request.Headers.Add("X-Requested-With", "ControlGallery");
        using var response = await http.SendAsync(request);
        response.EnsureSuccessStatusCode();
    }

    /// <summary>What the backend remembers (GET /api/test/state), as JSON.</summary>
    /// <returns>The state.</returns>
    public async Task<JsonElement> BackendStateAsync()
    {
        var text = await http.GetStringAsync("api/test/state");
        using var document = JsonDocument.Parse(text);
        return document.RootElement.Clone();
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        if (Browser != null)
        {
            await Browser.CloseAsync();
        }

        playwright?.Dispose();
        http?.Dispose();
        if (backend != null)
        {
            await backend.DisposeAsync();
        }
    }

    /// <summary>
    /// The backend on Kestrel: <c>UseKestrel</c> is called in the factory that is started (a subclass), never through
    /// <c>WithWebHostBuilder</c>, where the port would be ignored. (The backend's Program is named in full: the
    /// Microsoft.Playwright namespace has a Program class of its own.)
    /// </summary>
    private sealed class GalleryBackend : WebApplicationFactory<ControlGallery.Api.Program>
    {
        public GalleryBackend()
        {
            UseKestrel(options => options.Listen(IPAddress.Loopback, 0));
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.ConfigureLogging(logging => logging.SetMinimumLevel(LogLevel.Warning));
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
