using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Network;
using CodeBrix.WebPlatform.PlayTest.Protocols;

namespace CodeBrix.WebPlatform.PlayTest.Engine;

/// <summary>
/// The context's network (phase 6): the request, response and console events of all its pages, its routes (run after
/// a page's own), its extra headers and its offline state. Both reach every page of the context, also pages opened
/// later: the back end applies them before a new page runs.
/// </summary>
internal sealed partial class BrowserContextImpl
{
    private readonly EventWaiters<IConsoleMessage> consoleWaiters = new EventWaiters<IConsoleMessage>("console");
    private IReadOnlyList<KeyValuePair<string, string>> extraHeaders = Array.Empty<KeyValuePair<string, string>>();
    private bool offline;
    private Task networkUpdate = Task.CompletedTask;

    /// <inheritdoc/>
    public event EventHandler<IConsoleMessage> Console;

    /// <inheritdoc/>
    public event EventHandler<IRequest> Request;

    /// <inheritdoc/>
    public event EventHandler<IRequest> RequestFailed;

    /// <inheritdoc/>
    public event EventHandler<IRequest> RequestFinished;

    /// <inheritdoc/>
    public event EventHandler<IResponse> Response;

    /// <summary>The context's routes, the newest first.</summary>
    internal RouteList Routes { get; } = new RouteList();

    /// <summary>The context's extra headers.</summary>
    internal IReadOnlyList<KeyValuePair<string, string>> ExtraHeaders => Volatile.Read(ref extraHeaders);

    /// <inheritdoc/>
    public Task<IConsoleMessage> WaitForConsoleMessageAsync(BrowserContextWaitForConsoleMessageOptions options = default)
    {
        ThrowIfClosed();
        return consoleWaiters.WaitAsync(options?.Predicate, Timeouts.ActionTimeout(options?.Timeout), WaiterClosedReason);
    }

