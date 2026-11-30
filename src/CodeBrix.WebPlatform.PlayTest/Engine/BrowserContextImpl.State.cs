using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Protocols;

namespace CodeBrix.WebPlatform.PlayTest.Engine;

/// <summary>
/// The context's cookies, saved sign-in state and permissions (phase 5). Cookies and permissions go through the
/// protocols. localStorage is read from a page that shows the origin; an origin no page shows is reached through one
/// of PlayTest's short-lived STORAGE PAGES: a tab of the context (never one of its <see cref="Pages"/>) that shows an
/// empty document of the origin, served by PlayTest through the protocol, so none of the site's code runs.
/// </summary>
internal sealed partial class BrowserContextImpl
{
    /// <inheritdoc/>
    public Task<IReadOnlyList<BrowserContextCookiesResult>> CookiesAsync() => CookiesForAsync(Array.Empty<string>());

    /// <inheritdoc/>
    public Task<IReadOnlyList<BrowserContextCookiesResult>> CookiesAsync(string urls) => CookiesForAsync(urls == null ? Array.Empty<string>() : new[] { urls });

    /// <inheritdoc/>
    public Task<IReadOnlyList<BrowserContextCookiesResult>> CookiesAsync(IEnumerable<string> urls) => CookiesForAsync((urls ?? Array.Empty<string>()).ToList());

    /// <inheritdoc/>
    public Task AddCookiesAsync(IEnumerable<Cookie> cookies)
    {
        ArgumentNullException.ThrowIfNull(cookies);
        var toWrite = cookies.Select(CookieRules.ToWrite).ToList();
        return RunAsync("browserContext.addCookies", toWrite.Count + " cookie(s)", async action =>
        {
            await Backend.AddCookiesAsync(BackendContext, toWrite, CancellationToken.None).ConfigureAwait(false);
            return true;
        });
    }

    /// <inheritdoc/>
    public Task ClearCookiesAsync(BrowserContextClearCookiesOptions options = default)
        => RunAsync("browserContext.clearCookies", null, async action =>
        {
            if (!CookieRules.HasClearFilter(options))
            {
                await Backend.ClearCookiesAsync(BackendContext, CancellationToken.None).ConfigureAwait(false);
                return true;
            }
            // The familiar way with a filter: the matching cookies are written again, expired.
            var all = await Backend.GetCookiesAsync(BackendContext, CancellationToken.None).ConfigureAwait(false);
            var matching = all.Where(c => CookieRules.MatchesClearFilter(c, options)).Select(CookieRules.Expired).ToList();
            action.Step(matching.Count + " cookie(s) match the filter");
            if (matching.Count > 0)
            {
                await Backend.AddCookiesAsync(BackendContext, matching, CancellationToken.None).ConfigureAwait(false);
            }
            return true;
        });

    /// <inheritdoc/>
    public Task GrantPermissionsAsync(IEnumerable<string> permissions, BrowserContextGrantPermissionsOptions options = default)
    {
        ArgumentNullException.ThrowIfNull(permissions);
        var names = permissions.ToList();
        foreach (var name in names)
        {
            BackendPermissionNames.Check(name);
        }
        string origin = null;
        if (options?.Origin != null)
        {
            origin = StorageStateOrigin.Normalize(options.Origin) ?? throw new ArgumentException("Not an http(s) origin: " + options.Origin);
        }
        return RunAsync("browserContext.grantPermissions", string.Join(", ", names) + (origin != null ? " for " + origin : ""), async action =>
        {
            await Backend.GrantPermissionsAsync(BackendContext, names, origin, CancellationToken.None).ConfigureAwait(false);
            return true;
        });
    }

    /// <inheritdoc/>
    public Task ClearPermissionsAsync()
        => RunAsync("browserContext.clearPermissions", null, async action =>
        {
            await Backend.ClearPermissionsAsync(BackendContext, CancellationToken.None).ConfigureAwait(false);
            return true;
        });

