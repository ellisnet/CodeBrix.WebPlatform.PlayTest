namespace CodeBrix.WebPlatform.PlayTest;

/// <summary>
/// One resolved browser for a test method: the browser, and what its attribute asked for when the browser is
/// missing. Returned by <see cref="PlayTestBrowsers.Resolve(System.Reflection.MethodInfo, System.Type)"/>.
/// </summary>
public sealed class PlayTestBrowserRequest
{
    /// <summary>
    /// Creates a request.
    /// </summary>
    /// <param name="browser">The browser the case runs on.</param>
    /// <param name="whenMissing">The missing-browser mode the attribute asked for, before any run-level override.</param>
    /// <param name="fromAttribute">False when no attribute applied and the project default supplied the browser.</param>
    public PlayTestBrowserRequest(Browser browser, MissingBrowser whenMissing, bool fromAttribute)
    {
        Browser = browser;
        WhenMissing = whenMissing;
        FromAttribute = fromAttribute;
    }

    /// <summary>
    /// Gets the browser the case runs on.
    /// </summary>
    public Browser Browser { get; }

    /// <summary>
    /// Gets the missing-browser mode the attribute asked for, before any run-level override
    /// (<see cref="MissingBrowser.Fail"/> when the project default supplied the browser).
    /// </summary>
    public MissingBrowser WhenMissing { get; }

    /// <summary>
    /// Gets a value indicating whether a <see cref="PlayTestBrowserAttribute"/> named the browser (false when the
    /// project default supplied it).
    /// </summary>
    public bool FromAttribute { get; }

    /// <summary>
    /// Returns the browser and its mode, for example "Firefox (Skip when missing)".
    /// </summary>
    /// <returns>A short description of the request.</returns>
    public override string ToString() => Browser + " (" + WhenMissing + " when missing" + (FromAttribute ? ")" : ", project default)");
}
