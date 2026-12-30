using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace CodeBrix.WebPlatform.PlayTest;

/// <summary>
/// The results of <see cref="PrerenderCheck"/>: one per address, in the order of the addresses, and whether the check
/// passed.
/// </summary>
public sealed class PrerenderCheckReport
{
    /// <summary>How many failed pages <see cref="Message"/> names; the rest are counted.</summary>
    internal const int PagesInMessage = 25;

    /// <summary>How much of one page's reason <see cref="Message"/> shows.</summary>
    internal const int ReasonLengthInMessage = 600;

    private static readonly PrerenderOutcome[] InOrder = Enum.GetValues<PrerenderOutcome>();

    private readonly bool notPrerenderedAllowed;

    /// <summary>Creates the report.</summary>
    /// <param name="site">The site's address.</param>
    /// <param name="pages">The results, in the order of the addresses.</param>
    /// <param name="notPrerenderedAllowed">True when a page that is not prerendered does not count as a failure.</param>
    internal PrerenderCheckReport(string site, IReadOnlyList<PrerenderedPageResult> pages, bool notPrerenderedAllowed)
    {
        Site = site;
        Pages = pages;
        this.notPrerenderedAllowed = notPrerenderedAllowed;
        Failures = pages.Where(p => p.Outcome != PrerenderOutcome.Attached && !(notPrerenderedAllowed && p.Outcome == PrerenderOutcome.NotPrerendered)).ToArray();
    }

    /// <summary>Gets the address of the site the pages were opened on.</summary>
    public string Site { get; }

    /// <summary>Gets the result of every page, in the order of the addresses given.</summary>
    public IReadOnlyList<PrerenderedPageResult> Pages { get; }

    /// <summary>
    /// Gets the pages that make the check fail: every page that is not attached, without the pages that are not
    /// prerendered when <see cref="PrerenderCheckOptions.AllowNotPrerendered"/> is set.
    /// </summary>
    public IReadOnlyList<PrerenderedPageResult> Failures { get; }

    /// <summary>
    /// Gets a value indicating whether the check passed: no page is among the <see cref="Failures"/> and at least one page
    /// was attached. A check that found no attached page at all has shown nothing, so it does not pass.
    /// </summary>
    public bool Passed => Failures.Count == 0 && Count(PrerenderOutcome.Attached) > 0;

    /// <summary>
    /// Gets the report in words: how many pages had which outcome and, when the check did not pass, the failed pages with
    /// their reasons (the first ones; all are in <see cref="Failures"/>) and what to do about each kind of outcome.
    /// </summary>
    public string Message => BuildMessage();

    /// <summary>Counts the pages with an outcome.</summary>
    /// <param name="outcome">The outcome.</param>
    /// <returns>How many pages had it.</returns>
    public int Count(PrerenderOutcome outcome) => Pages.Count(p => p.Outcome == outcome);

    /// <summary>
    /// Fails the test when the check did not <see cref="Passed">pass</see>, as an assertion does; does nothing when it
    /// passed.
    /// </summary>
    /// <exception cref="PlayTestAssertionException">The check did not pass; the message is <see cref="Message"/>.</exception>
    public void ThrowIfFailed()
    {
        if (!Passed)
        {
            throw new PlayTestAssertionException(Message);
        }
    }

    /// <summary>The report in words (<see cref="Message"/>).</summary>
    /// <returns>The text.</returns>
    public override string ToString() => Message;

    /// <summary>An outcome in words.</summary>
    /// <param name="outcome">The outcome.</param>
    /// <returns>The words.</returns>
    internal static string InWords(PrerenderOutcome outcome) => outcome switch
    {
        PrerenderOutcome.Attached => "attached",
        PrerenderOutcome.DrawnAfresh => "drawn afresh",
        PrerenderOutcome.Stopped => "stopped",
        PrerenderOutcome.NotAttachedInTime => "not attached in time",
        PrerenderOutcome.NotPrerendered => "not prerendered",
        _ => "could not be opened",
    };

