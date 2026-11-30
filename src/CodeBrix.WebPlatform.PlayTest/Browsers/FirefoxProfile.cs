using System;
using System.Collections.Generic;
using System.Text;

namespace CodeBrix.WebPlatform.PlayTest.Browsers;

/// <summary>
/// The Firefox command line and the preferences written into the fresh profile's <c>user.js</c>
/// before start: the set proved in phase 1, with the options'
/// contributions.
/// </summary>
internal static class FirefoxProfile
{
    /// <summary>Preferences for repeatability, always written (values are user.js literals).</summary>
    public static readonly IReadOnlyList<KeyValuePair<string, string>> RepeatabilityPreferences = new[]
    {
        // First run, default browser, start page.
        Pref("browser.shell.checkDefaultBrowser", "false"),
        Pref("browser.startup.homepage_override.mstone", "\"ignore\""),
        Pref("startup.homepage_welcome_url", "\"about:blank\""),
        Pref("startup.homepage_welcome_url.additional", "\"\""),
        Pref("browser.startup.page", "0"),
        Pref("browser.startup.homepage", "\"about:blank\""),
        Pref("browser.newtabpage.enabled", "false"),
        Pref("browser.aboutwelcome.enabled", "false"),
        Pref("trailhead.firstrun.didSeeAboutWelcome", "true"),
        Pref("browser.sessionstore.resume_from_crash", "false"),
        Pref("browser.tabs.warnOnClose", "false"),
        Pref("browser.warnOnQuit", "false"),
        // Updates.
        Pref("app.update.auto", "false"),
        Pref("app.update.disabledForTesting", "true"),
        Pref("extensions.update.enabled", "false"),
        Pref("extensions.getAddons.cache.enabled", "false"),
        // Telemetry, studies, experiments, data-reporting prompts.
        Pref("datareporting.policy.dataSubmissionEnabled", "false"),
        Pref("datareporting.policy.dataSubmissionPolicyBypassNotification", "true"),
        Pref("datareporting.healthreport.uploadEnabled", "false"),
        Pref("toolkit.telemetry.enabled", "false"),
        Pref("toolkit.telemetry.unified", "false"),
        Pref("toolkit.telemetry.reportingpolicy.firstRun", "false"),
        Pref("app.normandy.enabled", "false"),
        Pref("app.shield.optoutstudies.enabled", "false"),
        Pref("messaging-system.rsexperimentloader.enabled", "false"),
        Pref("browser.discovery.enabled", "false"),
        Pref("browser.newtabpage.activity-stream.feeds.telemetry", "false"),
        Pref("browser.newtabpage.activity-stream.telemetry", "false"),
        Pref("browser.ping-centre.telemetry", "false"),
        // Background traffic to Mozilla services.
        Pref("services.settings.server", "\"http://127.0.0.1:9/remote-settings-disabled\""),
        Pref("network.captive-portal-service.enabled", "false"),
        Pref("network.connectivity-service.enabled", "false"),
        Pref("browser.safebrowsing.malware.enabled", "false"),
        Pref("browser.safebrowsing.phishing.enabled", "false"),
        Pref("browser.safebrowsing.downloads.enabled", "false"),
        Pref("browser.safebrowsing.downloads.remote.enabled", "false"),
        Pref("browser.safebrowsing.blockedURIs.enabled", "false"),
        // Back and forward always load the document again: no back-forward cache (as for Chrome and Edge).
        Pref("browser.sessionhistory.max_total_viewers", "0"),
        // A JSON or plain-text response is shown as the text it is, as in Chrome and Edge (not in the JSON viewer).
        Pref("devtools.jsonview.enabled", "false"),
        // Scale factor 1.
        Pref("layout.css.devPixelsPerPx", "\"1.0\""),
        // Downloads without a dialog (overridden per test by browser.setDownloadBehavior).
        Pref("browser.download.always_ask_before_handling_new_types", "false"),
        Pref("browser.download.folderList", "2"),
        Pref("browser.download.useDownloadDir", "true"),
    };

    /// <summary>The command-line arguments.</summary>
    /// <param name="options">The launch options.</param>
    /// <param name="profileDirectory">The fresh temporary profile.</param>
    /// <returns>The arguments, in order.</returns>
    public static List<string> BuildArguments(BrowserLaunchOptions options, string profileDirectory)
    {
        var arguments = new List<string>();
        if (options.Headless)
        {
            arguments.Add("--headless");
        }
        arguments.Add("--no-remote");
        arguments.Add("--profile");
        arguments.Add(profileDirectory);
        // Port 0: Firefox picks a free port and writes it to <profile>/WebDriverBiDiServer.json.
        arguments.Add("--remote-debugging-port=0");
        arguments.AddRange(options.ExtraArguments);
        arguments.Add("about:blank");
        return arguments;
    }

    /// <summary>The <c>user.js</c> text.</summary>
    /// <param name="options">The launch options.</param>
    /// <param name="downloadDirectory">The launch's download folder.</param>
    /// <returns>The file content.</returns>
    public static string BuildUserJs(BrowserLaunchOptions options, string downloadDirectory)
    {
        var preferences = new List<KeyValuePair<string, string>>(RepeatabilityPreferences)
        {
            Pref("browser.download.dir", Quote(downloadDirectory)),
            // Simulated OS theme fixed at launch (proved): 0 dark, 1 light, 2 follow the system.
            Pref("layout.css.prefers-color-scheme.content-override", options.DarkColorScheme ? "0" : "1"),
            // Autoplay (proved: 0 lets an AudioContext reach "running" without a gesture); 1 blocks audible media.
            Pref("media.autoplay.default", options.AllowAutoplay ? "0" : "1"),
        };
        if (options.Muted)
        {
            // NOT proved in phase 1 (Firefox has no mute switch on the command line; this preference scales every
            // output to silence). To confirm by ear in phase 7.
            preferences.Add(Pref("media.volume_scale", "\"0.0\""));
        }
        if (options.WebGpu == WebGpuLaunchMode.Unavailable)
        {
            // Firefox 161 on the laptop has no WebGPU at all ('gpu' in navigator is false); this keeps it off on
            // builds that do have it. Not proved (nothing to switch off here).
            preferences.Add(Pref("dom.webgpu.enabled", "false"));
        }
        var text = new StringBuilder();
        foreach (var pair in preferences)
        {
            text.Append("user_pref(\"").Append(pair.Key).Append("\", ").Append(pair.Value).Append(");\n");
        }
        return text.ToString();
    }

    /// <summary>Quotes a string as a user.js literal.</summary>
    /// <param name="value">The text.</param>
    /// <returns>The literal.</returns>
    public static string Quote(string value)
        => "\"" + value.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal) + "\"";

    private static KeyValuePair<string, string> Pref(string name, string value) => new KeyValuePair<string, string>(name, value);
}
