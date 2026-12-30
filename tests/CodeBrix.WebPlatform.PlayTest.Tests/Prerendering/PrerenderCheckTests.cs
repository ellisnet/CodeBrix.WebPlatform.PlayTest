using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Tests.Support;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Prerendering;

/// <summary>The check itself, on each browser, against documents that stand for each outcome (Support/PrerenderedSite.cs).</summary>
[Trait("Category", "Integration")]
public partial class PrerenderCheckTests
{
    private static async Task<PrerenderCheckReport> CheckAsync(Browser browser, PrerenderCheckOptions options, params string[] addresses)
    {
        await using var site = await PrerenderedSite.StartAsync();
        await using var context = await BrowserTest.NewContextAsync(browser);
        site.PlayApplicationIn(context);
        var report = await PrerenderCheck.RunAsync(context, site.Url, addresses, options);
        context.Pages.Should().BeEmpty("the check closes every page it opened");
        return report;
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task RunAsync_reports_each_outcome_with_its_reason_in_the_order_of_the_addresses(Browser browser)
    {
        //Act
        var report = await CheckAsync(browser, null,
            "/drawn-afresh", "/attached", "/stopped", "/application", "/missing", "/elsewhere", "/cut-off", "/quiet", "/talkative", "/attached");

        //Assert
        report.Pages.Select(p => p.Address).Should().Equal("/drawn-afresh", "/attached", "/stopped", "/application", "/missing", "/elsewhere", "/cut-off", "/quiet", "/talkative", "/attached");
        report.Pages.Select(p => p.Outcome).Should().Equal(PrerenderOutcome.DrawnAfresh, PrerenderOutcome.Attached, PrerenderOutcome.Stopped, PrerenderOutcome.NotPrerendered,
            PrerenderOutcome.CouldNotBeOpened, PrerenderOutcome.CouldNotBeOpened, PrerenderOutcome.CouldNotBeOpened, PrerenderOutcome.Attached, PrerenderOutcome.DrawnAfresh, PrerenderOutcome.Attached);
        report.Pages[0].Reason.Should().Be(PrerenderedSite.RedrawnReason);
        report.Pages[1].Reason.Should().BeNull();
        report.Pages[2].Reason.Should().Be(PrerenderedSite.StoppedText);
        report.Pages[3].Reason.Should().Contain("no element with the attribute data-attach");
        report.Pages[4].Reason.Should().Be("the server answered 404 Not Found");
        report.Pages[5].Reason.Should().StartWith("the server redirected it to http://127.0.0.1:").And.EndWith("/attached");
        report.Pages[6].Reason.Should().NotBeNullOrWhiteSpace();
        report.Pages[8].Reason.Should().Be(PrerenderedSite.RedrawnReason);
        report.Passed.Should().BeFalse();
        report.Failures.Count.Should().Be(7);
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task RunAsync_tells_a_page_attached_inside_the_time_limit_from_one_outside_it(Browser browser)
    {
        //Act
        var report = await CheckAsync(browser, new PrerenderCheckOptions { Timeout = 8000 }, "/attached-after/2000", "/attached-after/8200", "/never", "/broken");

        //Assert
        report.Pages.Select(p => p.Outcome).Should().Equal(PrerenderOutcome.Attached, PrerenderOutcome.NotAttachedInTime, PrerenderOutcome.NotAttachedInTime, PrerenderOutcome.NotAttachedInTime);
        report.Pages[1].Reason.Should().Be("the page was still waiting for its application after 8000 ms");
        report.Pages[3].Reason.Should().Contain("; the page reported the error: ").And.Contain("the application is broken");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task RunAsync_gives_the_reason_of_an_application_that_still_waits(Browser browser)
    {
        //Act
        var report = await CheckAsync(browser, new PrerenderCheckOptions { Timeout = 8000, PagesAtOnce = 5 }, "/waiting", "/waiting-long-ago", "/waiting-for-a-file", "/never", "/attached-at-last");

        //Assert
        report.Pages.Select(p => p.Outcome).Should().Equal(PrerenderOutcome.NotAttachedInTime, PrerenderOutcome.NotAttachedInTime, PrerenderOutcome.NotAttachedInTime, PrerenderOutcome.NotAttachedInTime,
            PrerenderOutcome.Attached);
        report.Pages[0].Reason.Should().Be(PrerenderedSite.WaitingReason);
        report.Pages[1].Reason.Should().Be(PrerenderedSite.WaitingReason, "the page keeps only its latest messages, the check keeps the application's");
        report.Pages[2].Reason.Should().StartWith(PrerenderedSite.WaitingReason.TrimEnd('.') + "; ").And.Contain("; it did not get ").And.Contain("/missing/piece.css (");
        report.Pages[3].Reason.Should().Be("the page was still waiting for its application after 8000 ms", "this application wrote nothing");
        report.Pages[4].Reason.Should().BeNull("the attach goes on when what the application waited for has come");
        report.Message.Should().Contain("  /waiting: not attached in time: " + PrerenderedSite.WaitingReason + Environment.NewLine)
            .And.Contain("  not attached in time: either the application did not start, or it was still waiting for an answer");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task RunAsync_never_takes_a_page_drawn_afresh_for_an_attached_one(Browser browser)
    {
        //Arrange
        var addresses = Enumerable.Range(0, 16).Select(i => (i % 2 == 0 ? "/drawn-afresh/" : "/attached/") + i).ToArray();

        //Act
        var report = await CheckAsync(browser, new PrerenderCheckOptions { PagesAtOnce = 8 }, addresses);

        //Assert
        report.Pages.Select(p => p.Address + " " + p.Outcome).Should().Equal(addresses.Select((a, i) => a + " " + (i % 2 == 0 ? PrerenderOutcome.DrawnAfresh : PrerenderOutcome.Attached)));
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task ExpectAttachedAsync_opens_the_pages_of_an_application_and_fails_with_the_list(Browser browser)
    {
        //Arrange
        await using var site = await PrerenderedSite.StartAsync();
        await using var application = await PlayTestApplication.AttachAsync(site.Url, new PlayTestOptions { Browser = browser });

        //Act
        // Nobody plays the application here: the context is the check's own, so the marked page is never attached.
        Func<Task> act = () => PrerenderCheck.ExpectAttachedAsync(application, new[] { "/attached", "/application" }, new PrerenderCheckOptions { Timeout = 1500 });

        //Assert
        (await act.Should().ThrowAsync<PlayTestAssertionException>()).WithMessage(
            "2 of 2 prerendered pages of " + site.Url.TrimEnd('/') + " were not attached to as the server sent them: 1 not attached in time, 1 not prerendered.*"
            + "/attached: not attached in time: *1500 ms*/application: not prerendered: *What to do:*");
        (await application.GetBrowserAsync()).Contexts.Should().BeEmpty("the check closes the context it made");
    }

    [Fact]
    public async Task ExpectAttachedAsync_returns_the_report_when_every_page_is_attached_or_allowed()
    {
        //Arrange
        await using var site = await PrerenderedSite.StartAsync();
        await using var context = await BrowserTest.NewContextAsync(AllBrowsers.Selected()[0]);
        site.PlayApplicationIn(context);
        var addresses = await PrerenderCheck.ReadSitemapAsync(site.Url);
        Func<Task> strict = () => PrerenderCheck.ExpectAttachedAsync(context, site.Url, addresses.Skip(1));

        //Act
        var report = await PrerenderCheck.ExpectAttachedAsync(context, site.Url, addresses.Skip(1), new PrerenderCheckOptions { AllowNotPrerendered = true });

        //Assert
        report.Pages.Select(p => p.Outcome).Should().Equal(PrerenderOutcome.Attached, PrerenderOutcome.NotPrerendered);
        report.Site.Should().Be(site.Url.TrimEnd('/'));
        (await strict.Should().ThrowAsync<PlayTestAssertionException>()).WithMessage("1 of 2 prerendered pages*/application?a=1&b=2: not prerendered*");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public async Task PagesAtOnce_limits_the_pages_open_at_one_time(int pagesAtOnce)
    {
        //Arrange
        await using var site = await PrerenderedSite.StartAsync();
        await using var context = await BrowserTest.NewContextAsync(AllBrowsers.Selected()[0]);
        site.PlayApplicationIn(context);

        //Act
        var report = await PrerenderCheck.RunAsync(context, site.Url, Enumerable.Range(0, 9).Select(i => "/counted/" + i), new PrerenderCheckOptions { PagesAtOnce = pagesAtOnce });

        //Assert
        report.Passed.Should().BeTrue();
        site.MostOpenAtOnce.Should().Be(pagesAtOnce);
    }

    [Fact]
    public async Task RunAsync_reports_a_server_that_does_not_answer()
    {
        //Arrange
        await using var context = await BrowserTest.NewContextAsync(AllBrowsers.Selected()[0]);

        //Act
        var refused = await PrerenderCheck.RunAsync(context, SmokeSite.RefusedUrl(), new[] { "/" });
        var silent = await CheckAsync(AllBrowsers.Selected()[0], new PrerenderCheckOptions { Timeout = 1000 }, "/silent");

        //Assert
        refused.Pages.Single().Outcome.Should().Be(PrerenderOutcome.CouldNotBeOpened);
        refused.Pages.Single().Reason.Should().NotBeNullOrWhiteSpace();
        silent.Pages.Single().ToString().Should().Be("/silent: could not be opened: the server did not send the page within 1000 ms");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task RunAsync_checks_pages_with_a_long_text_outside_the_first_plane(Browser browser)
    {
        //Act
        // Chrome and Edge shorten the text, on one of the two pages inside a sign.
        var report = await CheckAsync(browser, null, "/long-text/0", "/long-text/1", "/attached");

        //Assert
        report.Pages.Select(p => p.ToString()).Should().Equal("/long-text/0: attached", "/long-text/1: attached", "/attached: attached");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task RunAsync_reports_a_page_whose_check_fails_and_goes_on_with_the_others(Browser browser)
    {
        //Arrange
        await using var site = await PrerenderedSite.StartAsync();
        await using var context = await BrowserTest.NewContextAsync(browser);
        site.PlayApplicationIn(context);
        var failing = FailingContext.Around(context, 2, new InvalidOperationException("something unexpected.\nMore of it."));

        //Act
        var report = await PrerenderCheck.RunAsync(failing, site.Url, new[] { "/attached/1", "/attached/2", "/drawn-afresh", "/attached/3" }, new PrerenderCheckOptions { PagesAtOnce = 1 });

        //Assert
        report.Pages.Select(p => p.Outcome).Should().Equal(PrerenderOutcome.Attached, PrerenderOutcome.CouldNotBeOpened, PrerenderOutcome.DrawnAfresh, PrerenderOutcome.Attached);
        report.Pages[1].Reason.Should().Be("the check of the page failed: something unexpected.");
        report.Message.Should().Contain("  /attached/2: could not be opened: the check of the page failed: something unexpected." + Environment.NewLine);
        context.Pages.Should().BeEmpty("the check closes every page it opened");
    }

    [Fact]
    public async Task RunAsync_ends_when_the_work_is_cancelled()
    {
        //Arrange
        await using var site = await PrerenderedSite.StartAsync();
        await using var context = await BrowserTest.NewContextAsync(AllBrowsers.Selected()[0]);
        site.PlayApplicationIn(context);
        var cancelled = FailingContext.Around(context, 2, new OperationCanceledException("cancelled"));

        //Act
        Func<Task> act = () => PrerenderCheck.RunAsync(cancelled, site.Url, new[] { "/attached/1", "/attached/2", "/attached/3" }, new PrerenderCheckOptions { PagesAtOnce = 1 });

        //Assert
        await act.Should().ThrowAsync<OperationCanceledException>();
        site.RequestsFor("/attached/3").Should().Be(0, "nothing is opened after a cancellation");
    }

    [Fact]
    public async Task RunAsync_ends_when_the_context_is_closed_meanwhile()
    {
        //Arrange
        await using var site = await PrerenderedSite.StartAsync();
        await using var context = await BrowserTest.NewContextAsync(AllBrowsers.Selected()[0]);
        var opened = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        context.Page += (_, page) => page.DOMContentLoaded += (_, _) => opened.TrySetResult();

        //Act
        var check = PrerenderCheck.RunAsync(context, site.Url, Enumerable.Range(0, 50).Select(i => "/never/" + i));
        await opened.Task.WaitAsync(BrowserTest.RenderTimeout, TestContext.Current.CancellationToken);
        await context.CloseAsync();
        Func<Task> act = () => check.WaitAsync(BrowserTest.RenderTimeout, TestContext.Current.CancellationToken);

        //Assert
        await act.Should().ThrowAsync<TargetClosedException>();
    }

    [Fact]
    public async Task RunAsync_refuses_what_is_no_address_and_options_out_of_range()
    {
        //Arrange
        await using var context = await BrowserTest.NewContextAsync(AllBrowsers.Selected()[0]);
        const string Site = "http://127.0.0.1:5990/";
        Task Check(string address, string site = Site, PrerenderCheckOptions options = null) => PrerenderCheck.RunAsync(context, site, new[] { "/", address }, options);
        var refused = new List<Func<Task>>
        {
            () => Check("sources/7"),
            () => Check("https://app.example.com/"),
            () => Check("//app.example.com/"),
            () => Check(""),
            () => Check(null),
            () => Check("/a b"),
            () => Check("/a", "app.example.com"),
            () => Check("/a", options: new PrerenderCheckOptions { PagesAtOnce = 0 }),
            () => Check("/a", options: new PrerenderCheckOptions { Timeout = -1 }),
            () => Check("/a", options: new PrerenderCheckOptions { Timeout = float.NaN }),
        };

        //Act
        var failures = await Task.WhenAll(refused.Select(async call => await Record.ExceptionAsync(call)));

        //Assert
        failures.Should().OnlyContain(e => e is ArgumentException);
        failures[0].Message.Should().StartWith("'sources/7' is no page address. Give an address from the site's root");
        context.Pages.Should().BeEmpty();
    }
}
