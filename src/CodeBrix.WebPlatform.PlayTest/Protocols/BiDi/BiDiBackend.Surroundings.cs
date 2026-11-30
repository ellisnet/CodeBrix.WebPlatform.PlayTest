using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Emulation;
using CodeBrix.WebPlatform.PlayTest.Internal;

namespace CodeBrix.WebPlatform.PlayTest.Protocols.BiDi;

/// <summary>
/// The page's surroundings on Firefox over WebDriver BiDi (phase 5): popups (browsingContext.contextCreated with its
/// originalOpener), dialogs (userPromptOpened / handleUserPrompt), file choosers (input.fileDialogOpened, input.setFiles),
/// downloads (browser.setDownloadBehavior per user context, downloadWillBegin / downloadEnd), cookies (storage.*Cookie*
/// per user context), permissions (permissions.setPermission per origin), locale and time zone (emulation.*Override per
/// user context), and the blank document of an origin for PlayTest's storage pages (network.addIntercept +
/// provideResponse). localStorage has no protocol command: the catalogue's readLocalStorage / writeLocalStorage.
/// </summary>
internal sealed partial class BiDiBackend
{
    /// <summary>The document a storage page shows for an origin: empty HTML, no script.</summary>
    private const string BlankDocument = "<html></html>";

    /// <summary>Per user context: the permissions granted for every origin, and the origins they were granted to so far.</summary>
    private readonly ConcurrentDictionary<string, PermissionGrants> permissionGrants = new ConcurrentDictionary<string, PermissionGrants>(StringComparer.Ordinal);

    /// <inheritdoc/>
    public IBackendEventSink EventSink { get; set; }

