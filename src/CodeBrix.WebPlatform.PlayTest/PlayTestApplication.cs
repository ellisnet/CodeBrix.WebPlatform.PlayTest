using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Emulation;
using CodeBrix.WebPlatform.PlayTest.Hosting;

namespace CodeBrix.WebPlatform.PlayTest;

/// <summary>
/// The web application under test: its backend (hosted inside the test process, started as a separate program, or a
/// site already running) and the browsers that open it. Start one per test process in a fixture, take a fresh
/// context or page from it per test, and dispose it when the run ends.
/// <code>
/// await using var app = await PlayTestApplication.LaunchAsync&lt;Program&gt;();
/// var page = await app.NewPageAsync();
/// await page.GotoAsync("/forms");                   // relative to app.BaseUrl
/// var state = app.Services.GetRequiredService&lt;MyState&gt;();
/// </code>
/// </summary>
/// <remarks>
/// <para>Preferences are resolved once, at launch (<see cref="Preferences"/>): code options, then the command line,
/// the environment, the test project's properties and the defaults. Every context the application creates gets the
/// application's address as its base, the fixed viewport of the case's orientation and the simulated theme; options
/// the caller sets win.</para>
/// <para>A browser of each kind is launched on first need (the kind the current test case is for, else the default)
/// and shared until the application is disposed. Several applications may run in one process, each on its own
/// port and with its own browsers.</para>
/// </remarks>
public sealed class PlayTestApplication : IAsyncDisposable
{
    /// <summary>The default time limit of <see cref="WaitForAsync{T}(Func{T}, Func{T, bool}, float?, string)"/>, in milliseconds.</summary>
    public const float DefaultWaitTimeout = 10000;

    private readonly IApplicationHost host;
    private readonly ApplicationBrowsers browsers;
    private readonly object gate = new object();
    private readonly List<IBrowserContext> contexts = new List<IBrowserContext>();
    private int disposed;

    private PlayTestApplication(IApplicationHost host, PlayTestPreferences preferences, PlayTestWebGpu webGpu)
    {
        this.host = host;
        Preferences = preferences;
        BaseUrl = host.BaseAddress.ToString();
        WebGpuOption = webGpu;
        browsers = new ApplicationBrowsers(preferences, webGpu, BaseUrl);
        Audio = new PlayTestAudio(preferences.Audible);
    }

    /// <summary>
    /// Gets what the application asked of WebGPU (<see cref="PlayTestOptions.WebGpu"/>; Available unless set).
    /// </summary>
    public PlayTestWebGpu WebGpuOption { get; }

    /// <summary>
    /// Gets what the browser of <see cref="BrowserKind"/> offers of WebGPU: whether a page of the application is given
    /// an adapter, and its description. Found once, when that browser was launched.
    /// </summary>
    /// <exception cref="PlayTestException">That browser has not been launched yet: call <see cref="NewPageAsync"/>,
    /// <see cref="NewContextAsync"/> or <see cref="GetBrowserAsync()"/> first, or use <see cref="GetWebGpuAsync"/>.</exception>
    public PlayTestWebGpuInfo WebGpu
    {
        get
        {
            ThrowIfDisposed();
            var kind = BrowserKind;
            return browsers.WebGpuOf(kind) ?? throw new PlayTestException(
                "WebGpu is known once the application's " + kind + " browser has been launched: call NewPageAsync, NewContextAsync or GetBrowserAsync first, or await GetWebGpuAsync.");
        }
    }

    /// <summary>
    /// Gets the sound of the application: whether it reaches the speakers, and the pages' audio contexts (Chrome and
    /// Edge) for assertions such as "audio is running".
    /// </summary>
    public PlayTestAudio Audio { get; }

    /// <summary>Gets how the backend is reached: inside the test process, as a separate program, or an attached site.</summary>
    public PlayTestHostingMode HostingMode => host.Mode;

    /// <summary>
    /// Gets the application's address, ending in '/', such as <c>http://127.0.0.1:41235/</c>. Every context the
    /// application creates uses it as its base, so <c>page.GotoAsync("/forms")</c> opens a page of the application.
    /// </summary>
    public string BaseUrl { get; }

