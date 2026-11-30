using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace CodeBrix.WebPlatform.PlayTest.Engine;

/// <summary>The <see cref="IPlayTest"/> returned by <see cref="PlayTest.CreateAsync"/>.</summary>
internal sealed class PlayTestImpl : IPlayTest
{
    private readonly object gate = new object();
    private readonly List<BrowserImpl> browsers = new List<BrowserImpl>();
    private bool disposed;

    /// <summary>Creates the launcher.</summary>
    public PlayTestImpl()
    {
        Chromium = new BrowserTypeImpl(this, BrowserType.Chromium);
        Firefox = new BrowserTypeImpl(this, BrowserType.Firefox);
        Selectors = new SelectorsImpl();
    }

    /// <inheritdoc/>
    public IBrowserType Chromium { get; }

    /// <inheritdoc/>
    public IBrowserType Firefox { get; }

    /// <inheritdoc/>
    public ISelectors Selectors { get; }

    /// <inheritdoc/>
    public IBrowserType this[string browserType] => (browserType ?? "").ToLowerInvariant() switch
    {
        BrowserType.Chromium => Chromium,
        BrowserType.Firefox => Firefox,
        _ => null,
    };

    /// <summary>The browsers launched and still open.</summary>
    internal IReadOnlyList<BrowserImpl> Browsers
    {
        get
        {
            lock (gate)
            {
                return browsers.ToArray();
            }
        }
    }

    /// <summary>Closes every browser launched from here that is still open.</summary>
    public void Dispose()
    {
        BrowserImpl[] open;
        lock (gate)
        {
            if (disposed)
            {
                return;
            }
            disposed = true;
            open = browsers.ToArray();
            browsers.Clear();
        }
        // Off the caller's synchronisation context, so a blocking Dispose cannot deadlock.
        Task.Run(async () =>
        {
            foreach (var browser in open)
            {
                await browser.CloseAsync().ConfigureAwait(false);
            }
        }).GetAwaiter().GetResult();
    }

    /// <summary>
    /// Receives every protocol message of the browsers launched from now on (null: none). For the library's own
    /// tests (the injected-script guard) and, later, for tracing.
    /// </summary>
    internal Internal.IProtocolLogSink ProtocolLog { get; set; }

    internal void Add(BrowserImpl browser)
    {
        lock (gate)
        {
            if (disposed)
            {
                throw new ObjectDisposedException(nameof(IPlayTest), "This IPlayTest has been disposed; create another with PlayTest.CreateAsync.");
            }
            browsers.Add(browser);
        }
    }

    internal void Remove(BrowserImpl browser)
    {
        lock (gate)
        {
            browsers.Remove(browser);
        }
    }

    internal void ThrowIfDisposed()
    {
        lock (gate)
        {
            if (disposed)
            {
                throw new ObjectDisposedException(nameof(IPlayTest), "This IPlayTest has been disposed; create another with PlayTest.CreateAsync.");
            }
        }
    }
}