    /// <inheritdoc/>
    public Task StartClosingWithBeforeUnloadAsync(BackendPage page, CancellationToken cancellationToken)
    {
        EnsureOpen(page);
        // promptUnload: the page's beforeunload handler runs and may raise its dialog. The answer waits for that
        // dialog, so it is not awaited: the tab closes, or stays, by itself.
        _ = Connected().SendAsync("browsingContext.close", new JsonObject { ["context"] = page.Id, ["promptUnload"] = true },
            System.Threading.Timeout.InfiniteTimeSpan, CancellationToken.None).ContinueWith(t => _ = t.Exception, CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task HandleDialogAsync(BackendDialog dialog, bool accept, string promptText, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(dialog);
        var parameters = new JsonObject { ["context"] = dialog.Page.Id, ["accept"] = accept };
        if (promptText != null)
        {
            parameters["userText"] = promptText;
        }
        return Connected().SendAsync("browsingContext.handleUserPrompt", parameters, null, cancellationToken);
    }

    /// <inheritdoc/>
    public Task SetFileChooserInterceptedAsync(BackendPage page, bool intercepted, CancellationToken cancellationToken)
    {
        // input.fileDialogOpened is subscribed for the whole session and reports every chooser; no switch is needed.
        EnsureOpen(page);
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public async Task SetInputFilesAsync(BackendElement element, IReadOnlyList<string> paths, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(element);
        EnsureOpen(element.Page);
        var files = new JsonArray();
        foreach (var path in paths)
        {
            files.Add(path);
        }
        try
        {
            await Connected().SendAsync("input.setFiles", new JsonObject
            {
                ["context"] = element.Page.Id,
                ["element"] = new JsonObject { ["sharedId"] = element.Key },
                ["files"] = files,
            }, null, cancellationToken).ConfigureAwait(false);
        }
        catch (ProtocolErrorException ex) when (StaleElementException.IsNodeGone(ex))
        {
            throw new StaleElementException("The element " + element.Node.Describe() + " is no longer attached to the page.", ex);
        }
        catch (ProtocolErrorException ex)
        {
            throw new PlayTestException("Setting the files of " + element.Node.Describe() + " failed: " + ex.ProtocolMessage, ex);
        }
    }

    /// <inheritdoc/>
    public Task SetDownloadBehaviorAsync(BackendContext context, string folder, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        var behavior = folder != null
            ? new JsonObject { ["type"] = "allowed", ["destinationFolder"] = folder }
            : new JsonObject { ["type"] = "denied" };
        return Connected().SendAsync("browser.setDownloadBehavior", new JsonObject
        {
            ["downloadBehavior"] = behavior,
            ["userContexts"] = new JsonArray { context.Id },
        }, null, cancellationToken);
    }

    /// <inheritdoc/>
    public Task CancelDownloadAsync(BackendContext context, string downloadId, CancellationToken cancellationToken)
    {
        Capabilities.Require(Capability.CancelDownload);
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<BackendCookie>> GetCookiesAsync(BackendContext context, CancellationToken cancellationToken)
    {
        var result = await Connected().SendAsync("storage.getCookies", new JsonObject { ["partition"] = Partition(context) }, null, cancellationToken).ConfigureAwait(false);
        var cookies = new List<BackendCookie>();
        foreach (var cookie in result.GetProperty("cookies").EnumerateArray())
        {
            cookies.Add(new BackendCookie
            {
                Name = Text(cookie, "name") ?? "",
                Value = cookie.TryGetProperty("value", out var value) ? Text(value, "value") ?? "" : "",
                Domain = Text(cookie, "domain") ?? "",
                Path = Text(cookie, "path") ?? "/",
                Expires = cookie.TryGetProperty("expiry", out var expiry) && expiry.ValueKind == JsonValueKind.Number ? expiry.GetDouble() : -1,
                HttpOnly = cookie.TryGetProperty("httpOnly", out var httpOnly) && httpOnly.ValueKind == JsonValueKind.True,
                Secure = cookie.TryGetProperty("secure", out var secure) && secure.ValueKind == JsonValueKind.True,
                SameSite = Text(cookie, "sameSite") switch
                {
                    "strict" => "Strict",
                    "lax" => "Lax",
                    _ => "None",
                },
            });
        }
        return cookies;
    }

    /// <inheritdoc/>
    public async Task AddCookiesAsync(BackendContext context, IReadOnlyList<BackendCookie> cookies, CancellationToken cancellationToken)
    {
        foreach (var cookie in cookies)
        {
            var item = new JsonObject
            {
                ["name"] = cookie.Name,
                ["value"] = new JsonObject { ["type"] = "string", ["value"] = cookie.Value },
                ["domain"] = cookie.Domain,
                ["path"] = cookie.Path,
                ["httpOnly"] = cookie.HttpOnly,
                ["secure"] = cookie.Secure,
            };
            // Firefox reports "none" for a cookie set without the attribute, but refuses to SET SameSite=None on a
            // cookie that is not secure: such a cookie is written without the attribute, which gives it back as it was.
            if (cookie.SameSite != null && !(cookie.SameSite == "None" && !cookie.Secure))
            {
                item["sameSite"] = cookie.SameSite.ToLowerInvariant();
            }
            if (cookie.Expires >= 0)
            {
                item["expiry"] = (long)Math.Floor(cookie.Expires);
            }
            try
            {
                await Connected().SendAsync("storage.setCookie", new JsonObject { ["cookie"] = item, ["partition"] = Partition(context) }, null, cancellationToken).ConfigureAwait(false);
            }
            catch (ProtocolErrorException ex)
            {
                throw new PlayTestException("Firefox refused the cookie " + cookie + ": " + ex.ProtocolMessage, ex);
            }
        }
    }

    /// <inheritdoc/>
    public Task ClearCookiesAsync(BackendContext context, CancellationToken cancellationToken)
        => Connected().SendAsync("storage.deleteCookies", new JsonObject { ["partition"] = Partition(context) }, null, cancellationToken);

    /// <inheritdoc/>
    public async Task<IReadOnlyList<KeyValuePair<string, string>>> GetLocalStorageAsync(BackendPage page, CancellationToken cancellationToken)
    {
        // No protocol command reads localStorage: the catalogue's readLocalStorage, in the sandbox realm.
        var result = RemoteValues.ToPlainJson(await CallCatalogueAsync(page, CatalogueFunction.ReadLocalStorage, null, Array.Empty<JsonNode>(), cancellationToken).ConfigureAwait(false)) as JsonArray;
        var items = new List<KeyValuePair<string, string>>();
        foreach (var entry in result ?? new JsonArray())
        {
            var pair = entry.AsArray();
            items.Add(new KeyValuePair<string, string>(pair[0]?.GetValue<string>() ?? "", pair[1]?.GetValue<string>() ?? ""));
        }
        return items;
    }

    /// <inheritdoc/>
    public async Task SetLocalStorageAsync(BackendPage page, IReadOnlyList<KeyValuePair<string, string>> items, CancellationToken cancellationToken)
    {
        var array = new JsonArray();
        foreach (var item in items)
        {
            array.Add(new JsonArray { item.Key, item.Value });
        }
        await CallCatalogueAsync(page, CatalogueFunction.WriteLocalStorage, null, new JsonNode[] { array }, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task ShowBlankDocumentOfOriginAsync(BackendPage page, string origin, CancellationToken cancellationToken)
    {
        EnsureOpen(page);
        var connected = Connected();
        var intercept = await connected.SendAsync("network.addIntercept", new JsonObject
        {
            ["phases"] = new JsonArray { "beforeRequestSent" },
            ["contexts"] = new JsonArray { page.Id },
        }, null, cancellationToken).ConfigureAwait(false);
        var interceptId = intercept.GetProperty("intercept").GetString();
        // Every request of this tab is answered here with an empty document: the site is never asked and none of its
        // code runs, yet the document has the origin's storage. A blocked request is always released.
        using var blocked = connected.Subscribe("network.beforeRequestSent", e =>
        {
            var p = e.Params;
            if (Text(p, "context") != page.Id || !p.TryGetProperty("isBlocked", out var isBlocked) || isBlocked.ValueKind != JsonValueKind.True)
            {
                return;
            }
            _ = connected.SendAsync("network.provideResponse", new JsonObject
            {
                ["request"] = RequestId(p),
                ["statusCode"] = 200,
                ["reasonPhrase"] = "OK",
                ["headers"] = new JsonArray
                {
                    new JsonObject { ["name"] = "content-type", ["value"] = new JsonObject { ["type"] = "string", ["value"] = "text/html; charset=utf-8" } },
                },
                ["body"] = new JsonObject { ["type"] = "string", ["value"] = BlankDocument },
            }, null, CancellationToken.None).ContinueWith(t => _ = t.Exception, CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);
        });
        try
        {
            await connected.BrowsingContext.NavigateAsync(page.Id, origin.TrimEnd('/') + "/", "complete", connected.Connection.CommandTimeout, cancellationToken).ConfigureAwait(false);
        }
        catch (ProtocolErrorException ex)
        {
            throw new PlayTestException("Opening an empty document of " + origin + " failed in " + Process.Label + ": " + ex.ProtocolMessage, ex);
        }
        finally
        {
            await connected.SendAsync("network.removeIntercept", new JsonObject { ["intercept"] = interceptId }, null, CancellationToken.None).ConfigureAwait(false);
        }
    }

    /// <inheritdoc/>
    public async Task GrantPermissionsAsync(BackendContext context, IReadOnlyList<string> names, string origin, CancellationToken cancellationToken)
    {
        // Clipboard access needs no permission in Firefox (proved in phase 1) and is not a Firefox permission name.
        var firefoxNames = names.Where(n => n != "clipboard-read" && n != "clipboard-write").ToList();
        var grants = permissionGrants.GetOrAdd(context.Id, _ => new PermissionGrants());
        if (origin != null)
        {
            await SetPermissionsAsync(context, firefoxNames, origin, "granted", cancellationToken).ConfigureAwait(false);
            grants.Remember(origin, firefoxNames);
            return;
        }
        // For every origin: BiDi grants per origin, so the names are granted to the origin of every open page now and
        // to the origin of every later navigation before it starts (PrepareNavigationAsync, and navigationStarted for
        // the navigations the page itself makes).
        grants.AddEveryOrigin(firefoxNames);
        foreach (var page in pages.Values.Where(p => ReferenceEquals(p.Context, context)).ToList())
        {
            var pageOrigin = OriginOf(page.Lifecycle.Url);
            if (pageOrigin != null)
            {
                await GrantEveryOriginNamesAsync(context, pageOrigin, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    /// <inheritdoc/>
    public async Task ClearPermissionsAsync(BackendContext context, CancellationToken cancellationToken)
    {
        if (!permissionGrants.TryRemove(context.Id, out var grants))
        {
            return;
        }
        foreach (var (origin, names) in grants.Granted())
        {
            await SetPermissionsAsync(context, names, origin, "prompt", cancellationToken).ConfigureAwait(false);
        }
    }

    /// <inheritdoc/>
    public async Task PrepareNavigationAsync(BackendPage page, string url, CancellationToken cancellationToken)
    {
        var origin = OriginOf(url);
        if (origin != null)
        {
            await GrantEveryOriginNamesAsync(page.Context, origin, cancellationToken).ConfigureAwait(false);
        }
    }

    // ------------------------------------------------------------------ events

    private void SubscribeSurroundings()
    {
        subscriptions.Add(client.Subscribe("browsingContext.userPromptOpened", e =>
        {
            var page = PageOf(e);
            if (page == null)
            {
                return;
            }
            EventSink?.OnDialogOpened(new BackendDialog
            {
                Page = page,
                Type = Text(e.Params, "type") ?? "alert",
                Message = Text(e.Params, "message") ?? "",
                DefaultValue = Text(e.Params, "defaultValue") ?? "",
            });
        }));
        subscriptions.Add(client.Subscribe("browsingContext.userPromptClosed", e =>
        {
            var page = PageOf(e);
            if (page != null)
            {
                EventSink?.OnDialogClosed(page);
            }
        }));
        subscriptions.Add(client.Subscribe("input.fileDialogOpened", e =>
        {
            var page = PageOf(e);
            if (page == null || !e.Params.TryGetProperty("element", out var element))
            {
                return;
            }
            EventSink?.OnFileChooserOpened(new BackendFileChooser
            {
                Page = page,
                ElementKey = Text(element, "sharedId"),
                IsMultiple = e.Params.TryGetProperty("multiple", out var multiple) && multiple.ValueKind == JsonValueKind.True,
            });
        }));
        subscriptions.Add(client.Subscribe("browsingContext.downloadWillBegin", e =>
        {
            var page = PageOf(e);
            var id = Text(e.Params, "download") ?? Text(e.Params, "navigation");
            if (page == null || id == null)
            {
                return;
            }
            EventSink?.OnDownloadStarted(new BackendDownload
            {
                Page = page,
                Id = id,
                Url = Text(e.Params, "url"),
                SuggestedFilename = Text(e.Params, "suggestedFilename") ?? "",
            });
        }));
        subscriptions.Add(client.Subscribe("browsingContext.downloadEnd", e =>
        {
            var id = Text(e.Params, "download") ?? Text(e.Params, "navigation");
            if (id != null)
            {
                EventSink?.OnDownloadFinished(id, Text(e.Params, "status") == "complete", Text(e.Params, "filepath"));
            }
        }));
        subscriptions.Add(client.Subscribe("browsingContext.navigationStarted", e =>
        {
            // A navigation the page makes itself: permissions granted for every origin reach the new origin too.
            var page = PageOf(e);
            var origin = OriginOf(Text(e.Params, "url"));
            if (page != null && origin != null)
            {
                _ = GrantEveryOriginNamesAsync(page.Context, origin, CancellationToken.None).ContinueWith(
                    t => _ = t.Exception, CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);
            }
        }));
    }

    private void OnContextCreated(ProtocolEvent protocolEvent)
    {
        var p = protocolEvent.Params;
        var id = Text(p, "context");
        // Frames and the tabs of user contexts PlayTest did not make (Firefox's own) are not pages of the engine.
        if (id == null || Text(p, "parent") != null || !contexts.TryGetValue(Text(p, "userContext") ?? "", out var context))
        {
            return;
        }
        var page = pages.GetOrAdd(id, _ => new BackendPage(context, id, id, null, new PageLifecycle(computesNetworkIdle: true)));
        var openerId = Text(p, "originalOpener");
        if (openerId != null && pages.TryGetValue(openerId, out var opener))
        {
            page.Opener = opener;
        }
        else if (pendingCreates.TryGetValue(context.Id, out var pending) && pending > 0)
        {
            // PlayTest's own new tab (NewPageAsync or a storage page).
            return;
        }
        // A tab the browser opened in a context with routes: its requests are paused from its start.
        InterceptNewPage(page);
        // On the dispatch task, before any other event of the new tab: the engine adopts it with nothing missed.
        EventSink?.OnPageOpened(page, page.Opener);
    }

    private BackendPage PageOf(ProtocolEvent protocolEvent)
    {
        var id = Text(protocolEvent.Params, "context");
        return id != null && pages.TryGetValue(id, out var page) ? page : null;
    }

    private async Task GrantEveryOriginNamesAsync(BackendContext context, string origin, CancellationToken cancellationToken)
    {
        if (!permissionGrants.TryGetValue(context.Id, out var grants))
        {
            return;
        }
        var names = grants.TakeEveryOriginNamesFor(origin);
        if (names.Count > 0)
        {
            await SetPermissionsAsync(context, names, origin, "granted", cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task SetPermissionsAsync(BackendContext context, IReadOnlyList<string> names, string origin, string state, CancellationToken cancellationToken)
    {
        foreach (var name in names)
        {
            try
            {
                await Connected().SendAsync("permissions.setPermission", new JsonObject
                {
                    ["descriptor"] = new JsonObject { ["name"] = name },
                    ["state"] = state,
                    ["origin"] = origin,
                    ["userContext"] = context.Id,
                }, null, cancellationToken).ConfigureAwait(false);
            }
            catch (ProtocolErrorException ex)
            {
                throw new PlayTestException("Firefox refused the permission \"" + name + "\" for " + origin + ": " + ex.ProtocolMessage, ex);
            }
        }
    }

    private async Task ApplyLocaleAndTimeZoneAsync(string context, string userContext, EmulationSettings settings, CancellationToken cancellationToken)
    {
        if (settings.Locale != null)
        {
            var parameters = new JsonObject { ["locale"] = settings.Locale };
            BiDiBrowsingContextModule.Target(parameters, context, userContext);
            await Connected().SendAsync("emulation.setLocaleOverride", parameters, null, cancellationToken).ConfigureAwait(false);
        }
        if (settings.TimezoneId != null)
        {
            var parameters = new JsonObject { ["timezone"] = settings.TimezoneId };
            BiDiBrowsingContextModule.Target(parameters, context, userContext);
            try
            {
                await Connected().SendAsync("emulation.setTimezoneOverride", parameters, null, cancellationToken).ConfigureAwait(false);
            }
            catch (ProtocolErrorException ex)
            {
                throw new PlayTestException("Invalid timezone ID: " + settings.TimezoneId + " (" + ex.ProtocolMessage + ").", ex);
            }
        }
    }

    private static JsonObject Partition(BackendContext context) => new JsonObject { ["type"] = "storageKey", ["userContext"] = context.Id };

    private static string OriginOf(string url)
        => Uri.TryCreate(url, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
            ? uri.GetLeftPart(UriPartial.Authority)
            : null;

    /// <summary>The permissions of one user context: granted for every origin, and the origins each name reached.</summary>
    private sealed class PermissionGrants
    {
        private readonly object gate = new object();
        private readonly List<string> everyOrigin = new List<string>();
        private readonly Dictionary<string, HashSet<string>> granted = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);

        /// <summary>Adds names granted for every origin.</summary>
        public void AddEveryOrigin(IEnumerable<string> names)
        {
            lock (gate)
            {
                foreach (var name in names)
                {
                    if (!everyOrigin.Contains(name))
                    {
                        everyOrigin.Add(name);
                    }
                }
            }
        }

        /// <summary>Records names granted to one origin.</summary>
        public void Remember(string origin, IEnumerable<string> names)
        {
            lock (gate)
            {
                if (!granted.TryGetValue(origin, out var set))
                {
                    set = new HashSet<string>(StringComparer.Ordinal);
                    granted[origin] = set;
                }
                set.UnionWith(names);
            }
        }

        /// <summary>The every-origin names the origin has not been granted yet, recorded as granted now.</summary>
        public IReadOnlyList<string> TakeEveryOriginNamesFor(string origin)
        {
            lock (gate)
            {
                if (!granted.TryGetValue(origin, out var set))
                {
                    set = new HashSet<string>(StringComparer.Ordinal);
                    granted[origin] = set;
                }
                var missing = everyOrigin.Where(n => !set.Contains(n)).ToList();
                set.UnionWith(missing);
                return missing;
            }
        }

        /// <summary>Every origin with the names granted to it.</summary>
        public IReadOnlyList<(string Origin, IReadOnlyList<string> Names)> Granted()
        {
            lock (gate)
            {
                return granted.Select(p => (p.Key, (IReadOnlyList<string>)p.Value.ToList())).ToList();
            }
        }
    }
}