    /// <summary>
    /// Gets the backend's service provider, for reading and preparing backend state directly (in-process mode only).
    /// </summary>
    /// <exception cref="PlayTestException">The backend runs outside the test process.</exception>
    /// <exception cref="ObjectDisposedException">The application has been disposed.</exception>
    public IServiceProvider Services
    {
        get
        {
            ThrowIfDisposed();
            return host.Services ?? throw new PlayTestException(
                "Services is available only when the backend runs inside the test process (PlayTestApplication.LaunchAsync<TEntryPoint>); "
                + "this application reaches " + host.Description + ". Read its state over HTTP instead, for example with WaitForAsync.");
        }
    }

    /// <summary>Gets the hosting environment the backend runs in (null for an attached site, which PlayTest did not start).</summary>
    public string EnvironmentName => host.EnvironmentName;

    /// <summary>Gets every preference of this application, resolved once at launch, with its source.</summary>
    public PlayTestPreferences Preferences { get; }

    /// <summary>Gets a value indicating whether the browsers run without a window; resolved once at launch.</summary>
    public bool Headless => Preferences.Headless;

    /// <summary>
    /// Gets a value indicating whether the page's sound reaches the speakers; resolved once at launch. False unless
    /// the run opted in, so PlayTests are silent by default; sound may always start without a click.
    /// </summary>
    public bool Audible => Preferences.Audible;

    /// <summary>Gets the delay before each browser operation, in milliseconds; resolved once at launch.</summary>
    public float SlowMo => Preferences.SlowMo;

    /// <summary>Gets the simulated operating-system theme, fixed for the application's life: the colour scheme of its contexts.</summary>
    public ApplicationTheme SystemTheme => Preferences.Theme;

    /// <summary>
    /// Gets the preferred orientation, resolved once at launch. A context gets the fixed viewport of the current test
    /// case's orientation (<see cref="PlayTestRun.CurrentOrientation"/>) when it has one, else of this one.
    /// </summary>
    public ScreenOrientation Orientation => Preferences.Orientation;

    /// <summary>Gets the default browser, resolved once at launch: the browser of code that runs outside a browser case.</summary>
    public Browser Browser => Preferences.Browser;

    /// <summary>
    /// Gets the browser the application uses now: the one the executing test case is for
    /// (<see cref="PlayTestRun.CurrentBrowser"/>), else <see cref="Browser"/>.
    /// </summary>
    public Browser BrowserKind => PlayTestRun.CurrentBrowser ?? Browser;

    /// <summary>
    /// Starts the backend INSIDE the test process on a real loopback port (a free one unless
    /// <see cref="PlayTestOptions.Port"/> fixes it), through ASP.NET Core's test host with Kestrel. Its services are then
    /// readable through <see cref="Services"/>, and <see cref="PlayTestOptions.ConfigureServices"/> can replace one with
    /// a stand-in.
    /// </summary>
    /// <remarks>
    /// The test project references the backend's project (a ProjectReference: its folder becomes the content root, whose
    /// <c>frontend-built</c> is served), and the backend declares <c>public partial class Program</c>. The backend runs in
    /// <see cref="PlayTestOptions.DefaultEnvironmentName"/> unless <see cref="PlayTestOptions.EnvironmentName"/> says
    /// otherwise. Its frontend must be built (<see cref="PlayTestOptions.EnsureFrontendBuilt"/>).
    /// </remarks>
    /// <typeparam name="TEntryPoint">The backend's <c>Program</c> class (or any public type of its assembly).</typeparam>
    /// <param name="options">The options, or null for the defaults.</param>
    /// <returns>The running application.</returns>
    /// <exception cref="ArgumentException">A selected preference value is invalid; the message names its source.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The port is not 0 to 65535.</exception>
    /// <exception cref="PlayTestException">The backend could not be started, or its frontend is not built.</exception>
    public static async Task<PlayTestApplication> LaunchAsync<TEntryPoint>(PlayTestOptions options = null) where TEntryPoint : class
    {
        options = new PlayTestOptions(options);
        var preferences = Prepare(options, out var environmentName);
        var host = await InProcessHost<TEntryPoint>.StartAsync(options, environmentName).ConfigureAwait(false);
        return new PlayTestApplication(host, preferences, options.WebGpu ?? PlayTestWebGpu.Available);
    }

