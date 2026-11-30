extern alias PlayTestSiteBackend;

using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Engine;
using CodeBrix.WebPlatform.PlayTest.Tests.Support;
using Microsoft.Extensions.DependencyInjection;
using SilverAssertions;
using Xunit;
using static CodeBrix.WebPlatform.PlayTest.Assertions;
using SiteState = PlayTestSiteBackend::PlayTestSite.Api.State.SiteState;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Engine;

/// <summary>Cookies and saved sign-in state on the fixture's State page: two signed-in users, cookies read, added and cleared, a saved state restored.</summary>
public partial class BrowserContextImplTests
{
    private static Task<(BrowserContextImpl Context, PageImpl Page)> StateAsync(Browser browser, BrowserNewContextOptions options = null)
        => BrowserTest.OpenAsync(browser, "/state", "State", options);

    private static async Task SignInAsync(IPage page, string user)
    {
        await page.GetByTestId("user-name").FillAsync(user);
        await page.GetByTestId("password").FillAsync(user + "-password");
        await page.GetByTestId("sign-in").ClickAsync();
        await Expect(page.GetByTestId("signed-in-as")).ToHaveTextAsync("Signed in as " + user);
    }

    private static async Task ChooseAsync(IPage page, string colour)
    {
        await page.GetByTestId("preference-" + colour).CheckAsync();
        await Expect(page.GetByTestId("preference-value")).ToHaveTextAsync("Preference: " + colour);
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task Two_contexts_are_two_signed_in_users_who_never_see_each_others_cookies_or_storage(Browser browser)
    {
        //Arrange
        var (aliceContext, alice) = await StateAsync(browser);
        await using var aliceOwner = aliceContext;
        var (bobContext, bob) = await StateAsync(browser);
        await using var bobOwner = bobContext;

        //Act
        await SignInAsync(alice, "alice");
        await ChooseAsync(alice, "red");
        await SignInAsync(bob, "bob");
        await bob.ReloadAsync();
        await alice.ReloadAsync();

        //Assert
        await Expect(alice.GetByTestId("signed-in-as")).ToHaveTextAsync("Signed in as alice");
        await Expect(bob.GetByTestId("signed-in-as")).ToHaveTextAsync("Signed in as bob");
        await Expect(alice.GetByTestId("preference-value")).ToHaveTextAsync("Preference: red");
        await Expect(bob.GetByTestId("preference-value")).ToHaveTextAsync("Preference: (none)");
        var aliceSession = (await aliceContext.CookiesAsync()).Single(c => c.Name == "playtest_session").Value;
        var bobSession = (await bobContext.CookiesAsync()).Single(c => c.Name == "playtest_session").Value;
        aliceSession.Should().NotBe(bobSession);
        var state = (await PlayTestSite.GetAsync()).Services.GetRequiredService<SiteState>();
        state.SignedInUsers.Should().Contain("alice").And.Contain("bob");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task CookiesAsync_reads_the_HttpOnly_session_cookie_and_the_page_cookie_and_filters_by_address(Browser browser)
    {
        //Arrange
        var (context, page) = await StateAsync(browser);
        await using var owner = context;
        await SignInAsync(page, "alice");

        //Act
        await page.GetByTestId("set-page-cookie").ClickAsync();
        await Expect(page.GetByTestId("page-cookies")).ToHaveTextAsync("Cookies visible to the page: playtest_page_cookie");
        var cookies = await context.CookiesAsync();
        var forApi = await context.CookiesAsync(await BrowserTest.SiteUrlAsync("/api/auth/me"));
        var forPage = await context.CookiesAsync(new[] { await BrowserTest.SiteUrlAsync("/state") });

        //Assert
        var session = cookies.Single(c => c.Name == "playtest_session");
        session.HttpOnly.Should().BeTrue();
        session.Path.Should().Be("/api");
        session.SameSite.Should().Be(SameSiteAttribute.Strict);
        session.Domain.Should().Be("127.0.0.1");
        session.Expires.Should().Be(-1);
        var pageCookie = cookies.Single(c => c.Name == "playtest_page_cookie");
        pageCookie.Value.Should().Be("yes");
        pageCookie.HttpOnly.Should().BeFalse();
        pageCookie.Path.Should().Be("/");
        pageCookie.SameSite.Should().Be(SameSiteAttribute.Lax);
        forApi.Select(c => c.Name).Should().BeEquivalentTo(new[] { "playtest_session", "playtest_page_cookie" });
        forPage.Select(c => c.Name).Should().Equal("playtest_page_cookie");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task AddCookiesAsync_by_address_and_by_domain_reaches_the_page(Browser browser)
    {
        //Arrange
        var context = await BrowserTest.NewContextAsync(browser);
        await using var owner = context;
        var url = await BrowserTest.SiteUrlAsync("/state");
        var expires = (float)DateTimeOffset.UtcNow.AddDays(1).ToUnixTimeSeconds();

        //Act
        await context.AddCookiesAsync(new[]
        {
            new Cookie { Name = "added_by_url", Value = "1", Url = url },
            new Cookie { Name = "added_by_domain", Value = "2", Domain = "127.0.0.1", Path = "/", Expires = expires, SameSite = SameSiteAttribute.Lax },
        });
        var page = await context.NewPageAsync();
        await page.GotoAsync(url);
        await BrowserTest.WaitForTitleAsync(page, "State - PlayTest Site");

        //Assert
        await Expect(page.GetByTestId("page-cookies")).ToHaveTextAsync("Cookies visible to the page: added_by_domain, added_by_url");
        var byDomain = (await context.CookiesAsync()).Single(c => c.Name == "added_by_domain");
        byDomain.Expires.Should().BeApproximately(expires, 1);
        (await context.CookiesAsync()).Single(c => c.Name == "added_by_url").Path.Should().Be("/");
    }

    [Fact]
    public async Task AddCookiesAsync_refuses_a_cookie_without_an_address_or_a_domain_and_path()
    {
        //Arrange
        var context = await BrowserTest.NewContextAsync(Browser.Chrome);
        await using var owner = context;

        //Act
        Func<Task> act = () => context.AddCookiesAsync(new[] { new Cookie { Name = "x", Value = "y" } });

        //Assert
        (await act.Should().ThrowAsync<ArgumentException>()).Which.Message.Should().Be("Cookie should have a url or a domain/path pair");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task ClearCookiesAsync_with_a_filter_removes_only_the_matching_cookies(Browser browser)
    {
        //Arrange
        var context = await BrowserTest.NewContextAsync(browser);
        await using var owner = context;
        var url = await BrowserTest.SiteUrlAsync("/");
        await context.AddCookiesAsync(new[]
        {
            new Cookie { Name = "keep_me", Value = "1", Url = url },
            new Cookie { Name = "drop_me", Value = "2", Url = url },
            new Cookie { Name = "drop_too", Value = "3", Url = url },
        });

        //Act
        await context.ClearCookiesAsync(new() { Name = "drop_me" });
        var afterName = (await context.CookiesAsync()).Select(c => c.Name).OrderBy(n => n).ToList();
        await context.ClearCookiesAsync(new() { NameRegex = new Regex("^drop_") });
        var afterRegex = (await context.CookiesAsync()).Select(c => c.Name).ToList();
        await context.ClearCookiesAsync();

        //Assert
        afterName.Should().Equal("drop_too", "keep_me");
        afterRegex.Should().Equal("keep_me");
        (await context.CookiesAsync()).Should().BeEmpty();
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task ClearCookiesAsync_signs_the_user_out(Browser browser)
    {
        //Arrange
        var (context, page) = await StateAsync(browser);
        await using var owner = context;
        await SignInAsync(page, "bob");

        //Act
        await context.ClearCookiesAsync();
        await page.ReloadAsync();

        //Assert
        await Expect(page.GetByTestId("signed-in-as")).ToHaveTextAsync("Not signed in");
        await Expect(page.GetByTestId("page-cookies")).ToHaveTextAsync("Cookies visible to the page: (none)");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task A_saved_state_in_the_familiar_shape_starts_a_brand_new_context_signed_in_with_its_storage(Browser browser)
    {
        //Arrange
        var (context, page) = await StateAsync(browser);
        await using var owner = context;
        await SignInAsync(page, "alice");
        await ChooseAsync(page, "blue");

        //Act
        var saved = await context.StorageStateAsync();
        var restored = await BrowserTest.NewContextAsync(browser, new BrowserNewContextOptions { StorageState = saved });
        await using var restoredOwner = restored;
        var restoredPage = await restored.NewPageAsync();
        await restoredPage.GotoAsync(await BrowserTest.SiteUrlAsync("/state"));

        //Assert
        await Expect(restoredPage.GetByTestId("signed-in-as")).ToHaveTextAsync("Signed in as alice");
        await Expect(restoredPage.GetByTestId("preference-value")).ToHaveTextAsync("Preference: blue");
        using var json = JsonDocument.Parse(saved);
        var cookie = json.RootElement.GetProperty("cookies").EnumerateArray().Single(c => c.GetProperty("name").GetString() == "playtest_session");
        cookie.EnumerateObject().Select(p => p.Name).Should().BeEquivalentTo(new[] { "name", "value", "domain", "path", "expires", "httpOnly", "secure", "sameSite" });
        cookie.GetProperty("sameSite").GetString().Should().Be("Strict");
        var origin = json.RootElement.GetProperty("origins").EnumerateArray().Single();
        origin.GetProperty("origin").GetString().Should().Be((await PlayTestSite.GetAsync()).BaseUrl);
        var item = origin.GetProperty("localStorage").EnumerateArray().Single();
        item.GetProperty("name").GetString().Should().Be("playtest.preference");
        item.GetProperty("value").GetString().Should().Be("blue");
        restored.Pages.Should().ContainSingle();
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task A_saved_state_goes_through_a_file(Browser browser)
    {
        //Arrange
        var folder = Directory.CreateTempSubdirectory("codebrix-playtest-state-tests-");
        try
        {
            var path = Path.Combine(folder.FullName, "nested", "state.json");
            var (context, page) = await StateAsync(browser);
            await using var owner = context;
            await SignInAsync(page, "bob");
            await ChooseAsync(page, "green");

            //Act
            var text = await context.StorageStateAsync(new() { Path = path });
            var restored = await BrowserTest.NewContextAsync(browser, new BrowserNewContextOptions { StorageStatePath = path });
            await using var restoredOwner = restored;
            var restoredPage = await restored.NewPageAsync();
            await restoredPage.GotoAsync(await BrowserTest.SiteUrlAsync("/state"));

            //Assert
            (await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken)).Should().Be(text);
            await Expect(restoredPage.GetByTestId("signed-in-as")).ToHaveTextAsync("Signed in as bob");
            await Expect(restoredPage.GetByTestId("preference-value")).ToHaveTextAsync("Preference: green");
            await Expect(restoredPage.GetByTestId("header-user")).ToHaveTextAsync("Signed in as bob");
        }
        finally
        {
            folder.Delete(true);
        }
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task StorageStateAsync_reads_the_storage_of_an_origin_no_page_shows_any_more(Browser browser)
    {
        //Arrange
        var (context, page) = await StateAsync(browser);
        await using var owner = context;
        await ChooseAsync(page, "red");
        await page.GotoAsync("about:blank");

        //Act
        var saved = await context.StorageStateAsync();

        //Assert
        using var json = JsonDocument.Parse(saved);
        json.RootElement.GetProperty("origins").EnumerateArray().Single().GetProperty("localStorage")[0].GetProperty("value").GetString().Should().Be("red");
        context.Pages.Should().ContainSingle().Which.Should().BeSameAs(page);
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task SetStorageStateAsync_replaces_the_cookies_and_storage_of_a_context(Browser browser)
    {
        //Arrange
        var folder = Directory.CreateTempSubdirectory("codebrix-playtest-state-tests-");
        try
        {
            var path = Path.Combine(folder.FullName, "alice.json");
            var (aliceContext, alicePage) = await StateAsync(browser);
            await using (aliceContext)
            {
                await SignInAsync(alicePage, "alice");
                await aliceContext.StorageStateAsync(new() { Path = path });
            }
            var (context, page) = await StateAsync(browser);
            await using var owner = context;
            await SignInAsync(page, "bob");
            await ChooseAsync(page, "green");

            //Act
            await context.SetStorageStateAsync(path);
            await page.ReloadAsync();

            //Assert
            await Expect(page.GetByTestId("signed-in-as")).ToHaveTextAsync("Signed in as alice");
            await Expect(page.GetByTestId("preference-value")).ToHaveTextAsync("Preference: (none)");
        }
        finally
        {
            folder.Delete(true);
        }
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task A_state_written_by_hand_in_the_familiar_shape_loads_and_unknown_parts_are_ignored(Browser browser)
    {
        //Arrange
        var site = (await PlayTestSite.GetAsync()).BaseUrl;
        var json = "{\"cookies\":[{\"name\":\"playtest_page_cookie\",\"value\":\"yes\",\"domain\":\"127.0.0.1\",\"path\":\"/\",\"expires\":-1,"
                   + "\"httpOnly\":false,\"secure\":false,\"sameSite\":\"Lax\"}],\"origins\":[{\"origin\":\"" + site + "\",\"localStorage\":"
                   + "[{\"name\":\"playtest.preference\",\"value\":\"green\"}],\"indexedDB\":[]}]}";

        //Act
        var context = await BrowserTest.NewContextAsync(browser, new BrowserNewContextOptions { StorageState = json });
        await using var owner = context;
        var page = await context.NewPageAsync();
        await page.GotoAsync(site + "/state");

        //Assert
        await Expect(page.GetByTestId("preference-value")).ToHaveTextAsync("Preference: green");
        await Expect(page.GetByTestId("page-cookies")).ToHaveTextAsync("Cookies visible to the page: playtest_page_cookie");
    }

    [Fact]
    public async Task A_state_that_is_not_json_is_refused_naming_the_problem()
    {
        //Arrange
        var shared = await SharedBrowsers.GetAsync(Browser.Chrome);

        //Act
        Func<Task> act = () => shared.NewContextAsync(new BrowserNewContextOptions { StorageState = "not json" });

        //Assert
        (await act.Should().ThrowAsync<PlayTestException>()).Which.Message.Should().StartWith("The saved storage state is not valid JSON");
    }
}
