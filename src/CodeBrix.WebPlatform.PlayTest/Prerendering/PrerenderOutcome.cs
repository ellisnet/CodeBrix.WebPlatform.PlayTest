namespace CodeBrix.WebPlatform.PlayTest;

/// <summary>
/// What became of one prerendered page when a browser opened it: the outcome of <see cref="PrerenderCheck"/> for one
/// address.
/// </summary>
public enum PrerenderOutcome
{
    /// <summary>The application attached to the page as it arrived; nothing was drawn again. The only good outcome.</summary>
    Attached,

    /// <summary>
    /// The application could not attach to the page as it arrived and drew it afresh in place. The page works, but every
    /// visitor's browser throws the prerendered page away; the reason is the application's own.
    /// </summary>
    DrawnAfresh,

    /// <summary>The application found the page unusable and stopped: the page stays as it arrived and never comes to life.</summary>
    Stopped,

    /// <summary>
    /// The page was still waiting for its application when the time limit of the page ran out: the application did not
    /// start, or it still waited for an answer or for a piece of its code. The page stays as it arrived until then.
    /// </summary>
    NotAttachedInTime,

    /// <summary>
    /// The document the server sent is not a prerendered page: it is the application's own page, which the application
    /// draws from nothing.
    /// </summary>
    NotPrerendered,

    /// <summary>
    /// The address did not open as a page: nothing answered, the status was not 200 (a prerendered page is answered
    /// 200), the server redirected it, or the page went away or could not be read while it was checked.
    /// </summary>
    CouldNotBeOpened,
}
