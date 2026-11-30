using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Browsers;
using CodeBrix.WebPlatform.PlayTest.Emulation;
using CodeBrix.WebPlatform.PlayTest.Engine;
using CodeBrix.WebPlatform.PlayTest.Protocols;

namespace CodeBrix.WebPlatform.PlayTest.Hosting;

/// <summary>
/// The browsers of one <see cref="PlayTestApplication"/>: one of each kind, launched on first need with the
/// application's resolved preferences (headless or headed, SlowMo, muted unless audible, sound allowed to start
/// without a user gesture, the simulated theme) and shared for the application's life (plan 7.3). A browser that
/// was closed or crashed is launched again on the next request; a failed launch is not remembered.
/// </summary>
/// <remarks>
/// It launches through the engine's own launch path rather than <see cref="IBrowserType.LaunchAsync"/>, because
/// the public launch options carry no sound or WebGPU setting and the run's preferences would otherwise win over the
/// application's code options. Each newly launched browser is asked once what it offers of WebGPU (phase 7).
/// </remarks>
internal sealed class ApplicationBrowsers : IAsyncDisposable
{
    /// <summary>The longest the WebGPU probe of a newly launched browser may take.</summary>
    internal static readonly TimeSpan WebGpuProbeLimit = TimeSpan.FromSeconds(30);

    private readonly PlayTestPreferences preferences;
    private readonly PlayTestWebGpu webGpu;
    private readonly string origin;
    private readonly ConcurrentDictionary<Browser, PlayTestWebGpuInfo> webGpuInfo = new ConcurrentDictionary<Browser, PlayTestWebGpuInfo>();
    private readonly PlayTestImpl playTest = new PlayTestImpl();
    private readonly ConcurrentDictionary<Browser, Lazy<Task<BrowserImpl>>> browsers = new ConcurrentDictionary<Browser, Lazy<Task<BrowserImpl>>>();
    private int disposed;

    /// <summary>Creates the (empty) set.</summary>
    /// <param name="preferences">The application's resolved preferences.</param>
    /// <param name="webGpu">The application's WebGPU request.</param>
    /// <param name="baseUrl">The application's address (the WebGPU probe asks a page of its origin), or null for no probe.</param>
    public ApplicationBrowsers(PlayTestPreferences preferences, PlayTestWebGpu webGpu = PlayTestWebGpu.Available, string baseUrl = null)
    {
        this.preferences = preferences;
        this.webGpu = webGpu;
        origin = baseUrl == null ? null : new Uri(baseUrl).GetLeftPart(UriPartial.Authority);
    }

    /// <summary>What a launched browser offers of WebGPU, or null when that browser has not been launched (or not probed).</summary>
    /// <param name="kind">The browser.</param>
    /// <returns>The information, or null.</returns>
    public PlayTestWebGpuInfo WebGpuOf(Browser kind) => webGpuInfo.TryGetValue(kind, out var info) ? info : null;

    /// <summary>The browsers launched so far that are still connected.</summary>
    public IReadOnlyList<IBrowser> Launched
        => browsers.Values
            .Where(lazy => lazy.IsValueCreated && lazy.Value.IsCompletedSuccessfully && lazy.Value.Result.IsConnected)
            .Select(lazy => (IBrowser)lazy.Value.Result)
            .ToList();

