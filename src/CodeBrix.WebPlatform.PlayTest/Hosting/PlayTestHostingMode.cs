namespace CodeBrix.WebPlatform.PlayTest;

/// <summary>How a <see cref="PlayTestApplication"/> reaches the backend under test.</summary>
public enum PlayTestHostingMode
{
    /// <summary>
    /// The backend runs inside the test process on a real loopback port
    /// (<see cref="PlayTestApplication.LaunchAsync{TEntryPoint}(PlayTestOptions)"/>); its services are readable through
    /// <see cref="PlayTestApplication.Services"/>.
    /// </summary>
    InProcess,

    /// <summary>
    /// The backend runs as a separate program the application started and stops at disposal
    /// (<see cref="PlayTestApplication.LaunchProcessAsync(PlayTestProcessStartInfo, PlayTestOptions)"/>).
    /// </summary>
    SeparateProcess,

    /// <summary>
    /// A site that was already running (<see cref="PlayTestApplication.AttachAsync(string, PlayTestOptions)"/>); it is
    /// left running at disposal.
    /// </summary>
    Attached,
}
