namespace CodeBrix.WebPlatform.PlayTest;

/// <summary>
/// The answer to "is this browser installed?" from <see cref="BrowserAvailability.Probe"/>.
/// </summary>
internal sealed class BrowserProbeResult
{
    internal BrowserProbeResult(Browser browser, bool found, string executablePath, string detail)
    {
        Browser = browser;
        Found = found;
        ExecutablePath = executablePath;
        Detail = detail;
    }

    /// <summary>The browser asked about.</summary>
    internal Browser Browser { get; }

    /// <summary>True when an executable was found.</summary>
    internal bool Found { get; }

    /// <summary>The executable that was found, or the override path that was not (null when nothing was named).</summary>
    internal string ExecutablePath { get; }

    /// <summary>How the answer was reached, for logs and tests.</summary>
    internal string Detail { get; }

    public override string ToString() => Browser + (Found ? " found at " + ExecutablePath : " not found") + " (" + Detail + ")";
}
