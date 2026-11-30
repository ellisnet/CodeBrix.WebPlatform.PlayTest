using System.Collections.Generic;

namespace CodeBrix.WebPlatform.PlayTest.Browsers;

/// <summary>
/// The Chrome / Edge command line, exactly the set proved in phase 1 (identical for
/// both browsers), with the options' contributions.
/// </summary>
internal static class ChromiumArguments
{
    /// <summary>Flags for repeatability, always passed.</summary>
    public static readonly IReadOnlyList<string> RepeatabilityFlags = new[]
    {
        "--no-first-run",
        "--no-default-browser-check",
        "--disable-background-networking",
        "--disable-component-update",
        "--disable-sync",
        "--disable-default-apps",
        "--disable-extensions",
        "--disable-client-side-phishing-detection",
        "--disable-domain-reliability",
        "--disable-breakpad",
        "--disable-crash-reporter",
        "--disable-search-engine-choice-screen",
        "--disable-field-trial-config",
        "--disable-background-timer-throttling",
        "--disable-backgrounding-occluded-windows",
        "--disable-renderer-backgrounding",
        "--disable-hang-monitor",
        "--disable-ipc-flooding-protection",
        "--disable-popup-blocking",
        "--disable-prompt-on-repost",
        "--metrics-recording-only",
        "--no-service-autorun",
        "--no-pings",
        "--password-store=basic",
        "--use-mock-keychain",
        "--force-color-profile=srgb",
        "--force-device-scale-factor=1",
        "--window-size=1920,1080",
        "--hide-scrollbars",
        // Input sent right after a navigation is delivered, not dropped while the new document has not painted yet (a
        // first mouse move was lost now and then under load, phase 7; the familiar launch switches carry the same).
        "--allow-pre-commit-input",
    };

    /// <summary>Features switched off for repeatability.</summary>
    public static readonly IReadOnlyList<string> RepeatabilityDisabledFeatures = new[]
    {
        "Translate", "OptimizationHints", "MediaRouter", "DialMediaRouteProvider", "AutofillServerCommunication",
        "CertificateTransparencyComponentUpdater", "InterestFeedContentSuggestions", "CalculateNativeWinOcclusion",
        "HttpsUpgrades", "PaintHolding", "ProcessPerSiteUpToMainFrameThreshold", "SigninInterceptBubble",
        // Back and forward always load the document again (a page restored from the back-forward cache fires no
        // load event, so a history move could not be waited for the same way every time).
        "BackForwardCache",
    };

    /// <summary>Builds the argument list (the last argument is the start page, about:blank).</summary>
    /// <param name="options">The launch options.</param>
    /// <param name="profileDirectory">The fresh temporary profile (<c>--user-data-dir</c>).</param>
    /// <returns>The arguments, in order.</returns>
    public static List<string> Build(BrowserLaunchOptions options, string profileDirectory)
    {
        var arguments = new List<string> { "--user-data-dir=" + profileDirectory };
        if (options.Headless)
        {
            arguments.Add("--headless=new");
        }
        // Port 0: the browser picks a free port and writes it to <profile>/DevToolsActivePort.
        arguments.Add("--remote-debugging-port=0");
        arguments.AddRange(RepeatabilityFlags);
        if (options.Muted)
        {
            arguments.Add("--mute-audio");
        }
        if (options.AllowAutoplay)
        {
            arguments.Add("--autoplay-policy=no-user-gesture-required");
        }

        // Page.captureScreenshot draws a new surface for the capture instead of waiting for the page's own next frame
        // (phase 7; the familiar launch switches carry the same).
        var enable = new List<string> { "CDPScreenshotNewSurface" };
        var disable = new List<string>(RepeatabilityDisabledFeatures);
        switch (options.WebGpu)
        {
            case WebGpuLaunchMode.Available:
                // The laptop's proved recipe (headless Chrome and Edge 158: real adapter, rendered frames).
                // Other platforms may need other switches; to verify on those systems.
                enable.Add("Vulkan");
                arguments.Add("--enable-gpu");
                break;
            case WebGpuLaunchMode.Unavailable:
                // Proved: '--disable-gpu' gives adapter == null; '--disable-features=WebGPU' and '--disable-webgpu' do nothing.
                arguments.Add("--disable-gpu");
                break;
        }
        // Each of these must appear ONCE: a second '--disable-features=' replaces the first.
        if (disable.Count > 0)
        {
            arguments.Add("--disable-features=" + string.Join(",", disable));
        }
        if (enable.Count > 0)
        {
            arguments.Add("--enable-features=" + string.Join(",", enable));
        }
        arguments.AddRange(options.ExtraArguments);
        arguments.Add("about:blank");
        return arguments;
    }
}