    /// <inheritdoc/>
    public Task<string> StorageStateAsync(BrowserContextStorageStateOptions options = default)
        => RunAsync("browserContext.storageState", options?.Path, async action =>
        {
            var state = new StorageState();
            foreach (var cookie in await Backend.GetCookiesAsync(BackendContext, CancellationToken.None).ConfigureAwait(false))
            {
                state.Cookies.Add(StorageState.FromBackend(cookie));
            }
            var remaining = new List<string>();
            foreach (var origin in VisitedOrigins)
            {
                // First from a page that shows the origin now; otherwise through a storage page.
                var live = Pages.Cast<PageImpl>().FirstOrDefault(p => !p.IsClosed && StorageStateOrigin.Normalize(p.Url) == origin);
                if (live == null)
                {
                    remaining.Add(origin);
                    continue;
                }
                try
                {
                    AddOrigin(state, origin, await Backend.GetLocalStorageAsync(live.BackendPage, CancellationToken.None).ConfigureAwait(false));
                }
                catch (PlayTestException)
                {
                    // The page changed meanwhile: read it through a storage page instead.
                    remaining.Add(origin);
                }
            }
            if (remaining.Count > 0)
            {
                await WithStoragePageAsync(action, remaining, async (page, origin) =>
                    AddOrigin(state, origin, await Backend.GetLocalStorageAsync(page, CancellationToken.None).ConfigureAwait(false))).ConfigureAwait(false);
            }
            var json = state.ToJson();
            if (options?.Path != null)
            {
                var path = System.IO.Path.GetFullPath(options.Path);
                var folder = System.IO.Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(folder))
                {
                    Directory.CreateDirectory(folder);
                }
                await File.WriteAllTextAsync(path, json).ConfigureAwait(false);
            }
            return json;
        });

    /// <inheritdoc/>
    public Task SetStorageStateAsync(string storageStatePath)
    {
        ArgumentNullException.ThrowIfNull(storageStatePath);
        return RunAsync("browserContext.setStorageState", storageStatePath, async action =>
        {
            var state = ReadStateFile(storageStatePath);
            // The familiar rule: the context's cookies and the localStorage of every origin it knows are replaced.
            await Backend.ClearCookiesAsync(BackendContext, CancellationToken.None).ConfigureAwait(false);
            await ApplyStorageStateAsync(action, state, replaceKnownOrigins: true).ConfigureAwait(false);
            return true;
        });
    }

    /// <summary>
    /// Starts the context from a saved state (BrowserNewContextOptions.StorageState / StorageStatePath): its cookies, and
    /// the localStorage of each of its origins written through a storage page, before the context's first page.
    /// </summary>
    /// <param name="json">The state as JSON text, or null.</param>
    /// <param name="path">The state's file, or null.</param>
    /// <returns>The work.</returns>
    internal async Task StartFromStorageStateAsync(string json, string path)
    {
        var state = json != null ? StorageState.Parse(json, null) : ReadStateFile(path);
        using var action = Events.Begin("browserContext.setStorageState", path ?? "(text)", null);
        try
        {
            await ApplyStorageStateAsync(action, state, replaceKnownOrigins: false).ConfigureAwait(false);
            action.Succeed();
        }
        catch (Exception ex)
        {
            action.Fail(ex);
            throw;
        }
    }

    private async Task ApplyStorageStateAsync(ActionScope action, StorageState state, bool replaceKnownOrigins)
    {
        var cookies = state.BackendCookies();
        if (cookies.Count > 0)
        {
            await Backend.AddCookiesAsync(BackendContext, cookies, CancellationToken.None).ConfigureAwait(false);
        }
        var items = new Dictionary<string, IReadOnlyList<KeyValuePair<string, string>>>(StringComparer.Ordinal);
        foreach (var origin in state.Origins)
        {
            var normalized = StorageStateOrigin.Normalize(origin.Origin);
            if (normalized != null)
            {
                items[normalized] = origin.Items();
            }
        }
        var origins = new List<string>(items.Where(p => p.Value.Count > 0).Select(p => p.Key));
        if (replaceKnownOrigins)
        {
            // Every origin the context knows is set: to the state's items, or emptied.
            origins = VisitedOrigins.Concat(items.Keys).Distinct(StringComparer.Ordinal).ToList();
        }
        if (origins.Count > 0)
        {
            await WithStoragePageAsync(action, origins, (page, origin) =>
                Backend.SetLocalStorageAsync(page, items.TryGetValue(origin, out var list) ? list : Array.Empty<KeyValuePair<string, string>>(), CancellationToken.None)).ConfigureAwait(false);
        }
        lock (gate)
        {
            visitedOrigins.Clear();
            visitedOrigins.UnionWith(items.Keys);
        }
    }

    /// <summary>Runs work for each origin in one storage page of this context, which is closed afterwards.</summary>
    private async Task WithStoragePageAsync(ActionScope action, IReadOnlyList<string> origins, Func<BackendPage, string, Task> work)
    {
        var page = await Backend.CreatePageAsync(BackendContext, CancellationToken.None).ConfigureAwait(false);
        try
        {
            foreach (var origin in origins)
            {
                action.Step("  storage page: an empty document of " + origin);
                await Backend.ShowBlankDocumentOfOriginAsync(page, origin, CancellationToken.None).ConfigureAwait(false);
                await work(page, origin).ConfigureAwait(false);
            }
        }
        finally
        {
            try
            {
                await Backend.ClosePageAsync(page, CancellationToken.None).ConfigureAwait(false);
            }
            catch (PlayTestException) when (IsClosed)
            {
                // The context went away meanwhile.
            }
        }
    }

    private static void AddOrigin(StorageState state, string origin, IReadOnlyList<KeyValuePair<string, string>> items)
    {
        if (items.Count == 0)
        {
            return;
        }
        state.Origins.Add(new StorageStateOrigin
        {
            Origin = origin,
            LocalStorage = items.Select(i => new StorageStateItem { Name = i.Key, Value = i.Value }).ToList(),
        });
    }

    private static StorageState ReadStateFile(string path)
    {
        var full = System.IO.Path.GetFullPath(path);
        if (!File.Exists(full))
        {
            throw new PlayTestException("The saved storage state file does not exist: " + full);
        }
        return StorageState.Parse(File.ReadAllText(full), full);
    }

    private async Task<IReadOnlyList<BrowserContextCookiesResult>> CookiesForAsync(IReadOnlyList<string> urls)
        => await RunAsync("browserContext.cookies", urls.Count == 0 ? null : string.Join(", ", urls), async action =>
        {
            var all = await Backend.GetCookiesAsync(BackendContext, CancellationToken.None).ConfigureAwait(false);
            return (IReadOnlyList<BrowserContextCookiesResult>)CookieRules.ForUrls(all, urls).Select(CookieRules.ToResult).ToList();
        }).ConfigureAwait(false);

    private IBrowserBackend Backend => BrowserImpl.Backend;

    /// <summary>One public operation of the context: closed check, SlowMo, an action in the event stream with its outcome.</summary>
    private async Task<T> RunAsync<T>(string name, string target, Func<ActionScope, Task<T>> body)
    {
        ThrowIfClosed();
        using var action = Events.Begin(name, target, null);
        try
        {
            await BrowserImpl.PauseAsync().ConfigureAwait(false);
            var result = await body(action).ConfigureAwait(false);
            action.Succeed();
            return result;
        }
        catch (Exception ex)
        {
            action.Fail(ex);
            if (ex is PlayTestException && !(ex is TargetClosedException) && IsClosed)
            {
                throw Closed.Error(CloseReasonOrBrowsers(), ex);
            }
            throw;
        }
    }
}