    /// <summary>
    /// Starts the backend as a SEPARATE PROGRAM (a command, or a project through <c>dotnet run</c>:
    /// <see cref="PlayTestProcessStartInfo.ForProject"/>) on the address the start information gives, else on a free
    /// loopback port it passes on, and waits until the address answers. The program and every process it started are
    /// stopped when the application is disposed.
    /// </summary>
    /// <param name="startInfo">How to start the program.</param>
    /// <param name="options">The options, or null for the defaults.</param>
    /// <returns>The running application.</returns>
    /// <exception cref="ArgumentException">The start information names no program, or a selected preference value is invalid.</exception>
    /// <exception cref="PlayTestException">The frontend is not built, or the program did not start answering in time; the
    /// message carries the program's last output lines.</exception>
    public static async Task<PlayTestApplication> LaunchProcessAsync(PlayTestProcessStartInfo startInfo, PlayTestOptions options = null)
    {
        ArgumentNullException.ThrowIfNull(startInfo);
        options = new PlayTestOptions(options);
        var preferences = Prepare(options, out var environmentName);
        var host = await ProcessHost.StartAsync(startInfo, options, environmentName).ConfigureAwait(false);
        return new PlayTestApplication(host, preferences, options.WebGpu ?? PlayTestWebGpu.Available);
    }

    /// <summary>
    /// Tests a site that is ALREADY RUNNING at <paramref name="url"/>. Nothing is started or stopped; the site is only
    /// checked to answer. The hosting options (port, environment, frontend hook, services) do not apply.
    /// </summary>
    /// <param name="url">The site's address, such as <c>http://127.0.0.1:5251/</c>.</param>
    /// <param name="options">The options, or null for the defaults.</param>
    /// <returns>The application.</returns>
    /// <exception cref="ArgumentException">Not an absolute http or https URL, or a selected preference value is invalid.</exception>
    /// <exception cref="PlayTestException">Nothing answered at the address.</exception>
    public static async Task<PlayTestApplication> AttachAsync(string url, PlayTestOptions options = null)
    {
        options = new PlayTestOptions(options);
        var preferences = options.ResolvePreferences();
        var host = await AttachedHost.AttachAsync(url).ConfigureAwait(false);
        return new PlayTestApplication(host, preferences, options.WebGpu ?? PlayTestWebGpu.Available);
    }

    /// <summary>The shared browser of <see cref="BrowserKind"/>, launched on first need.</summary>
    /// <returns>The browser.</returns>
    /// <exception cref="PlayTestException">The browser is not installed, or could not be started.</exception>
    public Task<IBrowser> GetBrowserAsync() => GetBrowserAsync(BrowserKind);

    /// <summary>The shared browser of a kind, launched on first need with the application's preferences.</summary>
    /// <param name="browser">Chrome, Edge or Firefox.</param>
    /// <returns>The browser.</returns>
    /// <exception cref="PlayTestException">The browser is not installed, or could not be started.</exception>
    public Task<IBrowser> GetBrowserAsync(Browser browser)
    {
        ThrowIfDisposed();
        return browsers.GetAsync(browser);
    }

    /// <summary>
    /// What a browser of the application offers of WebGPU (see <see cref="WebGpu"/>), launching that browser first if
    /// needed.
    /// </summary>
    /// <param name="browser">Chrome, Edge or Firefox.</param>
    /// <returns>The information.</returns>
    /// <exception cref="PlayTestException">The browser is not installed, or could not be started.</exception>
    public async Task<PlayTestWebGpuInfo> GetWebGpuAsync(Browser browser)
    {
        await GetBrowserAsync(browser).ConfigureAwait(false);
        return browsers.WebGpuOf(browser) ?? throw new PlayTestException("PlayTest could not find out what " + browser + " offers of WebGPU.");
    }

