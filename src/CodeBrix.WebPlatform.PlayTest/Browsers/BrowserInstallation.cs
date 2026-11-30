using System;
using System.Collections.Generic;

namespace CodeBrix.WebPlatform.PlayTest.Browsers;

/// <summary>Which rule found a browser.</summary>
internal enum BrowserFoundBy
{
    /// <summary>The executable path given in code (launch options).</summary>
    ExplicitPath,

    /// <summary>The <c>CODEBRIX_PLAYTEST_&lt;BROWSER&gt;_PATH</c> environment variable.</summary>
    EnvironmentVariable,

    /// <summary>A vendor package's well-known install path (Linux).</summary>
    KnownPath,

    /// <summary>A command on <c>PATH</c>, resolved from its wrapper script to the real binary (Linux).</summary>
    PathCommand,

    /// <summary>The Windows App Paths registry key.</summary>
    Registry,

    /// <summary>A standard Windows install folder (Program Files, Local AppData).</summary>
    InstallFolder,

    /// <summary>A macOS application bundle.</summary>
    ApplicationBundle,
}

/// <summary>An installed browser PlayTest can launch.</summary>
internal sealed class BrowserInstallation
{
    /// <summary>Creates the record.</summary>
    public BrowserInstallation(Browser browser, string executablePath, BrowserFoundBy foundBy, string foundByDetail, Version version, string versionSource)
    {
        Browser = browser;
        ExecutablePath = executablePath;
        FoundBy = foundBy;
        FoundByDetail = foundByDetail;
        Version = version;
        VersionSource = versionSource;
    }

    /// <summary>Which browser.</summary>
    public Browser Browser { get; }

    /// <summary>The REAL browser binary to start (never a wrapper script).</summary>
    public string ExecutablePath { get; }

    /// <summary>Which rule found it.</summary>
    public BrowserFoundBy FoundBy { get; }

    /// <summary>The rule in words, such as "Linux known path /opt/google/chrome/chrome".</summary>
    public string FoundByDetail { get; }

    /// <summary>The version, or null when it could not be read.</summary>
    public Version Version { get; }

    /// <summary>Where the version came from.</summary>
    public string VersionSource { get; }

    /// <summary>"Chrome 158.0.8127.88" (or just "Chrome" when the version is unknown).</summary>
    public string DisplayName => Version == null ? Browser.ToString() : Browser + " " + Version;

    /// <inheritdoc/>
    public override string ToString() => DisplayName + " at " + ExecutablePath + " (" + FoundByDetail + ")";
}

/// <summary>The outcome of a discovery: the installation (or null) and every candidate tried.</summary>
internal sealed class BrowserDiscoveryResult
{
    /// <summary>Creates the result.</summary>
    public BrowserDiscoveryResult(Browser browser, BrowserInstallation installation, IReadOnlyList<string> trace)
    {
        Browser = browser;
        Installation = installation;
        Trace = trace;
    }

    /// <summary>The browser looked for.</summary>
    public Browser Browser { get; }

    /// <summary>The installation, or null when not found.</summary>
    public BrowserInstallation Installation { get; }

    /// <summary>True when found.</summary>
    public bool Found => Installation != null;

    /// <summary>Every candidate tried, in order, with its outcome.</summary>
    public IReadOnlyList<string> Trace { get; }

    /// <summary>"Firefox was not found on this host. Looked for: ..." (for launch failures).</summary>
    public string NotFoundMessage
        => Browser + " was not found on this host. Looked for:" + Environment.NewLine + "  " + string.Join(Environment.NewLine + "  ", Trace);
}
