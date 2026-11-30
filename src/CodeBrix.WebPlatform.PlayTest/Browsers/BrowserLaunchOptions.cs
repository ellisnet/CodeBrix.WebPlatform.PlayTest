using System;
using System.Collections.Generic;
using CodeBrix.WebPlatform.PlayTest.Internal;

namespace CodeBrix.WebPlatform.PlayTest.Browsers;

/// <summary>What a launch asks of WebGPU (plan section 9).</summary>
internal enum WebGpuLaunchMode
{
    /// <summary>Nothing requested: the browser's own default (the plan's default).</summary>
    NotRequested,

    /// <summary>Start the browser with what this platform needs for a real adapter.</summary>
    Available,

    /// <summary>Switch WebGPU off, so a test can cover an application's fallback.</summary>
    Unavailable,
}

/// <summary>
/// The launch layer's options. Defaults are the plan's: headless, muted, WebGPU not requested, sound
/// allowed to start without a user gesture, the simulated OS theme light.
/// </summary>
internal sealed class BrowserLaunchOptions
{
    /// <summary>Headless (the default) or the real browser window.</summary>
    public bool Headless { get; set; } = true;

    /// <summary>Silence the browser's audio output (the default).</summary>
    public bool Muted { get; set; } = true;

    /// <summary>Let media and Web Audio start without a user gesture (the default), so tests need no artificial click.</summary>
    public bool AllowAutoplay { get; set; } = true;

    /// <summary>The WebGPU request.</summary>
    public WebGpuLaunchMode WebGpu { get; set; } = WebGpuLaunchMode.NotRequested;

    /// <summary>The simulated OS colour scheme at launch: false light (the default), true dark.</summary>
    public bool DarkColorScheme { get; set; }

    /// <summary>An executable to launch instead of discovering one; a missing file means "not found".</summary>
    public string ExecutablePath { get; set; }

    /// <summary>The limit from process start to a ready protocol session.</summary>
    public TimeSpan LaunchTimeout { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>The limit for the graceful close through the protocol before processes are killed.</summary>
    public TimeSpan CloseTimeout { get; set; } = TimeSpan.FromSeconds(5);

    /// <summary>Extra command-line arguments, appended after PlayTest's own.</summary>
    public IList<string> ExtraArguments { get; } = new List<string>();

    /// <summary>Extra environment variables for the browser process.</summary>
    public IDictionary<string, string> Environment { get; } = new Dictionary<string, string>(StringComparer.Ordinal);

    /// <summary>Receives every protocol message of the launched browser; may be null.</summary>
    public IProtocolLogSink ProtocolLog { get; set; }

    /// <summary>The parent temporary folder for launch folders; null for the default under the system temp folder.</summary>
    public string TemporaryRoot { get; set; }
}
