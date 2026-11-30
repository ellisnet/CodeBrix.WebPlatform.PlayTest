using System.Linq;
using System.Text;
using CodeBrix.WebPlatform.PlayTest.Protocols;

namespace CodeBrix.WebPlatform.PlayTest;

/// <summary>Whether the browsers of a <see cref="PlayTestApplication"/> offer WebGPU (<see cref="PlayTestOptions.WebGpu"/>).</summary>
public enum PlayTestWebGpu
{
    /// <summary>
    /// The default: Chrome and Edge are started with what this platform needs for a real WebGPU adapter (on Linux:
    /// Vulkan and the GPU switched on), so a WebGPU canvas draws headless. Firefox is never changed: where it has no
    /// WebGPU, <see cref="PlayTestApplication.WebGpu"/> reports no adapter.
    /// </summary>
    Available,

    /// <summary>
    /// No WebGPU for this application's browsers (Chrome and Edge are started with the GPU switched off, Firefox with
    /// WebGPU switched off), so a test can cover the application's own fallback.
    /// </summary>
    Unavailable,
}

/// <summary>
/// What a browser of the application offers of WebGPU (<see cref="PlayTestApplication.WebGpu"/>), found once, when the
/// browser was launched: the browser's own status where its protocol has one, and whether a page of the application's
/// origin is given an adapter (asked in a tab of PlayTest's own that shows an empty document of that origin, so none of
/// the application's code runs).
/// </summary>
public sealed class PlayTestWebGpuInfo
{
    internal PlayTestWebGpuInfo(Browser browser, PlayTestWebGpu requested, BackendWebGpuStatus status)
    {
        Browser = browser;
        Requested = requested;
        IsAvailable = status.AdapterFound;
        AdapterVendor = status.Vendor;
        AdapterArchitecture = status.Architecture;
        AdapterDevice = status.Device;
        AdapterDescription = status.Description;
        FeatureStatus = status.FeatureStatus;
        GpuDescription = status.GpuDescription;
        UnavailableReason = status.AdapterFound ? null : Reason(browser, requested, status);
    }

    /// <summary>Gets the browser this describes.</summary>
    public Browser Browser { get; }

    /// <summary>Gets what the application asked for (<see cref="PlayTestOptions.WebGpu"/>).</summary>
    public PlayTestWebGpu Requested { get; }

    /// <summary>Gets a value indicating whether a page of the application is given a WebGPU adapter.</summary>
    public bool IsAvailable { get; }

    /// <summary>Gets the adapter's vendor as the page sees it (for example "intel"), or null.</summary>
    public string AdapterVendor { get; }

    /// <summary>Gets the adapter's architecture as the page sees it (for example "gen-12lp"), or null.</summary>
    public string AdapterArchitecture { get; }

    /// <summary>Gets the adapter's device as the page sees it, or null (browsers often leave it empty).</summary>
    public string AdapterDevice { get; }

    /// <summary>Gets the adapter's description as the page sees it, or null (browsers often leave it empty).</summary>
    public string AdapterDescription { get; }

    /// <summary>
    /// Gets the browser's own WebGPU feature status (Chrome and Edge: for example "enabled", "unavailable_software" or
    /// "disabled_off"), or null where the browser's protocol has none (Firefox).
    /// </summary>
    public string FeatureStatus { get; }

    /// <summary>Gets the GPU as the browser describes it (vendor, device and driver), or null where the protocol has none.</summary>
    public string GpuDescription { get; }

    /// <summary>Gets why there is no adapter, or null when <see cref="IsAvailable"/> is true.</summary>
    public string UnavailableReason { get; }

    /// <summary>
    /// Fails the test unless a page of the application is given a WebGPU adapter: on Firefox with
    /// <see cref="PlayTestNotSupportedException"/> ("Using WebGPU is not supported on Firefox; this test cannot pass on
    /// Firefox."), elsewhere with <see cref="PlayTestException"/> and <see cref="UnavailableReason"/>.
    /// </summary>
    /// <exception cref="PlayTestNotSupportedException">Firefox, which has no WebGPU here.</exception>
    /// <exception cref="PlayTestException">No adapter in Chrome or Edge.</exception>
    public void RequireAdapter()
    {
        if (IsAvailable)
        {
            return;
        }
        if (!CapabilityTable.IsSupported(Capability.WebGpu, Browser))
        {
            throw new PlayTestNotSupportedException(CapabilityTable.NotSupportedMessage(Capability.WebGpu, Browser));
        }
        throw new PlayTestException("This test needs a WebGPU adapter, and " + Browser + " has none: " + UnavailableReason);
    }

    /// <summary>Describes the result in one line.</summary>
    /// <returns>For example "Chrome: WebGPU adapter intel gen-12lp (requested Available; browser status enabled; GPU ...)".</returns>
    public override string ToString()
    {
        var text = new StringBuilder(Browser.ToString()).Append(": ");
        if (IsAvailable)
        {
            text.Append("WebGPU adapter ").Append(string.Join(" ", new[] { AdapterVendor, AdapterArchitecture, AdapterDevice, AdapterDescription }
                .Where(s => !string.IsNullOrEmpty(s))));
        }
        else
        {
            text.Append("no WebGPU adapter (").Append(UnavailableReason).Append(')');
        }
        text.Append(" (requested ").Append(Requested);
        if (FeatureStatus != null)
        {
            text.Append("; browser status ").Append(FeatureStatus);
        }
        if (GpuDescription != null)
        {
            text.Append("; GPU ").Append(GpuDescription);
        }
        return text.Append(')').ToString();
    }

    private static string Reason(Browser browser, PlayTestWebGpu requested, BackendWebGpuStatus status)
    {
        if (status.ProbeError != null)
        {
            return "PlayTest could not ask the browser: " + status.ProbeError;
        }
        if (requested == PlayTestWebGpu.Unavailable)
        {
            return "PlayTestOptions.WebGpu is Unavailable for this application, so the browser was started without WebGPU.";
        }
        if (!status.ApiPresent)
        {
            return browser == Browser.Firefox
                ? "Firefox offers no WebGPU here: its pages have no WebGPU interface (navigator.gpu)."
                : "the page has no WebGPU interface (navigator.gpu): WebGPU needs a secure context, such as http://127.0.0.1 or https.";
        }
        return "the browser gave the page no adapter" + (status.FeatureStatus != null ? " (its WebGPU status: " + status.FeatureStatus + ")" : "") + ".";
    }
}