    /// <inheritdoc/>
    public async Task<IConsoleMessage> RunAndWaitForConsoleMessageAsync(Func<Task> action, BrowserContextRunAndWaitForConsoleMessageOptions options = default)
    {
        ArgumentNullException.ThrowIfNull(action);
        ThrowIfClosed();
        var waiting = consoleWaiters.WaitAsync(options?.Predicate, Timeouts.ActionTimeout(options?.Timeout), WaiterClosedReason);
        try
        {
            await action().ConfigureAwait(false);
        }
        catch
        {
            _ = waiting.ContinueWith(t => _ = t.Exception, CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);
            throw;
        }
        return await waiting.ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public Task<IAsyncDisposable> RouteAsync(string url, Action<IRoute> handler, BrowserContextRouteOptions options = default)
        => AddRouteAsync(UrlMatcher.Glob(url, BaseUrl), url, handler, options?.Times);

    /// <inheritdoc/>
    public Task<IAsyncDisposable> RouteAsync(Regex url, Action<IRoute> handler, BrowserContextRouteOptions options = default)
        => AddRouteAsync(UrlMatcher.Pattern(url), url, handler, options?.Times);

    /// <inheritdoc/>
    public Task<IAsyncDisposable> RouteAsync(Func<string, bool> url, Action<IRoute> handler, BrowserContextRouteOptions options = default)
        => AddRouteAsync(UrlMatcher.Predicate(url), url, handler, options?.Times);

    /// <inheritdoc/>
    public Task<IAsyncDisposable> RouteAsync(string url, Func<IRoute, Task> handler, BrowserContextRouteOptions options = default)
        => AddRouteAsync(UrlMatcher.Glob(url, BaseUrl), url, handler, options?.Times);

    /// <inheritdoc/>
    public Task<IAsyncDisposable> RouteAsync(Regex url, Func<IRoute, Task> handler, BrowserContextRouteOptions options = default)
        => AddRouteAsync(UrlMatcher.Pattern(url), url, handler, options?.Times);

    /// <inheritdoc/>
    public Task<IAsyncDisposable> RouteAsync(Func<string, bool> url, Func<IRoute, Task> handler, BrowserContextRouteOptions options = default)
        => AddRouteAsync(UrlMatcher.Predicate(url), url, handler, options?.Times);

    /// <inheritdoc/>
    public Task UnrouteAsync(string url, Action<IRoute> handler = default) => RemoveRoutesAsync(url, handler);

    /// <inheritdoc/>
    public Task UnrouteAsync(Regex url, Action<IRoute> handler = default) => RemoveRoutesAsync(url, handler);

    /// <inheritdoc/>
    public Task UnrouteAsync(Func<string, bool> url, Action<IRoute> handler = default) => RemoveRoutesAsync(url, handler);

    /// <inheritdoc/>
    public Task UnrouteAsync(string url, Func<IRoute, Task> handler) => RemoveRoutesAsync(url, handler);

    /// <inheritdoc/>
    public Task UnrouteAsync(Regex url, Func<IRoute, Task> handler) => RemoveRoutesAsync(url, handler);

    /// <inheritdoc/>
    public Task UnrouteAsync(Func<string, bool> url, Func<IRoute, Task> handler) => RemoveRoutesAsync(url, handler);

    /// <inheritdoc/>
    public async Task UnrouteAllAsync(BrowserContextUnrouteAllOptions options = default)
    {
        var removed = Routes.Clear();
        await RouteStops.StopAsync(removed, options?.Behavior).ConfigureAwait(false);
        await UpdateInterceptionAsync().ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task SetExtraHTTPHeadersAsync(IEnumerable<KeyValuePair<string, string>> headers)
    {
        var list = Network.ExtraHeaders.Validate(headers);
        ThrowIfClosed();
        using var action = Events.Begin("browserContext.setExtraHTTPHeaders", null, null);
        Volatile.Write(ref extraHeaders, list);
        await ApplyNetworkAsync().ConfigureAwait(false);
        action.Succeed();
    }

    /// <inheritdoc/>
    public async Task SetOfflineAsync(bool offline)
    {
        ThrowIfClosed();
        using var action = Events.Begin("browserContext.setOffline", offline ? "offline" : "online", null);
        Volatile.Write(ref this.offline, offline);
        await ApplyNetworkAsync().ConfigureAwait(false);
        action.Succeed();
    }

    /// <summary>The context options' extra headers and offline state, set before the context's first page.</summary>
    /// <param name="headers">The extra headers, or null.</param>
    /// <param name="startOffline">The offline option, or null.</param>
    /// <returns>The work.</returns>
    internal Task SetUpNetworkAsync(IEnumerable<KeyValuePair<string, string>> headers, bool? startOffline)
    {
        if (headers == null && startOffline != true)
        {
            return Task.CompletedTask;
        }
        if (headers != null)
        {
            Volatile.Write(ref extraHeaders, Network.ExtraHeaders.Validate(headers));
        }
        Volatile.Write(ref offline, startOffline == true);
        return ApplyNetworkAsync();
    }

    /// <summary>Pauses the requests of every page while the context or the page has routes; popups follow the context's routes.</summary>
    /// <returns>The work.</returns>
    internal async Task UpdateInterceptionAsync()
    {
        await ApplyNetworkAsync().ConfigureAwait(false);
        var updates = new List<Task>();
        foreach (var page in Pages)
        {
            updates.Add(((PageImpl)page).UpdateInterceptionAsync());
        }
        await Task.WhenAll(updates).ConfigureAwait(false);
    }

    /// <summary>A request of one of the context's pages started.</summary>
    /// <param name="request">The request.</param>
    internal void RaiseRequest(IRequest request) => BrowserImpl.Raise(() => Request?.Invoke(this, request), Events);

    /// <summary>A response of one of the context's pages started.</summary>
    /// <param name="response">The response.</param>
    internal void RaiseResponse(IResponse response) => BrowserImpl.Raise(() => Response?.Invoke(this, response), Events);

    /// <summary>A request of one of the context's pages finished.</summary>
    /// <param name="request">The request.</param>
    internal void RaiseRequestFinished(IRequest request) => BrowserImpl.Raise(() => RequestFinished?.Invoke(this, request), Events);

    /// <summary>A request of one of the context's pages failed.</summary>
    /// <param name="request">The request.</param>
    internal void RaiseRequestFailed(IRequest request) => BrowserImpl.Raise(() => RequestFailed?.Invoke(this, request), Events);

    /// <summary>Hands a console message of one of the context's pages to the context's waiters.</summary>
    /// <param name="message">The message.</param>
    internal void PublishConsole(IConsoleMessage message) => consoleWaiters.Publish(message);

    /// <summary>Raises the context's Console event.</summary>
    /// <param name="message">The message.</param>
    internal void RaiseConsole(IConsoleMessage message) => BrowserImpl.Raise(() => Console?.Invoke(this, message), Events);

    /// <summary>The context closed: its console waiters end.</summary>
    private void ReleaseNetwork() => consoleWaiters.FailAll(Closed.Error(CloseReasonOrBrowsers()));

    private async Task<IAsyncDisposable> AddRouteAsync(UrlMatcher matcher, object key, Delegate handler, int? times)
    {
        ArgumentNullException.ThrowIfNull(handler);
        ThrowIfClosed();
        Routes.Add(new RouteEntry(matcher, key, handler, times));
        Events.Record(EventKind.Network, "browserContext.route", matcher.Description, null);
        await UpdateInterceptionAsync().ConfigureAwait(false);
        return new RouteRemoval(() => RemoveRoutesAsync(key, handler));
    }

    private async Task RemoveRoutesAsync(object key, Delegate handler)
    {
        ArgumentNullException.ThrowIfNull(key);
        Routes.Remove(key, handler);
        await UpdateInterceptionAsync().ConfigureAwait(false);
    }

    /// <summary>Hands the context's network settings to the back end (one update after another).</summary>
    private Task ApplyNetworkAsync()
    {
        lock (gate)
        {
            var previous = networkUpdate;
            networkUpdate = ApplyNetworkAfterAsync(previous);
            return networkUpdate;
        }
    }

    private async Task ApplyNetworkAfterAsync(Task previous)
    {
        try
        {
            await previous.ConfigureAwait(false);
        }
        catch (PlayTestException)
        {
            // The previous update's failure was reported to its caller.
        }
        if (IsClosed)
        {
            return;
        }
        var settings = new BackendNetworkSettings
        {
            ExtraHeaders = ExtraHeaders,
            Offline = Volatile.Read(ref offline),
            InterceptNewPages = Routes.Count > 0,
        };
        try
        {
            await BrowserImpl.Backend.ApplyContextNetworkAsync(BackendContext, settings, CancellationToken.None).ConfigureAwait(false);
        }
        catch (PlayTestException) when (IsClosed)
        {
            // Closed meanwhile.
        }
    }
}