    /// <summary>
    /// A new browser context (its own cookies and storage) in the browser of <see cref="BrowserKind"/>, with the
    /// application's settings: <see cref="BaseUrl"/> as the base of relative addresses, the fixed viewport of the case's
    /// orientation and the <see cref="SystemTheme"/> colour scheme. Options the caller sets win. It is closed when the
    /// application is disposed, if the test has not closed it.
    /// </summary>
    /// <param name="options">Settings of the caller's own, or null.</param>
    /// <returns>The context.</returns>
    public async Task<IBrowserContext> NewContextAsync(BrowserNewContextOptions options = null)
    {
        var browser = await GetBrowserAsync().ConfigureAwait(false);
        var settings = options == null ? new BrowserNewContextOptions() : new BrowserNewContextOptions(options);
        settings.BaseURL ??= BaseUrl;
        settings.ViewportSize ??= CaseViewport();
        settings.ColorScheme ??= ThemeColorScheme();
        var context = await browser.NewContextAsync(settings).ConfigureAwait(false);
        await TrackAsync(context).ConfigureAwait(false);
        return context;
    }

    /// <summary>
    /// A new page in a context of its own, with the application's settings (as <see cref="NewContextAsync"/>); closing
    /// the page closes its context. Its <see cref="IPage.Context"/> is closed when the application is disposed, if the
    /// test has not closed it.
    /// </summary>
    /// <param name="options">Settings of the caller's own, or null.</param>
    /// <returns>The page (blank until it navigates).</returns>
    public async Task<IPage> NewPageAsync(BrowserNewPageOptions options = null)
    {
        var browser = await GetBrowserAsync().ConfigureAwait(false);
        var settings = options == null ? new BrowserNewPageOptions() : new BrowserNewPageOptions(options);
        settings.BaseURL ??= BaseUrl;
        settings.ViewportSize ??= CaseViewport();
        settings.ColorScheme ??= ThemeColorScheme();
        var page = await browser.NewPageAsync(settings).ConfigureAwait(false);
        await TrackAsync(page.Context).ConfigureAwait(false);
        return page;
    }

    /// <summary>
    /// Polls <paramref name="probe"/> until <paramref name="predicate"/> accepts its value; use it for non-visual
    /// outcomes, such as backend state reaching a value after the page sent a request.
    /// </summary>
    /// <typeparam name="T">The probed value's type.</typeparam>
    /// <param name="probe">Reads the value (for example from a backend service through <see cref="Services"/>).</param>
    /// <param name="predicate">Decides whether the value is the expected outcome.</param>
    /// <param name="timeout">Milliseconds; null for <see cref="DefaultWaitTimeout"/>.</param>
    /// <param name="description">Names the outcome in the failure message.</param>
    /// <returns>The first accepted value.</returns>
    /// <exception cref="PlayTestException">No accepted value before the timeout; the message includes the last value.</exception>
    public Task<T> WaitForAsync<T>(Func<T> probe, Func<T, bool> predicate, float? timeout = null, string description = "application outcome")
    {
        ArgumentNullException.ThrowIfNull(probe);
        return WaitForAsync<T>(() => Task.FromResult(probe()), predicate, timeout, description);
    }

    /// <summary>
    /// Polls an asynchronous <paramref name="probe"/> (an HTTP request to the backend, for example) until
    /// <paramref name="predicate"/> accepts its value.
    /// </summary>
    /// <typeparam name="T">The probed value's type.</typeparam>
    /// <param name="probe">Reads the value.</param>
    /// <param name="predicate">Decides whether the value is the expected outcome.</param>
    /// <param name="timeout">Milliseconds; null for <see cref="DefaultWaitTimeout"/>.</param>
    /// <param name="description">Names the outcome in the failure message.</param>
    /// <returns>The first accepted value.</returns>
    /// <exception cref="PlayTestException">No accepted value before the timeout; the message includes the last value.</exception>
    public async Task<T> WaitForAsync<T>(Func<Task<T>> probe, Func<T, bool> predicate, float? timeout = null, string description = "application outcome")
    {
        ArgumentNullException.ThrowIfNull(probe);
        ArgumentNullException.ThrowIfNull(predicate);
        var limit = timeout ?? DefaultWaitTimeout;
        if (limit <= 0 || !float.IsFinite(limit))
        {
            throw new ArgumentOutOfRangeException(nameof(timeout), "The timeout is a positive number of milliseconds.");
        }
        var elapsed = Stopwatch.StartNew();
        T actual;
        do
        {
            actual = await probe().ConfigureAwait(false);
            if (predicate(actual))
            {
                return actual;
            }
            await Task.Delay(25).ConfigureAwait(false);
        }
        while (elapsed.Elapsed.TotalMilliseconds < limit);
        throw new PlayTestException("Timed out after " + limit.ToString("0.##", CultureInfo.InvariantCulture) + " ms waiting for "
                                    + description + ". Last observed value: " + Describe(actual));
    }

