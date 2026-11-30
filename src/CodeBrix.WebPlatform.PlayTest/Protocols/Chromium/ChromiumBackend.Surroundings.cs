using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Emulation;

namespace CodeBrix.WebPlatform.PlayTest.Protocols.Chromium;

/// <summary>
/// The page's surroundings on Chrome and Edge (phase 5), all through the protocol: dialogs (Page.javascriptDialog*),
/// file choosers (Page.setInterceptFileChooserDialog, DOM.setFileInputFiles), downloads (Browser.setDownloadBehavior and
/// its events), cookies (Storage.*Cookies per browser context), localStorage (DOMStorage with the frame's storage key),
/// permissions (Browser.grantPermissions / resetPermissions), locale and time zone (Emulation.*Override), and the blank
/// document of an origin for PlayTest's storage pages (Fetch.enable + fulfillRequest).
/// </summary>
internal sealed partial class ChromiumBackend
{
    /// <summary>The document a storage page shows for an origin: empty HTML, no script.</summary>
    private const string BlankDocument = "<html></html>";

    private readonly ConcurrentDictionary<string, string> downloadFolders = new ConcurrentDictionary<string, string>(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, bool> domStorageEnabled = new ConcurrentDictionary<string, bool>(StringComparer.Ordinal);

    /// <inheritdoc/>
    public IBackendEventSink EventSink { get; set; }

    /// <inheritdoc/>
    public Task StartClosingWithBeforeUnloadAsync(BackendPage page, CancellationToken cancellationToken)
    {
        // Page.close on the page's own session runs the page's beforeunload handler (Target.closeTarget does not). The
        // answer can wait for the beforeunload dialog, so it is not awaited: the page closes, or stays, by itself.
        var session = SessionOf(page);
        _ = session.SendAsync("Page.close", null, System.Threading.Timeout.InfiniteTimeSpan, CancellationToken.None).ContinueWith(
            t => _ = t.Exception, CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task HandleDialogAsync(BackendDialog dialog, bool accept, string promptText, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(dialog);
        var parameters = new JsonObject { ["accept"] = accept };
        if (promptText != null)
        {
            parameters["promptText"] = promptText;
        }
        return SessionOf(dialog.Page).SendAsync("Page.handleJavaScriptDialog", parameters, null, cancellationToken);
    }

    /// <inheritdoc/>
    public Task SetFileChooserInterceptedAsync(BackendPage page, bool intercepted, CancellationToken cancellationToken)
        => SessionOf(page).SendAsync("Page.setInterceptFileChooserDialog", new { enabled = intercepted }, null, cancellationToken);

    /// <inheritdoc/>
    public async Task SetInputFilesAsync(BackendElement element, IReadOnlyList<string> paths, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(element);
        if (paths.Count == 0)
        {
            // DOM.setFileInputFiles with no files leaves the input unchanged (proved on Chrome 158): the input is cleared
            // through the catalogue's setInputValue (an empty value clears a file input; input and change fire).
            await SetInputValueAsync(element, "", cancellationToken).ConfigureAwait(false);
            return;
        }
        var files = new JsonArray();
        foreach (var path in paths)
        {
            files.Add(path);
        }
        try
        {
            await SessionOf(element.Page).SendAsync("DOM.setFileInputFiles", new JsonObject { ["files"] = files, ["backendNodeId"] = element.BackendNodeId }, null, cancellationToken).ConfigureAwait(false);
        }
        catch (ProtocolErrorException ex) when (StaleElementException.IsNodeGone(ex))
        {
            throw new StaleElementException("The element " + element.Node.Describe() + " is no longer attached to the page.", ex);
        }
    }

    /// <inheritdoc/>
    public Task SetDownloadBehaviorAsync(BackendContext context, string folder, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (folder != null)
        {
            downloadFolders[context.Id] = folder;
        }
        else
        {
            downloadFolders.TryRemove(context.Id, out _);
        }
        // allowAndName: each download is written to the folder under its guid; the events report it either way.
        var parameters = new JsonObject
        {
            ["behavior"] = folder != null ? "allowAndName" : "deny",
            ["browserContextId"] = context.Id,
            ["eventsEnabled"] = true,
        };
        if (folder != null)
        {
            parameters["downloadPath"] = folder;
        }
        return BrowserLevel().SendAsync("Browser.setDownloadBehavior", parameters, null, cancellationToken);
    }

    /// <inheritdoc/>
    public Task CancelDownloadAsync(BackendContext context, string downloadId, CancellationToken cancellationToken)
        => BrowserLevel().SendAsync("Browser.cancelDownload", new { guid = downloadId, browserContextId = context.Id }, null, cancellationToken);

    /// <inheritdoc/>
    public async Task<IReadOnlyList<BackendCookie>> GetCookiesAsync(BackendContext context, CancellationToken cancellationToken)
    {
        var result = await BrowserLevel().SendAsync("Storage.getCookies", new { browserContextId = context.Id }, null, cancellationToken).ConfigureAwait(false);
        var cookies = new List<BackendCookie>();
        foreach (var cookie in result.GetProperty("cookies").EnumerateArray())
        {
            cookies.Add(new BackendCookie
            {
                Name = Text(cookie, "name") ?? "",
                Value = Text(cookie, "value") ?? "",
                Domain = Text(cookie, "domain") ?? "",
                Path = Text(cookie, "path") ?? "/",
                // A session cookie reports -1 (and session: true).
                Expires = cookie.TryGetProperty("session", out var session) && session.ValueKind == JsonValueKind.True ? -1
                    : cookie.TryGetProperty("expires", out var expires) && expires.ValueKind == JsonValueKind.Number ? expires.GetDouble() : -1,
                HttpOnly = cookie.TryGetProperty("httpOnly", out var httpOnly) && httpOnly.ValueKind == JsonValueKind.True,
                Secure = cookie.TryGetProperty("secure", out var secure) && secure.ValueKind == JsonValueKind.True,
                // Chromium leaves sameSite out for a cookie set without the attribute: the browser treats it as Lax.
                SameSite = Text(cookie, "sameSite") ?? "Lax",
            });
        }
        return cookies;
    }

    /// <inheritdoc/>
    public Task AddCookiesAsync(BackendContext context, IReadOnlyList<BackendCookie> cookies, CancellationToken cancellationToken)
    {
        var list = new JsonArray();
        foreach (var cookie in cookies)
        {
            var item = new JsonObject
            {
                ["name"] = cookie.Name,
                ["value"] = cookie.Value,
                ["domain"] = cookie.Domain,
                ["path"] = cookie.Path,
                ["httpOnly"] = cookie.HttpOnly,
                ["secure"] = cookie.Secure,
            };
            if (cookie.SameSite != null)
            {
                item["sameSite"] = cookie.SameSite;
            }
            if (cookie.Expires >= 0)
            {
                item["expires"] = cookie.Expires;
            }
            list.Add(item);
        }
        return BrowserLevel().SendAsync("Storage.setCookies", new JsonObject { ["cookies"] = list, ["browserContextId"] = context.Id }, null, cancellationToken);
    }

    /// <inheritdoc/>
    public Task ClearCookiesAsync(BackendContext context, CancellationToken cancellationToken)
        => BrowserLevel().SendAsync("Storage.clearCookies", new { browserContextId = context.Id }, null, cancellationToken);

    /// <inheritdoc/>
    public async Task<IReadOnlyList<KeyValuePair<string, string>>> GetLocalStorageAsync(BackendPage page, CancellationToken cancellationToken)
    {
        var (session, storageId) = await StorageIdAsync(page, cancellationToken).ConfigureAwait(false);
        var result = await session.SendAsync("DOMStorage.getDOMStorageItems", new JsonObject { ["storageId"] = storageId }, null, cancellationToken).ConfigureAwait(false);
        var items = new List<KeyValuePair<string, string>>();
        foreach (var entry in result.GetProperty("entries").EnumerateArray())
        {
            items.Add(new KeyValuePair<string, string>(entry[0].GetString(), entry[1].GetString()));
        }
        return items;
    }

    /// <inheritdoc/>
    public async Task SetLocalStorageAsync(BackendPage page, IReadOnlyList<KeyValuePair<string, string>> items, CancellationToken cancellationToken)
    {
        var (session, storageId) = await StorageIdAsync(page, cancellationToken).ConfigureAwait(false);
        await session.SendAsync("DOMStorage.clear", new JsonObject { ["storageId"] = storageId.DeepClone() }, null, cancellationToken).ConfigureAwait(false);
        foreach (var item in items)
        {
            await session.SendAsync("DOMStorage.setDOMStorageItem", new JsonObject
            {
                ["storageId"] = storageId.DeepClone(),
                ["key"] = item.Key,
                ["value"] = item.Value,
            }, null, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <inheritdoc/>
    public async Task ShowBlankDocumentOfOriginAsync(BackendPage page, string origin, CancellationToken cancellationToken)
    {
        var session = SessionOf(page);
        // Every request of this page is answered here with an empty document: the site is never asked and none of its
        // code runs, yet the document has the origin's storage.
        using var paused = session.Subscribe("Fetch.requestPaused", e =>
        {
            var requestId = Text(e.Params, "requestId");
            _ = session.SendAsync("Fetch.fulfillRequest", new JsonObject
            {
                ["requestId"] = requestId,
                ["responseCode"] = 200,
                ["responseHeaders"] = new JsonArray { new JsonObject { ["name"] = "Content-Type", ["value"] = "text/html; charset=utf-8" } },
                ["body"] = Convert.ToBase64String(Encoding.UTF8.GetBytes(BlankDocument)),
            }, null, CancellationToken.None).ContinueWith(t => _ = t.Exception, CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);
        });
        await session.SendAsync("Fetch.enable", new JsonObject
        {
            ["patterns"] = new JsonArray { new JsonObject { ["urlPattern"] = "*", ["requestStage"] = "Request" } },
        }, null, cancellationToken).ConfigureAwait(false);
        try
        {
            await NavigateAsync(page, origin.TrimEnd('/') + "/", client.Connection.CommandTimeout, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            await session.SendAsync("Fetch.disable", null, null, CancellationToken.None).ConfigureAwait(false);
        }
    }

    /// <inheritdoc/>
    public Task GrantPermissionsAsync(BackendContext context, IReadOnlyList<string> names, string origin, CancellationToken cancellationToken)
    {
        var permissions = new JsonArray();
        foreach (var name in names)
        {
            foreach (var protocolName in ProtocolPermissions(name))
            {
                permissions.Add(protocolName);
            }
        }
        var parameters = new JsonObject { ["permissions"] = permissions, ["browserContextId"] = context.Id };
        if (origin != null)
        {
            parameters["origin"] = origin;
        }
        return BrowserLevel().SendAsync("Browser.grantPermissions", parameters, null, cancellationToken);
    }

    /// <inheritdoc/>
    public Task ClearPermissionsAsync(BackendContext context, CancellationToken cancellationToken)
        => BrowserLevel().SendAsync("Browser.resetPermissions", new { browserContextId = context.Id }, null, cancellationToken);

    /// <inheritdoc/>
    public Task PrepareNavigationAsync(BackendPage page, string url, CancellationToken cancellationToken) => Task.CompletedTask;

    // ------------------------------------------------------------------ set-up and events

    /// <summary>Locale and time zone, in the paused set-up of every page and on change: each command sent at once, in order.</summary>
    private IEnumerable<Task> LocaleAndTimeZoneCommands(ChromiumSession session, EmulationSettings settings, CancellationToken cancellationToken)
    {
        if (settings.Locale != null)
        {
            // setLocaleOverride covers Intl; navigator.language(s) and the Accept-Language header need the user-agent
            // override's acceptLanguage (proved in phase 1). A page that shares its renderer with another page of the
            // context (a popup with an opener) already has the override: Chromium then refuses a second one.
            yield return IgnoreAsync(session.SendAsync("Emulation.setLocaleOverride", new { locale = settings.Locale }, null, cancellationToken), "Another locale override is already in effect");
            yield return session.SendAsync("Emulation.setUserAgentOverride", new { userAgent = UserAgent, acceptLanguage = settings.Locale }, null, cancellationToken);
        }
        if (settings.TimezoneId != null)
        {
            yield return TimeZoneAsync(session.SendAsync("Emulation.setTimezoneOverride", new { timezoneId = settings.TimezoneId }, null, cancellationToken), settings.TimezoneId);
        }
    }

    private static async Task IgnoreAsync(Task command, string refusal)
    {
        try
        {
            await command.ConfigureAwait(false);
        }
        catch (ProtocolErrorException ex) when (ex.ProtocolMessage != null && ex.ProtocolMessage.Contains(refusal, StringComparison.Ordinal))
        {
            // Already in effect.
        }
    }

    private static async Task TimeZoneAsync(Task command, string timezoneId)
    {
        try
        {
            await command.ConfigureAwait(false);
        }
        catch (ProtocolErrorException ex) when (ex.ProtocolMessage != null && ex.ProtocolMessage.Contains("Timezone override is already in effect", StringComparison.Ordinal))
        {
            // Already in effect (a page sharing its renderer).
        }
        catch (ProtocolErrorException ex)
        {
            throw new PlayTestException("Invalid timezone ID: " + timezoneId + " (" + ex.ProtocolMessage + ").", ex);
        }
    }

    /// <summary>A page session's dialog and file-chooser events, wired before the page is resumed.</summary>
    private List<ProtocolSubscription> SubscribeSurroundings(ChromiumSession session, BackendPage page)
        => new List<ProtocolSubscription>
        {
            session.Subscribe("Page.javascriptDialogOpening", e => EventSink?.OnDialogOpened(new BackendDialog
            {
                Page = page,
                Type = Text(e.Params, "type") ?? "alert",
                Message = Text(e.Params, "message") ?? "",
                DefaultValue = Text(e.Params, "defaultPrompt") ?? "",
            })),
            session.Subscribe("Page.javascriptDialogClosed", _ => EventSink?.OnDialogClosed(page)),
            session.Subscribe("Page.fileChooserOpened", e =>
            {
                var p = e.Params;
                if (!p.TryGetProperty("backendNodeId", out var node) || node.ValueKind != JsonValueKind.Number)
                {
                    return;
                }
                EventSink?.OnFileChooserOpened(new BackendFileChooser
                {
                    Page = page,
                    ElementKey = node.GetInt32().ToString(System.Globalization.CultureInfo.InvariantCulture),
                    IsMultiple = Text(p, "mode") == "selectMultiple",
                });
            }),
        };

    private void OnDownloadWillBegin(ProtocolEvent protocolEvent)
    {
        var p = protocolEvent.Params;
        var frameId = Text(p, "frameId");
        BackendPage page = null;
        foreach (var candidate in pages.Values)
        {
            if (string.Equals(candidate.MainFrameId, frameId, StringComparison.Ordinal))
            {
                page = candidate;
                break;
            }
        }
        if (page == null)
        {
            return;
        }
        var guid = Text(p, "guid");
        downloadFolders.TryGetValue(page.Context.Id, out var folder);
        EventSink?.OnDownloadStarted(new BackendDownload
        {
            Page = page,
            Id = guid,
            Url = Text(p, "url"),
            SuggestedFilename = Text(p, "suggestedFilename") ?? "",
            ExpectedPath = folder == null ? null : Path.Combine(folder, guid),
        });
    }

    private void OnDownloadProgress(ProtocolEvent protocolEvent)
    {
        var p = protocolEvent.Params;
        switch (Text(p, "state"))
        {
            case "completed":
                EventSink?.OnDownloadFinished(Text(p, "guid"), true, Text(p, "filePath"));
                break;
            case "canceled":
                EventSink?.OnDownloadFinished(Text(p, "guid"), false, null);
                break;
        }
    }

    private async Task<(ChromiumSession Session, JsonObject StorageId)> StorageIdAsync(BackendPage page, CancellationToken cancellationToken)
    {
        var session = SessionOf(page);
        if (domStorageEnabled.TryAdd(session.SessionId, true))
        {
            await session.SendAsync("DOMStorage.enable", null, null, cancellationToken).ConfigureAwait(false);
        }
        var key = await session.SendAsync("Storage.getStorageKeyForFrame", new { frameId = page.MainFrameId }, null, cancellationToken).ConfigureAwait(false);
        return (session, new JsonObject { ["storageKey"] = key.GetProperty("storageKey").GetString(), ["isLocalStorage"] = true });
    }

    // The web permission names and their protocol permission types follow crBrowser.ts (doGrantPermissions) at v1.65.1.
    private static IReadOnlyList<string> ProtocolPermissions(string name) => name switch
    {
        "geolocation" => new[] { "geolocation" },
        "midi" => new[] { "midi" },
        "notifications" => new[] { "notifications" },
        "camera" => new[] { "videoCapture" },
        "microphone" => new[] { "audioCapture" },
        "background-sync" => new[] { "backgroundSync" },
        "ambient-light-sensor" or "accelerometer" or "gyroscope" or "magnetometer" => new[] { "sensors" },
        "clipboard-read" => new[] { "clipboardReadWrite" },
        "clipboard-write" => new[] { "clipboardSanitizedWrite" },
        "payment-handler" => new[] { "paymentHandler" },
        "midi-sysex" => new[] { "midiSysex" },
        "storage-access" => new[] { "storageAccess" },
        "local-fonts" => new[] { "localFonts" },
        "local-network-access" => new[] { "localNetworkAccess", "localNetwork", "loopbackNetwork" },
        "screen-wake-lock" => new[] { "wakeLockScreen" },
        "persistent-storage" => new[] { "durableStorage" },
        _ => throw new PlayTestException("Unknown permission: " + name),
    };
}