    private static string WhatToDo(PrerenderOutcome outcome) => outcome switch
    {
        PrerenderOutcome.DrawnAfresh =>
            "drawn afresh: the page the application draws before it is attached must be the page the build machine drew. Look in the page's components for what differs between the two, "
            + "such as the time, the window's size, saved settings or a random value, and let it wait until the application is attached (codebrix_webplatform::browser::attached()).",
        PrerenderOutcome.Stopped =>
            "stopped: a part of the application's page was not there to attach to, and the page stays without life. The browser's console has the error; look for what the page draws differently on its first draw.",
        PrerenderOutcome.NotAttachedInTime =>
            "not attached in time: either the application did not start, or it was still waiting for an answer to a request or for a piece of its code. Open the page in a browser, read its console "
            + "and look for the request without an answer or the file that did not load. For a slow machine, raise PrerenderCheckOptions.Timeout.",
        PrerenderOutcome.NotPrerendered =>
            "not prerendered: the server sent the application's own page. Build the frontend in Release with prerendering on and read in the build's report why it left the page out, then restart the backend; "
            + "or take the address off the list, or set PrerenderCheckOptions.AllowNotPrerendered when the list also names other pages.",
        _ =>
            "could not be opened: a prerendered page is answered with status 200 at its own address. Check the address, that the site serves the frontend the list belongs to, and that the backend is running.",
    };

    private static string OneLine(string text, int limit)
    {
        var line = string.Join(' ', (text ?? "").Split(new[] { '\r', '\n', '\t', ' ' }, StringSplitOptions.RemoveEmptyEntries));
        return line.Length <= limit ? line : line.Substring(0, limit) + "...";
    }

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);

    private string BuildMessage()
    {
        if (Pages.Count == 0)
        {
            return "The prerendered pages of " + Site + " were not checked: the list of page addresses is empty. Give the addresses of the pages the frontend build prerendered.";
        }
        var counts = string.Join(", ", InOrder.Where(o => Count(o) > 0).Select(o => Number(Count(o)) + " " + InWords(o)));
        var pages = Pages.Count == 1 ? "page" : "pages";
        if (Passed)
        {
            return "Checked " + Number(Pages.Count) + " " + pages + " of " + Site + ": " + counts + ".";
        }
        var message = new StringBuilder();
        // With no failed page the check fails because nothing was attached: the pages that were tolerated are what to name.
        var named = Failures.Count > 0 ? Failures : Pages;
        if (Failures.Count > 0)
        {
            message.Append(Number(Failures.Count)).Append(" of ").Append(Number(Pages.Count)).Append(" prerendered ").Append(pages).Append(" of ").Append(Site)
                .Append(Failures.Count == 1 ? " was" : " were").Append(" not attached to as the server sent ").Append(Failures.Count == 1 ? "it" : "them").Append(": ").Append(counts).Append('.');
        }
        else
        {
            message.Append("No page of ").Append(Site).Append(" was prerendered (").Append(Number(Pages.Count)).Append(' ').Append(pages)
                .Append(" checked), so nothing was shown about prerendering.");
        }
        message.Append(Environment.NewLine);
        foreach (var page in named.Take(PagesInMessage))
        {
            message.Append(Environment.NewLine).Append("  ").Append(page.Address).Append(": ").Append(InWords(page.Outcome));
            if (!string.IsNullOrEmpty(page.Reason))
            {
                message.Append(": ").Append(OneLine(page.Reason, ReasonLengthInMessage));
            }
        }
        if (named.Count > PagesInMessage)
        {
            message.Append(Environment.NewLine).Append("  ... and ").Append(Number(named.Count - PagesInMessage)).Append(" more.");
        }
        message.Append(Environment.NewLine).Append(Environment.NewLine).Append("What to do:");
        foreach (var outcome in InOrder.Where(o => named.Any(p => p.Outcome == o)))
        {
            message.Append(Environment.NewLine).Append("  ").Append(WhatToDo(outcome));
        }
        return message.ToString();
    }
}
