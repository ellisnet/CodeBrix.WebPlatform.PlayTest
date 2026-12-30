namespace CodeBrix.WebPlatform.PlayTest;

/// <summary>
/// The optional settings of <see cref="PrerenderCheck"/>. Every setting is optional: one left unset keeps its default.
/// </summary>
public class PrerenderCheckOptions
{
    /// <summary>
    /// The default time limit of one page, in milliseconds. It is longer than the 30 s after which an application that
    /// still waits for an answer or for a piece of its code says so on the console. Such an application does not draw the
    /// page afresh: it goes on waiting, and the page stays as it arrived. A page that waits longer than this limit is
    /// reported as <see cref="PrerenderOutcome.NotAttachedInTime"/>, with the application's own reason when the console
    /// has it.
    /// </summary>
    public const float DefaultTimeout = 45000;

    /// <summary>The default number of pages open at once.</summary>
    public const int DefaultPagesAtOnce = 4;

    /// <summary>Creates a set of options with every option unset, so each keeps its default.</summary>
    public PrerenderCheckOptions()
    {
    }

    /// <summary>Creates a copy of another set of options.</summary>
    /// <param name="clone">The options to copy. When it is null, every option is left unset.</param>
    public PrerenderCheckOptions(PrerenderCheckOptions clone)
    {
        if (clone == null)
        {
            return;
        }
        AllowNotPrerendered = clone.AllowNotPrerendered;
        PagesAtOnce = clone.PagesAtOnce;
        Timeout = clone.Timeout;
    }

    /// <summary>
    /// When true, a page that arrives without having been prerendered (<see cref="PrerenderOutcome.NotPrerendered"/>) is
    /// reported but does not count as a failure. Use it with addresses that are not exactly the prerendered pages, such as
    /// those of <see cref="PrerenderCheck.ReadSitemapAsync"/>. At least one page must still be attached, or the check
    /// fails: it would have checked nothing. Defaults to false.
    /// </summary>
    public bool? AllowNotPrerendered { get; set; }

    /// <summary>
    /// How many pages are open at the same time, 1 or more; <see cref="DefaultPagesAtOnce"/> unless set. The results keep
    /// the order of the addresses whatever the number.
    /// </summary>
    public int? PagesAtOnce { get; set; }

    /// <summary>
    /// The time limit of ONE page in milliseconds, from opening its address to the end of its attach;
    /// <see cref="DefaultTimeout"/> unless set, 0 for no limit. With no limit, a page whose application waits for
    /// something that never comes keeps the check waiting too.
    /// </summary>
    public float? Timeout { get; set; }
}
