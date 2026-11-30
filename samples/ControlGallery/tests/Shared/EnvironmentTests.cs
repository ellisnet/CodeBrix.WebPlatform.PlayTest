using System.Threading.Tasks;
#if PLAYWRIGHT
using Microsoft.Playwright;
using PlayTestException = Microsoft.Playwright.PlaywrightException;
#else
using CodeBrix.WebPlatform.PlayTest;
#endif
using SilverAssertions;
using Xunit;

namespace ControlGallery.Tests;

/// <summary>
/// The Environment page and the emulation a test controls: the fixed landscape viewport, a change to portrait during
/// a test, the light and dark colour schemes (by emulation and from the start of a context), the language and time
/// zone of a context, granted permissions, and evaluating expressions in the page.
/// </summary>
[Collection(GalleryCollection.Name)]
public sealed class EnvironmentTests(GalleryFixture fixture) : ApplicationTests(fixture)
{
    [Fact]
    public async Task Every_test_starts_landscape_at_scale_1_in_the_light_scheme()
    {
        await Page.GotoAsync("/environment");

        await Expect(Id("viewport-size")).ToHaveTextAsync("Viewport: 1920x1080");
        await Expect(Id("orientation")).ToHaveTextAsync("Orientation: landscape");
        await Expect(Id("pixel-ratio")).ToHaveTextAsync("Device pixel ratio: 1");
        await Expect(Id("color-scheme")).ToHaveTextAsync("Colour scheme: light");
        await Expect(Id("scheme-swatch")).ToHaveCSSAsync("background-color", "rgb(255, 255, 255)");
        Page.ViewportSize.Width.Should().Be(1920);
        Page.ViewportSize.Height.Should().Be(1080);
    }

    [Fact]
    public async Task SetViewportSizeAsync_turns_the_page_to_portrait()
    {
        await Page.GotoAsync("/environment");
        await Expect(Id("orientation")).ToHaveTextAsync("Orientation: landscape");

        await Page.SetViewportSizeAsync(1080, 1920);

        await Expect(Id("viewport-size")).ToHaveTextAsync("Viewport: 1080x1920");
        await Expect(Id("orientation")).ToHaveTextAsync("Orientation: portrait");
        await Expect(Id("environment-changes")).Not.ToHaveTextAsync("Changes seen: 0");
    }

    [Fact]
    public async Task EmulateMediaAsync_switches_the_whole_site_to_the_dark_scheme_and_back()
    {
        await Page.GotoAsync("/environment");
        await Expect(Id("color-scheme")).ToHaveTextAsync("Colour scheme: light");

        await Page.EmulateMediaAsync(new() { ColorScheme = ColorScheme.Dark });

        await Expect(Id("color-scheme")).ToHaveTextAsync("Colour scheme: dark");
        await Expect(Id("scheme-swatch")).ToHaveCSSAsync("background-color", "rgb(0, 0, 0)");
        (await Page.EvaluateAsync<bool>("matchMedia('(prefers-color-scheme: dark)').matches")).Should().BeTrue();

        await Page.EmulateMediaAsync(new() { ColorScheme = ColorScheme.Light });
        await Expect(Id("color-scheme")).ToHaveTextAsync("Colour scheme: light");
    }

    [Fact]
    public async Task A_context_can_start_in_the_dark_scheme()
    {
        var dark = await NewContextAsync(new() { ColorScheme = ColorScheme.Dark });
        var page = await dark.NewPageAsync();

        await page.GotoAsync("/environment");

        await Expect(page.GetByTestId("color-scheme")).ToHaveTextAsync("Colour scheme: dark");
        await Expect(page.GetByTestId("viewport-size")).ToHaveTextAsync("Viewport: 1920x1080");
    }

    [Fact]
    public async Task A_context_can_have_its_own_language_and_time_zone()
    {
        var german = await NewContextAsync(new() { Locale = "de-DE", TimezoneId = "Europe/Berlin" });
        var page = await german.NewPageAsync();

        await page.GotoAsync("/environment");

        await Expect(page.GetByTestId("language")).ToHaveTextAsync("Language: de-DE");
        await Expect(page.GetByTestId("time-zone")).ToHaveTextAsync("Time zone: Europe/Berlin");
        await Expect(page.GetByTestId("fixed-date")).ToContainTextAsync("15. März 2026");
        await Expect(page.GetByTestId("fixed-date")).ToContainTextAsync("13:00:00");
    }

    [Fact]
    public async Task GrantPermissionsAsync_grants_a_permission_the_page_can_read()
    {
        await Context.GrantPermissionsAsync(new[] { "geolocation" });

        await Page.GotoAsync("/environment");

        await Expect(Id("permission-geolocation")).ToHaveTextAsync("geolocation: granted");

        await Context.ClearPermissionsAsync();
        await Page.ReloadAsync();
        await Expect(Id("permission-geolocation")).Not.ToHaveTextAsync("geolocation: granted");
    }

    [Fact]
    public async Task EvaluateAsync_runs_expressions_and_functions_in_the_page()
    {
        await Page.GotoAsync("/environment");
        await Expect(Id("viewport-size")).ToBeVisibleAsync();

        (await Page.EvaluateAsync<int>("1 + 2")).Should().Be(3);
        (await Page.EvaluateAsync<int>("window.innerWidth")).Should().Be(1920);
        (await Page.EvaluateAsync<string>("document.title")).Should().Be("Environment - Control Gallery");
        (await Page.EvaluateAsync<int>("value => value * 2", 21)).Should().Be(42);
        (await Page.EvaluateAsync("({ answer: 42 })")).Value.GetProperty("answer").GetInt32().Should().Be(42);
        (await Id("viewport-size").EvaluateAsync<string>("element => element.tagName")).Should().Be("P");
        var permissions = Page.Locator("[data-testid^='permission-']");
        await Expect(permissions).ToHaveCountAsync(4);
        (await permissions.EvaluateAllAsync<int>("elements => elements.length")).Should().Be(4);
    }
}
