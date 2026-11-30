using System;
using System.Linq;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Engine;
using CodeBrix.WebPlatform.PlayTest.Tests.Support;
using SilverAssertions;
using Xunit;
using static CodeBrix.WebPlatform.PlayTest.Assertions;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Engine;

/// <summary>Several pages in one context: popups by link and by window.open, the Page and Popup events and their waiters, openers, tabs in front.</summary>
public partial class BrowserContextImplTests
{
    private static Task<(BrowserContextImpl Context, PageImpl Page)> PopupsAsync(Browser browser, BrowserNewContextOptions options = null)
        => BrowserTest.OpenAsync(browser, "/popups", "Popups", options);

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task RunAndWaitForPopupAsync_returns_the_new_tab_of_a_link_without_a_window_opener(Browser browser)
    {
        //Arrange
        var (context, page) = await PopupsAsync(browser);
        await using var owner = context;

        //Act
        var popup = await page.RunAndWaitForPopupAsync(() => page.GetByRole(AriaRole.Link, new() { Name = "Open the target in a new tab" }).ClickAsync());

        //Assert
        await Expect(popup.GetByTestId("popup-target-marker")).ToHaveTextAsync("This is the popup target page.");
        await Expect(popup.GetByTestId("popup-opened-by")).ToHaveTextAsync("Opened by: link");
        await Expect(popup.GetByTestId("popup-has-opener")).ToHaveTextAsync("Has opener: false");
        await Expect(popup).ToHaveTitleAsync("Popup target - PlayTest Site");
        popup.Url.Should().Be(await BrowserTest.SiteUrlAsync("/popup-target"));
        popup.Context.Should().BeSameAs(context);
        context.Pages.Should().HaveCount(2).And.Contain(popup);
        // The page has no window.opener (target=_blank implies noopener), but the browser reports which page opened
        // the tab, and OpenerAsync gives that page, as the familiar library does.
        (await popup.OpenerAsync()).Should().BeSameAs(page);
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task Window_open_gives_a_page_whose_opener_is_the_same_page_object(Browser browser)
    {
        //Arrange
        var (context, page) = await PopupsAsync(browser);
        await using var owner = context;

        //Act
        var popup = await context.RunAndWaitForPageAsync(() => page.GetByRole(AriaRole.Button, new() { Name = "Open with window.open" }).ClickAsync());

        //Assert
        await Expect(popup.GetByTestId("popup-opened-by")).ToHaveTextAsync("Opened by: window-open");
        await Expect(popup.GetByTestId("popup-has-opener")).ToHaveTextAsync("Has opener: true");
        (await popup.OpenerAsync()).Should().BeSameAs(page);
        (await page.OpenerAsync()).Should().BeNull();
        await Expect(page.GetByTestId("popups-status")).ToHaveTextAsync("window.open: opened");
        await popup.CloseAsync();
        popup.IsClosed.Should().BeTrue();
        context.Pages.Should().ContainSingle().Which.Should().BeSameAs(page);
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task WaitForPopupAsync_started_before_the_click_returns_the_popup(Browser browser)
    {
        //Arrange
        var (context, page) = await PopupsAsync(browser);
        await using var owner = context;
        var waiting = page.WaitForPopupAsync();

        //Act
        await page.GetByRole(AriaRole.Link, new() { Name = "Open the target in a new tab" }).ClickAsync();
        var popup = await waiting;

        //Assert
        await popup.BringToFrontAsync();
        await Expect(popup.GetByTestId("popup-opened-by")).ToHaveTextAsync("Opened by: link");
        context.Pages.Should().Contain(popup);
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task Page_and_Popup_events_are_raised_for_a_popup(Browser browser)
    {
        //Arrange
        var (context, page) = await PopupsAsync(browser);
        await using var owner = context;
        var fromContext = new TaskCompletionSource<IPage>(TaskCreationOptions.RunContinuationsAsynchronously);
        var fromPage = new TaskCompletionSource<IPage>(TaskCreationOptions.RunContinuationsAsynchronously);
        context.Page += (_, p) => fromContext.TrySetResult(p);
        page.Popup += (_, p) => fromPage.TrySetResult(p);

        //Act
        await page.GetByRole(AriaRole.Button, new() { Name = "Open with window.open" }).ClickAsync();
        var seenByContext = await fromContext.Task.WaitAsync(TimeSpan.FromSeconds(20), TestContext.Current.CancellationToken);
        var seenByPage = await fromPage.Task.WaitAsync(TimeSpan.FromSeconds(20), TestContext.Current.CancellationToken);

        //Assert
        seenByPage.Should().BeSameAs(seenByContext);
        await Expect(seenByPage.GetByTestId("popup-opened-by")).ToHaveTextAsync("Opened by: window-open");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task WaitForPageAsync_takes_the_page_its_predicate_accepts(Browser browser)
    {
        //Arrange
        var (context, page) = await PopupsAsync(browser);
        await using var owner = context;
        var waiting = context.WaitForPageAsync(new() { Predicate = p => p != page });

        //Act
        await page.GetByRole(AriaRole.Button, new() { Name = "Open with window.open" }).ClickAsync();
        var popup = await waiting;

        //Assert
        popup.Should().NotBeSameAs(page);
        await Expect(popup.GetByTestId("popup-target-marker")).ToBeVisibleAsync();
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task WaitForPopupAsync_times_out_with_the_familiar_message(Browser browser)
    {
        //Arrange
        var (context, page) = await PopupsAsync(browser);
        await using var owner = context;

        //Act
        Func<Task> act = () => page.WaitForPopupAsync(new() { Timeout = 300 });

        //Assert
        var thrown = await act.Should().ThrowAsync<TimeoutException>();
        thrown.Which.Message.Should().Contain("Timeout 300ms exceeded.").And.Contain("event \"popup\"");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task A_waiter_ends_when_its_context_closes(Browser browser)
    {
        //Arrange
        var (context, page) = await PopupsAsync(browser);
        var waiting = context.WaitForPageAsync();
        var popupWaiting = page.WaitForPopupAsync();

        //Act
        await context.CloseAsync();

        //Assert
        (await FluentActions.Awaiting(() => waiting).Should().ThrowAsync<PlayTestException>()).Which.Message.Should().Contain("closed");
        (await FluentActions.Awaiting(() => popupWaiting).Should().ThrowAsync<PlayTestException>()).Which.Message.Should().Contain("closed");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task A_popup_starts_with_the_context_emulation_and_time_limits(Browser browser)
    {
        //Arrange
        var (context, page) = await PopupsAsync(browser, new BrowserNewContextOptions
        {
            ColorScheme = ColorScheme.Dark,
            ViewportSize = new ViewportSize { Width = 1080, Height = 1920 },
            Locale = "de-DE",
            TimezoneId = "Asia/Tokyo",
        });
        await using var owner = context;
        context.SetDefaultTimeout(4321);

        //Act
        var popup = (PageImpl)await page.RunAndWaitForPopupAsync(() => page.GetByRole(AriaRole.Button, new() { Name = "Open with window.open" }).ClickAsync());
        await Expect(popup.GetByTestId("popup-target-marker")).ToBeVisibleAsync();

        //Assert
        popup.Timeouts.ActionTimeout(null).Should().Be(4321);
        popup.ViewportSize.Width.Should().Be(1080);
        (await popup.EvaluateAsync<int[]>("[innerWidth, innerHeight]")).Should().Equal(1080, 1920);
        (await popup.EvaluateAsync<bool>("matchMedia('(prefers-color-scheme: dark)').matches")).Should().BeTrue();
        (await popup.EvaluateAsync<string>("navigator.language")).Should().Be("de-DE");
        (await popup.EvaluateAsync<string>("Intl.DateTimeFormat().resolvedOptions().timeZone")).Should().Be("Asia/Tokyo");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task BringToFrontAsync_makes_a_tab_the_visible_one(Browser browser)
    {
        //Arrange
        var context = await BrowserTest.NewContextAsync(browser);
        await using var owner = context;
        var first = await context.NewPageAsync();
        var second = await context.NewPageAsync();
        var url = await BrowserTest.SiteUrlAsync("/");
        await first.GotoAsync(url);
        await second.GotoAsync(url);

        //Act
        await first.BringToFrontAsync();
        var firstShown = await VisibilityAsync(first, "visible");
        await second.BringToFrontAsync();
        var secondShown = await VisibilityAsync(second, "visible");

        //Assert
        firstShown.Should().Be("visible");
        secondShown.Should().Be("visible");
        context.Pages.Should().Equal(first, second);
    }

    private static async Task<string> VisibilityAsync(IPage page, string wanted)
    {
        // The tab's document learns that it is shown a moment after the browser switched tabs.
        var clock = System.Diagnostics.Stopwatch.StartNew();
        string state;
        do
        {
            state = await page.EvaluateAsync<string>("document.visibilityState");
            if (state == wanted)
            {
                break;
            }
            await Task.Delay(20, TestContext.Current.CancellationToken);
        }
        while (clock.Elapsed < BrowserTest.RenderTimeout);
        return state;
    }
}
