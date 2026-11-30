using System.IO;
using System.Linq;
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
/// The Sign-in and storage page: a refused and an accepted sign-in, signing out, a preference in localStorage, the
/// cookies the context holds (the HttpOnly session cookie included), adding and clearing cookies, and a saved sign-in
/// state that a new context starts from, as a string and as a file.
/// </summary>
[Collection(GalleryCollection.Name)]
public sealed class StateTests(GalleryFixture fixture) : ApplicationTests(fixture)
{
    [Fact]
    public async Task A_wrong_password_is_refused_with_a_message()
    {
        await Page.GotoAsync("/state");
        await Page.GetByLabel("User name").FillAsync("alice");
        await Page.GetByLabel("Password").FillAsync("not-her-password");

        await Page.GetByRole(AriaRole.Button, new() { Name = "Sign in" }).ClickAsync();

        await Expect(Page.GetByRole(AriaRole.Alert)).ToHaveTextAsync("The user name or password is wrong.");
        await Expect(Id("signed-in-as")).ToHaveTextAsync("Not signed in");
        (await BackendStateAsync()).GetProperty("signIns").GetArrayLength().Should().Be(0);
    }

    [Fact]
    public async Task Signing_in_and_out_changes_who_the_pages_show()
    {
        await GallerySteps.SignInAsync(Page, GallerySteps.Alice);

        await Expect(Id("header-user")).ToHaveTextAsync("Signed in as Alice Example");
        (await BackendStateAsync()).GetProperty("signedInUsers")[0].GetString().Should().Be("alice");

        await Page.ReloadAsync();
        await Expect(Id("signed-in-as")).ToHaveTextAsync("Signed in as alice");

        await Page.GetByRole(AriaRole.Button, new() { Name = "Sign out" }).ClickAsync();
        await Expect(Id("signed-in-as")).ToHaveTextAsync("Not signed in");
        await Expect(Id("header-user")).ToHaveTextAsync("Not signed in");
        await Expect(Page.GetByRole(AriaRole.Form, new() { Name = "Sign in" })).ToBeVisibleAsync();
    }

    [Fact]
    public async Task A_preference_is_kept_in_local_storage_across_a_reload()
    {
        await Page.GotoAsync("/state");
        await Expect(Id("preference-value")).ToHaveTextAsync("Preference: (none)");

        await Page.GetByRole(AriaRole.Group, new() { Name = "Favourite colour" }).GetByLabel("green").CheckAsync();
        await Expect(Id("preference-value")).ToHaveTextAsync("Preference: green");
        (await Page.EvaluateAsync<string>("localStorage.getItem('gallery.preference')")).Should().Be("green");

        await Page.ReloadAsync();
        await Expect(Id("preference-value")).ToHaveTextAsync("Preference: green");
        await Expect(Page.GetByRole(AriaRole.Radio, new() { Name = "green" })).ToBeCheckedAsync();

        await Page.GetByRole(AriaRole.Button, new() { Name = "Clear the preference" }).ClickAsync();
        await Expect(Id("preference-value")).ToHaveTextAsync("Preference: (none)");
    }

    [Fact]
    public async Task CookiesAsync_shows_the_session_cookie_and_the_page_cookie()
    {
        await GallerySteps.SignInAsync(Page, GallerySteps.Alice);

        await Page.GetByRole(AriaRole.Button, new() { Name = "Set the page cookie" }).ClickAsync();

        await Expect(Id("page-cookies")).ToHaveTextAsync("Cookies visible to the page: gallery_page_cookie");
        var cookies = await Context.CookiesAsync();
        var session = cookies.Single(c => c.Name == "gallery_session");
        session.HttpOnly.Should().BeTrue();
        session.Path.Should().Be("/api");
        session.SameSite.Should().Be(SameSiteAttribute.Strict);
        var page = cookies.Single(c => c.Name == "gallery_page_cookie");
        page.Value.Should().Be("yes");
        page.HttpOnly.Should().BeFalse();
        (await Context.CookiesAsync(BaseUrl + "/api/auth/session")).Select(c => c.Name).Should().Contain("gallery_session");
    }

    [Fact]
    public async Task AddCookiesAsync_and_ClearCookiesAsync_change_what_the_page_sees()
    {
        await Context.AddCookiesAsync(new[] { new Cookie { Name = "added_by_test", Value = "1", Url = BaseUrl } });
        await Page.GotoAsync("/state");
        await Expect(Id("page-cookies")).ToHaveTextAsync("Cookies visible to the page: added_by_test");

        await GallerySteps.SignInAsync(Page, GallerySteps.Bob);
        await Context.ClearCookiesAsync();
        await Page.ReloadAsync();

        await Expect(Id("signed-in-as")).ToHaveTextAsync("Not signed in");
        await Expect(Id("page-cookies")).ToHaveTextAsync("Cookies visible to the page: (none)");
        (await Context.CookiesAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task A_new_context_starts_from_a_saved_sign_in_state()
    {
        await GallerySteps.SignInAsync(Page, GallerySteps.Alice);
        await Page.GetByLabel("blue").CheckAsync();
        await Expect(Id("preference-value")).ToHaveTextAsync("Preference: blue");

        var saved = await Context.StorageStateAsync();
        saved.Should().Contain("gallery_session").And.Contain("gallery.preference");

        var restored = await NewContextAsync(new() { StorageState = saved });
        var page = await restored.NewPageAsync();
        await page.GotoAsync("/state");

        await Expect(page.GetByTestId("signed-in-as")).ToHaveTextAsync("Signed in as alice");
        await Expect(page.GetByTestId("preference-value")).ToHaveTextAsync("Preference: blue");
    }

    [Fact]
    public async Task A_saved_sign_in_state_can_go_through_a_file()
    {
        var folder = Directory.CreateTempSubdirectory("control-gallery-");
        try
        {
            var path = Path.Combine(folder.FullName, "state.json");
            await GallerySteps.SignInAsync(Page, GallerySteps.Bob);
            await Context.StorageStateAsync(new() { Path = path });
            File.Exists(path).Should().BeTrue();

            var restored = await NewContextAsync(new() { StorageStatePath = path });
            var page = await restored.NewPageAsync();
            await page.GotoAsync("/network");

            await Expect(page.GetByTestId("header-user")).ToHaveTextAsync("Signed in as Bob Example");
            await Expect(page.GetByTestId("chat-as")).ToHaveTextAsync("Sending as bob");
        }
        finally
        {
            folder.Delete(true);
        }
    }
}
