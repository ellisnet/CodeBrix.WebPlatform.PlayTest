using System;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest;
using SilverAssertions;
using Xunit;

namespace ControlGallery.Tests;

/// <summary>
/// PLAYTEST ONLY (not in tests/Shared): one test, several browsers. [PlayTestFact] and [PlayTestTheory] run a test once
/// per browser that [PlayTestBrowser] names, each as its own result row ("... [Firefox]", trait PlayTestBrowser=Firefox).
/// The fixture's NewPageAsync opens the page in the CURRENT case's browser, so the test body names no browser.
/// A test that needs what one browser cannot do leaves that browser out of its list; what Firefox cannot do fails at
/// the call with a message saying so, never silently.
/// </summary>
[Collection(GalleryCollection.Name)]
public sealed class BrowserTests(GalleryFixture fixture) : ApplicationTests(fixture)
{
    [PlayTestTheory]
    [PlayTestBrowser(Browser.Chrome, Browser.Edge, Browser.Firefox)]
    [InlineData(GallerySteps.Alice, "Alice Example")]
    [InlineData(GallerySteps.Bob, "Bob Example")]
    public async Task Each_user_signs_in_and_sees_their_name_on_every_browser(string userName, string shownAs)
    {
        Fixture.Application.BrowserKind.Should().Be(PlayTestRun.CurrentBrowser.Value);

        await GallerySteps.SignInAsync(Page, userName);

        await Expect(Id("header-user")).ToHaveTextAsync("Signed in as " + shownAs);
    }

    // Firefox's protocol cannot read an element's accessible description, so this test names Chrome and Edge only.
    [PlayTestFact]
    [PlayTestBrowser(Browser.Chrome, Browser.Edge)]
    public async Task The_tooltip_is_the_accessible_description_of_its_button()
    {
        await Page.GotoAsync("/actions");
        var hover = Page.GetByRole(AriaRole.Button, new() { Name = "Hover me" });

        await hover.HoverAsync();

        await Expect(hover).ToHaveAccessibleDescriptionAsync("Tooltip text");
    }

    // What the same assertion does on Firefox: it fails at once, saying why (here the failure is what the test checks).
    [PlayTestFact]
    [PlayTestBrowser(Browser.Firefox)]
    public async Task On_Firefox_an_assertion_it_cannot_make_fails_saying_so()
    {
        await Page.GotoAsync("/actions");
        var hover = Page.GetByRole(AriaRole.Button, new() { Name = "Hover me" });
        await hover.HoverAsync();

        Func<Task> describe = () => Expect(hover).ToHaveAccessibleDescriptionAsync("Tooltip text");

        await describe.Should().ThrowAsync<PlayTestNotSupportedException>()
            .WithMessage("Reading an element's accessible name, description or role is not supported on Firefox; this test cannot pass on Firefox.");
    }
}
