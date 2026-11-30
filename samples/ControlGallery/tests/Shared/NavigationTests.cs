using System.Text.RegularExpressions;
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
/// Moving between the gallery's pages: opening an address, the navigation's links, back, forward and reload, a page
/// that redirects by itself, a page that waits for the backend, an unknown address, and the layout's two orientations.
/// </summary>
[Collection(GalleryCollection.Name)]
public sealed class NavigationTests(GalleryFixture fixture) : ApplicationTests(fixture)
{
    [Fact]
    public async Task GotoAsync_answers_the_home_page_with_status_200()
    {
        var response = await Page.GotoAsync("/");

        response.Status.Should().Be(200);
        response.Ok.Should().BeTrue();
        (await response.HeaderValueAsync("content-security-policy")).Should().Contain("script-src 'self' 'wasm-unsafe-eval'");
        await Expect(Page).ToHaveTitleAsync("Home - Control Gallery");
        await Expect(Page).ToHaveURLAsync(BaseUrl + "/");
        await Expect(Id("site-name")).ToHaveTextAsync("Control Gallery");
    }

    [Fact]
    public async Task GotoAsync_waits_for_the_load_state_it_is_asked_for()
    {
        var response = await Page.GotoAsync("/locators", new() { WaitUntil = WaitUntilState.DOMContentLoaded });
        response.Status.Should().Be(200);

        await Page.WaitForLoadStateAsync(LoadState.Load);
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Locators");

        var markup = await Page.ContentAsync();
        markup.Should().Contain("<div id=\"main\"").And.Contain("data-testid=\"page-heading\"");
        Page.IsClosed.Should().BeFalse();
    }

    [Fact]
    public async Task Home_page_links_to_every_other_page()
    {
        await Page.GotoAsync("/");

        var pages = Page.GetByRole(AriaRole.List, new() { Name = "Pages" }).GetByRole(AriaRole.Link);
        await Expect(pages).ToHaveCountAsync(15);
        await Expect(pages.First).ToHaveTextAsync("Locators");
        await Expect(pages.Last).ToHaveTextAsync("Redirect");
        await Expect(pages.Nth(3)).ToHaveAttributeAsync("href", "/input");
    }

    [Theory]
    [InlineData("/locators", "Locators")]
    [InlineData("/actions", "Actions")]
    [InlineData("/forms", "Forms")]
    [InlineData("/input", "Keyboard and pointer")]
    [InlineData("/dialogs", "Dialogs and menus")]
    [InlineData("/files", "Files")]
    [InlineData("/clipboard", "Clipboard")]
    [InlineData("/network", "Network")]
    [InlineData("/state", "Sign-in and storage")]
    [InlineData("/environment", "Environment")]
    [InlineData("/popups", "Popups")]
    [InlineData("/canvas", "Canvas")]
    [InlineData("/audio", "Audio")]
    public async Task Every_page_has_its_title_heading_and_description(string path, string title)
    {
        await Page.GotoAsync(path);

        await Expect(Page).ToHaveTitleAsync(title + " - Control Gallery");
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync(title);
        await Expect(Id("page-description")).Not.ToBeEmptyAsync();
        await Expect(Page.GetByRole(AriaRole.Navigation, new() { Name = "Main" }).GetByRole(AriaRole.Link, new() { Name = title, Exact = true }))
            .ToContainClassAsync("font-semibold");
    }

    [Fact]
    public async Task Navigation_link_changes_the_address_and_back_and_forward_follow_it()
    {
        await Page.GotoAsync("/");
        var navigation = Page.GetByRole(AriaRole.Navigation, new() { Name = "Main" });

        await navigation.GetByRole(AriaRole.Link, new() { Name = "Forms" }).ClickAsync();
        await Expect(Page).ToHaveURLAsync(new Regex("/forms$"));
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Forms");

        await navigation.GetByRole(AriaRole.Link, new() { Name = "Clipboard" }).ClickAsync();
        await Expect(Page).ToHaveURLAsync(new Regex("/clipboard$"));

        await Page.GoBackAsync();
        await Expect(Page).ToHaveURLAsync(new Regex("/forms$"));
        await Expect(Page).ToHaveTitleAsync("Forms - Control Gallery");

        await Page.GoForwardAsync();
        await Expect(Page).ToHaveURLAsync(new Regex("/clipboard$"));
        Page.Url.Should().Be(BaseUrl + "/clipboard");
    }

    [Fact]
    public async Task ReloadAsync_loads_the_same_page_again()
    {
        await Page.GotoAsync("/actions");
        await Id("increment").ClickAsync();
        await Expect(Id("counter-value")).ToHaveTextAsync("Count: 1");

        var response = await Page.ReloadAsync();

        response.Status.Should().Be(200);
        await Expect(Page).ToHaveURLAsync(BaseUrl + "/actions");
        await Expect(Id("counter-value")).ToHaveTextAsync("Count: 0");
    }

    [Fact]
    public async Task Redirecting_page_moves_on_by_itself()
    {
        await Page.GotoAsync("/redirect");

        await Page.WaitForURLAsync("**/redirected");
        await Expect(Id("redirected-message")).ToHaveTextAsync("You were sent here by the redirecting page.");
        await Expect(Page).ToHaveTitleAsync("Redirected - Control Gallery");
    }

    [Fact]
    public async Task Slow_page_is_complete_once_the_backend_has_answered()
    {
        await Page.GotoAsync("/slow");

        await Expect(Id("slow-done")).ToBeVisibleAsync(new() { Timeout = 15000 });
        await Expect(Id("slow-data")).ToHaveTextAsync("Data: loaded after 1500 ms");
        await Expect(Id("slow-picture-state")).ToHaveTextAsync("Picture: loaded");
        await Expect(Page.GetByAltText("A picture the backend answers late")).ToBeVisibleAsync();
    }

    [Fact]
    public async Task Unknown_address_shows_the_page_not_found()
    {
        var response = await Page.GotoAsync("/no-such-page");

        response.Status.Should().Be(200);
        await Expect(Id("not-found-path")).ToHaveTextAsync("There is no page at /no-such-page.");
        await Page.GetByRole(AriaRole.Link, new() { Name = "Go to the home page" }).ClickAsync();
        await Expect(Page).ToHaveURLAsync(BaseUrl + "/");
    }

    [Fact]
    public async Task Layout_puts_the_navigation_beside_the_page_in_landscape_and_above_it_in_portrait()
    {
        await Page.GotoAsync("/");
        var navigation = Page.GetByRole(AriaRole.Navigation, new() { Name = "Main" });
        var content = Page.GetByRole(AriaRole.Main);
        await Expect(content).ToBeVisibleAsync();

        var navigationBox = await navigation.BoundingBoxAsync();
        var contentBox = await content.BoundingBoxAsync();
        (navigationBox.X + navigationBox.Width).Should().BeLessThanOrEqualTo(contentBox.X);

        await Page.SetViewportSizeAsync(1080, 1920);
        Page.ViewportSize.Width.Should().Be(1080);
        Page.ViewportSize.Height.Should().Be(1920);
        await Expect(navigation).ToHaveCSSAsync("margin-bottom", "16px");

        navigationBox = await navigation.BoundingBoxAsync();
        contentBox = await content.BoundingBoxAsync();
        (navigationBox.Y + navigationBox.Height).Should().BeLessThanOrEqualTo(contentBox.Y);
    }

    [Fact]
    public async Task Header_says_nobody_is_signed_in()
    {
        await Page.GotoAsync("/");

        await Expect(Id("header-user")).ToHaveTextAsync("Not signed in");
        await Expect(Id("header-user")).ToBeInViewportAsync();
    }
}
