using System;
using System.Linq;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Prerendering;

public class PrerenderCheckReportTests
{
    private const string Site = "http://127.0.0.1:5990";

    private static PrerenderCheckReport Report(bool notPrerenderedAllowed, params PrerenderedPageResult[] pages) => new PrerenderCheckReport(Site, pages, notPrerenderedAllowed);

    private static PrerenderedPageResult Page(string address, PrerenderOutcome outcome, string reason = null) => new PrerenderedPageResult(address, outcome, reason);

    [Fact]
    public void Passed_when_every_page_is_attached()
    {
        //Arrange
        var report = Report(false, Page("/", PrerenderOutcome.Attached), Page("/sources/7", PrerenderOutcome.Attached));

        //Act
        report.ThrowIfFailed();

        //Assert
        report.Passed.Should().BeTrue();
        report.Failures.Should().BeEmpty();
        report.Message.Should().Be("Checked 2 pages of http://127.0.0.1:5990: 2 attached.");
        report.ToString().Should().Be(report.Message);
    }

    [Fact]
    public void Message_lists_every_failed_page_with_its_outcome_and_reason_and_what_to_do()
    {
        //Arrange
        var report = Report(false,
            Page("/", PrerenderOutcome.Attached),
            Page("/time", PrerenderOutcome.DrawnAfresh, "the page holds 3 nodes\n  and the application drew 4"),
            Page("/broken", PrerenderOutcome.Stopped, "The application could not be attached to this page: x"),
            Page("/slow", PrerenderOutcome.NotAttachedInTime, "the page was still waiting"),
            Page("/lab", PrerenderOutcome.NotPrerendered, "no mark"),
            Page("/gone", PrerenderOutcome.CouldNotBeOpened, "the server answered 404 Not Found"));

        //Act
        Action act = report.ThrowIfFailed;
        var message = act.Should().Throw<PlayTestAssertionException>().Which.Message;

        //Assert
        var lines = message.Split(Environment.NewLine);
        lines[0].Should().Be("5 of 6 prerendered pages of http://127.0.0.1:5990 were not attached to as the server sent them: "
                             + "1 attached, 1 drawn afresh, 1 stopped, 1 not attached in time, 1 not prerendered, 1 could not be opened.");
        lines.Should().Contain("  /time: drawn afresh: the page holds 3 nodes and the application drew 4");
        lines.Should().Contain("  /broken: stopped: The application could not be attached to this page: x");
        lines.Should().Contain("  /slow: not attached in time: the page was still waiting");
        lines.Should().Contain("  /lab: not prerendered: no mark");
        lines.Should().Contain("  /gone: could not be opened: the server answered 404 Not Found");
        lines.SkipWhile(l => l != "What to do:").Count().Should().Be(6, "one line for each kind of outcome that occurred");
        message.Should().Contain("must be the page the build machine drew");
    }

    [Fact]
    public void Message_says_what_to_do_only_about_outcomes_that_occurred()
        => Report(false, Page("/time", PrerenderOutcome.DrawnAfresh, "x")).Message.Should()
            .StartWith("1 of 1 prerendered page of http://127.0.0.1:5990 was not attached to as the server sent it: 1 drawn afresh.")
            .And.NotContain("could not be opened").And.NotContain("Release");

    [Fact]
    public void Message_caps_the_list_and_a_long_reason_and_counts_the_rest()
    {
        //Arrange
        var report = Report(false, Enumerable.Range(0, 100).Select(i => Page("/p" + i, PrerenderOutcome.DrawnAfresh, new string('x', 5000))).ToArray());

        //Act
        var lines = report.Message.Split(Environment.NewLine);

        //Assert
        lines.Count(l => l.StartsWith("  /p", StringComparison.Ordinal)).Should().Be(PrerenderCheckReport.PagesInMessage);
        lines.Should().Contain("  ... and " + (100 - PrerenderCheckReport.PagesInMessage) + " more.");
        lines.Should().OnlyContain(l => l.Length < PrerenderCheckReport.ReasonLengthInMessage + 60);
        report.Failures.Count.Should().Be(100);
        report.Failures[99].Reason.Length.Should().Be(5000);
    }

    [Fact]
    public void Failures_leave_out_pages_not_prerendered_when_they_are_allowed()
    {
        //Arrange
        var pages = new[] { Page("/", PrerenderOutcome.Attached), Page("/lab", PrerenderOutcome.NotPrerendered, "no mark") };

        //Act
        var strict = Report(false, pages);
        var tolerant = Report(true, pages);

        //Assert
        strict.Passed.Should().BeFalse();
        strict.Failures.Select(p => p.Address).Should().Equal("/lab");
        tolerant.Passed.Should().BeTrue();
        tolerant.Failures.Should().BeEmpty();
        tolerant.Message.Should().Be("Checked 2 pages of http://127.0.0.1:5990: 1 attached, 1 not prerendered.");
    }

    [Fact]
    public void Passed_is_false_when_no_page_was_attached_even_when_nothing_failed()
    {
        //Arrange
        var report = Report(true, Page("/lab", PrerenderOutcome.NotPrerendered, "no mark"));

        //Act
        Action act = report.ThrowIfFailed;

        //Assert
        report.Failures.Should().BeEmpty();
        act.Should().Throw<PlayTestAssertionException>().WithMessage("No page of http://127.0.0.1:5990 was prerendered (1 page checked)*  /lab: not prerendered*");
    }

    [Fact]
    public void An_empty_list_does_not_pass()
    {
        //Arrange
        var report = Report(false);

        //Act
        Action act = report.ThrowIfFailed;

        //Assert
        act.Should().Throw<PlayTestAssertionException>().WithMessage("*the list of page addresses is empty*");
    }

    [Fact]
    public void Count_counts_one_outcome()
        => Report(false, Page("/", PrerenderOutcome.Attached), Page("/a", PrerenderOutcome.Stopped), Page("/b", PrerenderOutcome.Stopped)).Count(PrerenderOutcome.Stopped).Should().Be(2);
}
