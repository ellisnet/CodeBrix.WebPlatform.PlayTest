namespace CodeBrix.WebPlatform.PlayTest;

/// <summary>
/// What happens to a test case whose browser is not installed on the host. Set per attribute with
/// <see cref="PlayTestBrowserAttribute.WhenMissing"/>, or forced for a whole run with the
/// <c>--missing-browser</c> switch, the <c>CODEBRIX_PLAYTEST_MISSING_BROWSER</c> environment variable or the
/// <c>CodeBrixPlayTestMissingBrowser</c> project property.
/// </summary>
public enum MissingBrowser
{
    /// <summary>The case fails before any test code runs (the default), with a message such as
    /// "This test requires Firefox, which was not found on this host."</summary>
    Fail,

    /// <summary>The case is reported as skipped, with the same reason text.</summary>
    Skip,
}
