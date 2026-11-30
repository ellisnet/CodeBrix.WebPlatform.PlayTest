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
/// The Popups page: a link with target="_blank" and window.open each open a new tab, which the test receives as a
/// page of its own, from the page and from the context.
/// </summary>
[Collection(GalleryCollection.Name)]
public sealed class PopupTests(GalleryFixture fixture) : ApplicationTests(fixture)
{
    [Fact]
    public async Task A_link_to_a_new_tab_opens_a_popup_page()
    {
        await Page.GotoAsync("/popups");

        var popup = await Page.RunAndWaitForPopupAsync(() => Page.GetByRole(AriaRole.Link, new() { Name = "Open the target in a new tab" }).ClickAsync());

        await Expect(popup.GetByTestId("popup-target-marker")).ToHaveTextAsync("This is the popup target page.");
        await Expect(popup.GetByTestId("popup-opened-by")).ToHaveTextAsync("Opened by: link");
        await Expect(popup.GetByTestId("popup-has-opener")).ToHaveTextAsync("Has opener: false");
        await Expect(popup).ToHaveTitleAsync("Popup target - Control Gallery");
        // The application's router keeps the query string it was opened with and drops it from the address.
        popup.Url.Should().Be(BaseUrl + "/popup-target");
        Context.Pages.Should().HaveCount(2);
    }

    [Fact]
    public async Task Window_open_opens_a_page_that_knows_its_opener()
    {
        await Page.GotoAsync("/popups");

        var popup = await Context.RunAndWaitForPageAsync(() => Page.GetByRole(AriaRole.Button, new() { Name = "Open with window.open" }).ClickAsync());

        await Expect(popup.GetByTestId("popup-opened-by")).ToHaveTextAsync("Opened by: window-open");
        await Expect(popup.GetByTestId("popup-has-opener")).ToHaveTextAsync("Has opener: true");
        (await popup.OpenerAsync()).Should().BeSameAs(Page);
        await Expect(Id("popups-status")).ToHaveTextAsync("window.open: opened");

        await popup.CloseAsync();
        popup.IsClosed.Should().BeTrue();
        Context.Pages.Should().HaveCount(1);
    }

    [Fact]
    public async Task WaitForPopupAsync_returns_a_popup_an_action_opens_after_it()
    {
        await Page.GotoAsync("/popups");
        var waiting = Page.WaitForPopupAsync();

        await Page.GetByRole(AriaRole.Link, new() { Name = "Open the target in a new tab" }).ClickAsync();

        var popup = await waiting;
        await popup.BringToFrontAsync();
        await Expect(popup.GetByTestId("popup-opened-by")).ToHaveTextAsync("Opened by: link");
        Context.Pages.Should().Contain(popup);
    }
}
