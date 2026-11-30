using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Engine;
using CodeBrix.WebPlatform.PlayTest.Tests.Support;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Engine;

public partial class PageImplTests
{
    public static TheoryData<Browser, ColorScheme, string> BrowsersAndSchemes()
    {
        var data = new TheoryData<Browser, ColorScheme, string>();
        foreach (var browser in new[] { Browser.Chrome, Browser.Edge, Browser.Firefox })
        {
            data.Add(browser, ColorScheme.Light, "light");
            data.Add(browser, ColorScheme.Dark, "dark");
        }
        return data;
    }

    private static async Task<PageImpl> OpenEnvironmentAsync(Browser browser, BrowserNewContextOptions options, List<IAsyncDisposable> owners)
    {
        var (context, page) = await BrowserTest.NewPageAsync(browser, options);
        owners.Add(context);
        await page.GotoAsync(await BrowserTest.SiteUrlAsync("/environment"));
        await BrowserTest.WaitForTextAsync(page, "viewport-size", "Viewport: ");
        return page;
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task New_page_has_the_fixed_landscape_viewport_at_scale_1(Browser browser)
    {
        //Arrange
        var owners = new List<IAsyncDisposable>();
        try
        {
            //Act
            var page = await OpenEnvironmentAsync(browser, null, owners);

            //Assert
            (await BrowserTest.WaitForTextAsync(page, "viewport-size")).Should().Be("Viewport: 1920x1080");
            (await BrowserTest.WaitForTextAsync(page, "orientation")).Should().Be("Orientation: landscape");
            (await BrowserTest.WaitForTextAsync(page, "pixel-ratio")).Should().Be("Device pixel ratio: 1");
            page.ViewportSize.Width.Should().Be(1920);
            page.ViewportSize.Height.Should().Be(1080);
            (await page.EvaluateAsync<int[]>("[screen.width, screen.height]")).Should().Equal(1920, 1080);
        }
        finally
        {
            foreach (var owner in owners)
            {
                await owner.DisposeAsync();
            }
        }
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task Context_with_a_portrait_viewport_is_portrait(Browser browser)
    {
        //Arrange
        var owners = new List<IAsyncDisposable>();
        try
        {
            //Act
            var page = await OpenEnvironmentAsync(browser, new BrowserNewContextOptions { ViewportSize = new ViewportSize { Width = 1080, Height = 1920 } }, owners);

            //Assert
            (await BrowserTest.WaitForTextAsync(page, "viewport-size")).Should().Be("Viewport: 1080x1920");
            (await BrowserTest.WaitForTextAsync(page, "orientation")).Should().Be("Orientation: portrait");
            (await page.EvaluateAsync<string>("screen.orientation.type")).Should().Be("portrait-primary");
        }
        finally
        {
            foreach (var owner in owners)
            {
                await owner.DisposeAsync();
            }
        }
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task SetViewportSizeAsync_turns_the_page_during_a_test(Browser browser)
    {
        //Arrange
        var owners = new List<IAsyncDisposable>();
        try
        {
            var page = await OpenEnvironmentAsync(browser, null, owners);

            //Act
            await page.SetViewportSizeAsync(1080, 1920);
            var portrait = await BrowserTest.WaitForTextAsync(page, "viewport-size", "Viewport: 1080x1920");
            var orientation = await BrowserTest.WaitForTextAsync(page, "orientation", "Orientation: portrait");
            await page.SetViewportSizeAsync(1920, 1080);
            var landscape = await BrowserTest.WaitForTextAsync(page, "viewport-size", "Viewport: 1920x1080");

            //Assert
            portrait.Should().Be("Viewport: 1080x1920");
            orientation.Should().Be("Orientation: portrait");
            landscape.Should().Be("Viewport: 1920x1080");
            page.ViewportSize.Width.Should().Be(1920);
        }
        finally
        {
            foreach (var owner in owners)
            {
                await owner.DisposeAsync();
            }
        }
    }

    [Theory]
    [MemberData(nameof(BrowsersAndSchemes))]
    public async Task Context_colour_scheme_is_what_the_page_sees(Browser browser, ColorScheme scheme, string expected)
    {
        //Arrange
        var owners = new List<IAsyncDisposable>();
        try
        {
            //Act
            var page = await OpenEnvironmentAsync(browser, new BrowserNewContextOptions { ColorScheme = scheme }, owners);

            //Assert
            (await BrowserTest.WaitForTextAsync(page, "color-scheme")).Should().Be("Colour scheme: " + expected);
        }
        finally
        {
            foreach (var owner in owners)
            {
                await owner.DisposeAsync();
            }
        }
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task Default_colour_scheme_is_the_runs_light_theme(Browser browser)
    {
        //Arrange
        var owners = new List<IAsyncDisposable>();
        try
        {
            //Act
            var page = await OpenEnvironmentAsync(browser, null, owners);

            //Assert
            PlayTestRun.Preferences.Theme.Should().Be(ApplicationTheme.Light);
            (await BrowserTest.WaitForTextAsync(page, "color-scheme")).Should().Be("Colour scheme: light");
        }
        finally
        {
            foreach (var owner in owners)
            {
                await owner.DisposeAsync();
            }
        }
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task EmulateMediaAsync_switches_the_colour_scheme_and_Null_returns_to_the_context(Browser browser)
    {
        //Arrange
        var owners = new List<IAsyncDisposable>();
        try
        {
            var page = await OpenEnvironmentAsync(browser, new BrowserNewContextOptions { ColorScheme = ColorScheme.Light }, owners);

            //Act
            await page.EmulateMediaAsync(new PageEmulateMediaOptions { ColorScheme = ColorScheme.Dark });
            var dark = await BrowserTest.WaitForTextAsync(page, "color-scheme", "Colour scheme: dark");
            await page.EmulateMediaAsync(new PageEmulateMediaOptions { ColorScheme = ColorScheme.Null });
            var back = await BrowserTest.WaitForTextAsync(page, "color-scheme", "Colour scheme: light");
            await page.EmulateMediaAsync();

            //Assert
            dark.Should().Be("Colour scheme: dark");
            back.Should().Be("Colour scheme: light");
            (await page.EvaluateAsync<bool>("matchMedia('(prefers-color-scheme: light)').matches")).Should().BeTrue();
        }
        finally
        {
            foreach (var owner in owners)
            {
                await owner.DisposeAsync();
            }
        }
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task Second_page_of_a_context_gets_the_context_settings(Browser browser)
    {
        //Arrange
        await using var context = await BrowserTest.NewContextAsync(browser, new BrowserNewContextOptions
        {
            ViewportSize = new ViewportSize { Width = 1080, Height = 1920 },
            ColorScheme = ColorScheme.Dark,
        });
        await context.NewPageAsync();

        //Act
        var second = await context.NewPageAsync();
        await second.GotoAsync(await BrowserTest.SiteUrlAsync("/environment"));

        //Assert
        (await BrowserTest.WaitForTextAsync(second, "viewport-size", "Viewport: ")).Should().Be("Viewport: 1080x1920");
        (await BrowserTest.WaitForTextAsync(second, "color-scheme")).Should().Be("Colour scheme: dark");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task BringToFrontAsync_makes_the_page_visible(Browser browser)
    {
        //Arrange
        await using var context = await BrowserTest.NewContextAsync(browser);
        var first = await context.NewPageAsync();
        await first.GotoAsync(await BrowserTest.SiteUrlAsync("/"));
        var second = await context.NewPageAsync();
        await second.GotoAsync(await BrowserTest.SiteUrlAsync("/"));

        //Act
        await first.BringToFrontAsync();

        //Assert
        (await first.EvaluateAsync<string>("document.visibilityState")).Should().Be("visible");
    }

    [Theory]
    [InlineData(Browser.Chrome)]
    [InlineData(Browser.Edge)]
    public async Task Context_colour_scheme_no_preference_matches_light_on_chromium(Browser browser)
    {
        //Arrange
        var (context, page) = await BrowserTest.NewPageAsync(browser, new BrowserNewContextOptions { ColorScheme = ColorScheme.NoPreference });
        await using var owner = context;

        //Act
        await page.GotoAsync(await BrowserTest.SiteUrlAsync("/environment"));
        var dark = await page.EvaluateAsync<bool>("matchMedia('(prefers-color-scheme: dark)').matches");

        //Assert
        dark.Should().BeFalse();
    }

    [Fact]
    public async Task Context_colour_scheme_no_preference_fails_on_firefox_with_the_capability_message()
    {
        //Arrange
        var shared = await SharedBrowsers.GetAsync(Browser.Firefox);

        //Act
        Func<Task> act = () => shared.NewContextAsync(new BrowserNewContextOptions { ColorScheme = ColorScheme.NoPreference });

        //Assert
        (await act.Should().ThrowAsync<PlayTestNotSupportedException>()).Which.Message
            .Should().Be("Emulating the \"no-preference\" colour scheme is not supported on Firefox; this test cannot pass on Firefox.");
    }
}
