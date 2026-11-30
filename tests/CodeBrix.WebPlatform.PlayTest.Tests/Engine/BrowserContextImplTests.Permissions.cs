using System;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Engine;
using CodeBrix.WebPlatform.PlayTest.Tests.Support;
using SilverAssertions;
using Xunit;
using static CodeBrix.WebPlatform.PlayTest.Assertions;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Engine;

/// <summary>
/// The context's locale, time zone and permissions as the fixture's Environment page reports them, and the clipboard on
/// its Clipboard page (written and read by the page, and copy and paste with the keyboard). The clipboard tests are in
/// this class on purpose: a class runs its tests one at a time, and a browser has one clipboard for all its contexts.
/// </summary>
public partial class BrowserContextImplTests
{
    private static Task<(BrowserContextImpl Context, PageImpl Page)> EnvironmentAsync(Browser browser, BrowserNewContextOptions options = null)
        => BrowserTest.OpenAsync(browser, "/environment", "Environment", options);

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task A_context_has_its_own_language_and_time_zone(Browser browser)
    {
        //Arrange
        var (context, page) = await EnvironmentAsync(browser, new BrowserNewContextOptions { Locale = "de-DE", TimezoneId = "Europe/Berlin" });
        await using var owner = context;

        //Assert
        await Expect(page.GetByTestId("language")).ToHaveTextAsync("Language: de-DE");
        await Expect(page.GetByTestId("time-zone")).ToHaveTextAsync("Time zone: Europe/Berlin");
        await Expect(page.GetByTestId("fixed-date")).ToContainTextAsync("15. März 2026");
        await Expect(page.GetByTestId("fixed-date")).ToContainTextAsync("13:00:00");
        (await page.EvaluateAsync<string>("(1234.5).toLocaleString()")).Should().Be("1.234,5");
        // A later change of the page's emulation keeps the context's language and time zone.
        await page.SetViewportSizeAsync(1080, 1920);
        await Expect(page.GetByTestId("orientation")).ToHaveTextAsync("Orientation: portrait");
        (await page.EvaluateAsync<string>("Intl.DateTimeFormat().resolvedOptions().timeZone")).Should().Be("Europe/Berlin");
        (await page.EvaluateAsync<string>("navigator.language")).Should().Be("de-DE");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task Two_contexts_keep_their_own_time_zones(Browser browser)
    {
        //Arrange
        var (tokyo, tokyoPage) = await EnvironmentAsync(browser, new BrowserNewContextOptions { TimezoneId = "Asia/Tokyo", Locale = "en-US" });
        await using var tokyoOwner = tokyo;
        var (paris, parisPage) = await EnvironmentAsync(browser, new BrowserNewContextOptions { TimezoneId = "Europe/Paris", Locale = "fr-FR" });
        await using var parisOwner = paris;

        //Assert
        await Expect(tokyoPage.GetByTestId("time-zone")).ToHaveTextAsync("Time zone: Asia/Tokyo");
        await Expect(parisPage.GetByTestId("time-zone")).ToHaveTextAsync("Time zone: Europe/Paris");
        await Expect(tokyoPage.GetByTestId("language")).ToHaveTextAsync("Language: en-US");
        await Expect(parisPage.GetByTestId("language")).ToHaveTextAsync("Language: fr-FR");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task An_invalid_time_zone_is_refused(Browser browser)
    {
        //Arrange
        var shared = await SharedBrowsers.GetAsync(browser);

        //Act
        Func<Task> act = () => shared.NewContextAsync(new BrowserNewContextOptions { TimezoneId = "Not/AZone" });

        //Assert
        (await act.Should().ThrowAsync<PlayTestException>()).Which.Message.Should().Be("Invalid timezone ID: Not/AZone");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task GrantPermissionsAsync_grants_a_permission_the_page_reads_and_ClearPermissionsAsync_takes_it_back(Browser browser)
    {
        //Arrange
        var context = await BrowserTest.NewContextAsync(browser);
        await using var owner = context;
        await context.GrantPermissionsAsync(new[] { "geolocation", "notifications" });
        var page = await context.NewPageAsync();

        //Act
        await page.GotoAsync(await BrowserTest.SiteUrlAsync("/environment"));
        await Expect(page.GetByTestId("permission-geolocation")).ToHaveTextAsync("geolocation: granted");
        await Expect(page.GetByTestId("permission-notifications")).ToHaveTextAsync("notifications: granted");
        await context.ClearPermissionsAsync();
        await page.ReloadAsync();

        //Assert
        await Expect(page.GetByTestId("permission-geolocation")).ToHaveTextAsync("geolocation: prompt");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task The_Permissions_option_and_an_Origin_grant_reach_only_their_origins(Browser browser)
    {
        //Arrange
        var site = (await PlayTestSite.GetAsync()).BaseUrl;
        var (fromOption, optionPage) = await EnvironmentAsync(browser, new BrowserNewContextOptions { Permissions = new[] { "camera" } });
        await using var optionOwner = fromOption;
        var other = await BrowserTest.NewContextAsync(browser);
        await using var otherOwner = other;
        await other.GrantPermissionsAsync(new[] { "geolocation" }, new() { Origin = "http://127.0.0.1:9" });
        var otherPage = await other.NewPageAsync();

        //Act
        await otherPage.GotoAsync(site + "/environment");

        //Assert
        await Expect(optionPage.GetByTestId("permission-camera")).ToHaveTextAsync("camera: granted");
        await Expect(otherPage.GetByTestId("permission-geolocation")).ToHaveTextAsync("geolocation: prompt");
    }

    [Fact]
    public async Task An_unknown_permission_is_refused()
    {
        //Arrange
        var context = await BrowserTest.NewContextAsync(Browser.Chrome);
        await using var owner = context;

        //Act
        Func<Task> act = () => context.GrantPermissionsAsync(new[] { "teleport" });

        //Assert
        (await act.Should().ThrowAsync<PlayTestException>()).Which.Message.Should().Be("Unknown permission: teleport");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task The_page_writes_and_reads_the_clipboard_without_a_prompt(Browser browser)
    {
        //Arrange
        var (context, page) = await BrowserTest.OpenAsync(browser, "/clipboard", "Clipboard");
        await using var owner = context;
        await context.GrantPermissionsAsync(new[] { "clipboard-read", "clipboard-write" });
        var text = "clipboard " + Guid.NewGuid().ToString("N").Substring(0, 8);

        //Act
        await page.GetByTestId("copy-text").FillAsync(text);
        await page.GetByTestId("copy-button").ClickAsync();
        await Expect(page.GetByTestId("clipboard-status")).ToHaveTextAsync("Copied: " + text);
        await page.GetByTestId("paste-button").ClickAsync();

        //Assert
        await Expect(page.GetByTestId("pasted-text")).ToHaveTextAsync("Pasted: " + text);
        (await page.EvaluateAsync<string>("navigator.clipboard.readText()")).Should().Be(text);
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task The_keyboard_copies_from_one_field_and_pastes_into_another(Browser browser)
    {
        //Arrange
        var (context, page) = await BrowserTest.OpenAsync(browser, "/clipboard", "Clipboard");
        await using var owner = context;
        await context.GrantPermissionsAsync(new[] { "clipboard-read", "clipboard-write" });
        var source = page.GetByTestId("source-field");
        var scratch = page.GetByTestId("scratch-field");

        //Act
        await source.FocusAsync();
        await page.Keyboard.PressAsync("ControlOrMeta+a");
        await page.Keyboard.PressAsync("ControlOrMeta+c");
        await Expect(page.GetByTestId("clipboard-status")).ToHaveTextAsync("copy event");
        await scratch.FocusAsync();
        await page.Keyboard.PressAsync("ControlOrMeta+v");

        //Assert
        await Expect(scratch).ToHaveValueAsync("Copy me with the keyboard");
        await Expect(page.GetByTestId("clipboard-log")).ToContainTextAsync("paste event");
        await Expect(page.GetByTestId("clipboard-status")).ToHaveTextAsync("input scratch=Copy me with the keyboard");
    }
}