    /// <summary>The shared browser of a kind, launched on first call.</summary>
    /// <param name="kind">Chrome, Edge or Firefox.</param>
    /// <returns>The connected browser.</returns>
    /// <exception cref="PlayTestException">The browser is not installed, or could not be started.</exception>
    public async Task<IBrowser> GetAsync(Browser kind)
    {
        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Choose Browser.Chrome, Browser.Edge or Browser.Firefox.");
        }
        while (true)
        {
            ThrowIfDisposed();
            var lazy = browsers.GetOrAdd(kind, k => new Lazy<Task<BrowserImpl>>(() => LaunchAsync(k), LazyThreadSafetyMode.ExecutionAndPublication));
            BrowserImpl browser;
            try
            {
                browser = await lazy.Value.ConfigureAwait(false);
            }
            catch
            {
                // A failed launch is reported to this caller only; the next request tries again.
                browsers.TryRemove(new KeyValuePair<Browser, Lazy<Task<BrowserImpl>>>(kind, lazy));
                throw;
            }
            if (browser.IsConnected)
            {
                return browser;
            }
            // Closed by the test or gone: forget it and launch a fresh one.
            browsers.TryRemove(new KeyValuePair<Browser, Lazy<Task<BrowserImpl>>>(kind, lazy));
        }
    }

    /// <summary>Closes every browser launched here.</summary>
    /// <returns>The work.</returns>
    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0)
        {
            return;
        }
        foreach (var lazy in browsers.Values)
        {
            if (!lazy.IsValueCreated)
            {
                continue;
            }
            try
            {
                var browser = await lazy.Value.ConfigureAwait(false);
                await browser.CloseAsync().ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is PlayTestException || ex is TimeoutException || ex is ObjectDisposedException)
            {
                // A browser that never launched, or is gone already: nothing to close.
            }
        }
        browsers.Clear();
        // Closes anything still registered with the launcher (normally nothing by now).
        playTest.Dispose();
    }

    /// <summary>The launch settings of a browser of this application.</summary>
    /// <param name="kind">The browser.</param>
    /// <param name="slowMo">The resolved SlowMo, in milliseconds.</param>
    /// <returns>The settings.</returns>
    internal BrowserLaunchOptions LaunchSettings(Browser kind, out float slowMo)
    {
        var requested = new BrowserTypeLaunchOptions
        {
            Channel = kind == Browser.Edge ? "msedge" : kind == Browser.Chrome ? "chrome" : null,
            Headless = preferences.Headless,
            SlowMo = preferences.SlowMo,
        };
        var launch = RunEnvironment.LaunchSettings(requested, out slowMo);
        launch.Muted = !preferences.Audible;
        launch.AllowAutoplay = true;
        launch.DarkColorScheme = preferences.Theme == ApplicationTheme.Dark;
        launch.LaunchTimeout = TimeSpan.FromMilliseconds(BrowserTypeImpl.DefaultLaunchTimeoutMilliseconds);
        // The application's WebGPU option (phase 7). Firefox is never given WebGPU: Available changes nothing there.
        launch.WebGpu = webGpu == PlayTestWebGpu.Unavailable ? WebGpuLaunchMode.Unavailable : WebGpuLaunchMode.Available;
        return launch;
    }

    private async Task<BrowserImpl> LaunchAsync(Browser kind)
    {
        var launch = LaunchSettings(kind, out float slowMo);
        var type = (BrowserTypeImpl)(kind == Browser.Firefox ? playTest.Firefox : playTest.Chromium);
        var backend = await BrowserBackends.LaunchAsync(kind, launch).ConfigureAwait(false);
        if (origin != null)
        {
            // What the browser offers of WebGPU, asked once, in a probe tab of its own (PlayTestApplication.WebGpu).
            BackendWebGpuStatus status;
            using (var limit = new CancellationTokenSource(WebGpuProbeLimit))
            {
                try
                {
                    status = await backend.ProbeWebGpuAsync(origin, limit.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    status = new BackendWebGpuStatus { ProbeError = "the probe took longer than " + WebGpuProbeLimit.TotalSeconds + " s" };
                }
            }
            webGpuInfo[kind] = new PlayTestWebGpuInfo(kind, webGpu, status);
        }
        var browser = new BrowserImpl(playTest, type, backend, slowMo);
        try
        {
            playTest.Add(browser);
        }
        catch (ObjectDisposedException)
        {
            // Disposed while the browser started: never leave it running.
            await browser.CloseAsync().ConfigureAwait(false);
            throw;
        }
        return browser;
    }

    private void ThrowIfDisposed()
    {
        if (Volatile.Read(ref disposed) != 0)
        {
            throw new ObjectDisposedException(nameof(PlayTestApplication), "The application has been disposed.");
        }
    }
}