    /// <summary>
    /// Closes every context the application created that is still open, then its browsers, then stops the backend it
    /// started (an attached site keeps running). Safe to call more than once.
    /// </summary>
    /// <returns>The work.</returns>
    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0)
        {
            return;
        }
        try
        {
            IBrowserContext[] open;
            lock (gate)
            {
                open = contexts.ToArray();
                contexts.Clear();
            }
            foreach (var context in open)
            {
                try
                {
                    await context.CloseAsync().ConfigureAwait(false);
                }
                catch (Exception ex) when (ex is PlayTestException || ex is TimeoutException || ex is ObjectDisposedException)
                {
                    // The browser is gone already: closing it below is all that is left.
                }
            }
            await browsers.DisposeAsync().ConfigureAwait(false);
        }
        finally
        {
            await host.DisposeAsync().ConfigureAwait(false);
        }
    }

    /// <summary>The host (for the library's own tests).</summary>
    internal IApplicationHost Host => host;

    /// <summary>The browsers launched and still connected (for the library's own tests).</summary>
    internal IReadOnlyList<IBrowser> LaunchedBrowsers => browsers.Launched;

    private static PlayTestPreferences Prepare(PlayTestOptions options, out string environmentName)
    {
        if (options.Port is < 0 or > 65535)
        {
            throw new ArgumentOutOfRangeException(nameof(options), options.Port, "PlayTestOptions.Port must be 0 to 65535 (0 or null: a free port).");
        }
        environmentName = string.IsNullOrWhiteSpace(options.EnvironmentName) ? PlayTestOptions.DefaultEnvironmentName : options.EnvironmentName.Trim();
        return options.ResolvePreferences();
    }

    private static string Describe(object value)
    {
        switch (value)
        {
            case null:
                return "null";
            case string text:
                return "\"" + text + "\"";
            case IEnumerable items:
                return "[" + string.Join(", ", items.Cast<object>().Select(Describe)) + "]";
            case IFormattable formattable:
                return formattable.ToString(null, CultureInfo.InvariantCulture);
            default:
                return value.ToString();
        }
    }

    private ViewportSize CaseViewport()
    {
        var settings = EmulationSettings.For(PlayTestRun.CurrentOrientation ?? Orientation, null);
        return new ViewportSize { Width = settings.ViewportWidth, Height = settings.ViewportHeight };
    }

    private ColorScheme ThemeColorScheme() => SystemTheme == ApplicationTheme.Dark ? ColorScheme.Dark : ColorScheme.Light;

    private async Task TrackAsync(IBrowserContext context)
    {
        lock (gate)
        {
            if (Volatile.Read(ref disposed) == 0)
            {
                contexts.Add(context);
                context.Close += (_, closed) =>
                {
                    lock (gate)
                    {
                        contexts.Remove(closed);
                    }
                };
                return;
            }
        }
        // Disposed while the context was being made: never leave it open.
        await context.CloseAsync().ConfigureAwait(false);
        ThrowIfDisposed();
    }

    private void ThrowIfDisposed()
    {
        if (Volatile.Read(ref disposed) != 0)
        {
            throw new ObjectDisposedException(nameof(PlayTestApplication), "The application has been disposed.");
        }
    }
}
