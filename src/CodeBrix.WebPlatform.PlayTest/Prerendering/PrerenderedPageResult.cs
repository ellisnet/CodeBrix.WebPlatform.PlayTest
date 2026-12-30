namespace CodeBrix.WebPlatform.PlayTest;

/// <summary>What <see cref="PrerenderCheck"/> found for one page address.</summary>
public sealed class PrerenderedPageResult
{
    /// <summary>Creates the result.</summary>
    /// <param name="address">The page's address, as the caller gave it.</param>
    /// <param name="outcome">What became of the page.</param>
    /// <param name="reason">Why, in words; null for an attached page.</param>
    internal PrerenderedPageResult(string address, PrerenderOutcome outcome, string reason)
    {
        Address = address;
        Outcome = outcome;
        Reason = reason;
    }

    /// <summary>Gets the page's address, as the caller gave it (such as <c>/sources/7</c>).</summary>
    public string Address { get; }

    /// <summary>Gets what became of the page.</summary>
    public PrerenderOutcome Outcome { get; }

    /// <summary>
    /// Gets why, in words: the application's own reason for a page drawn afresh, its error for a page it stopped on,
    /// what it still waited for when it said so before the time limit of a page not attached in time, and what was seen for
    /// the other outcomes. Null for an attached page.
    /// </summary>
    public string Reason { get; }

    /// <summary>The address, the outcome in words and the reason, on one line.</summary>
    /// <returns>The text.</returns>
    public override string ToString()
        => Address + ": " + PrerenderCheckReport.InWords(Outcome) + (string.IsNullOrEmpty(Reason) ? "" : ": " + Reason);
}
