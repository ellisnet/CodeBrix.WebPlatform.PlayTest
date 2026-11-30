using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using CodeBrix.WebPlatform.PlayTest.Internal;
using CodeBrix.WebPlatform.PlayTest.Protocols;

namespace CodeBrix.WebPlatform.PlayTest.Engine;

/// <summary>
/// A saved sign-in state: the context's cookies and the localStorage of every origin it visited, as the JSON text
/// <see cref="IBrowserContext.StorageStateAsync"/> returns and <see cref="BrowserNewContextOptions.StorageState"/> takes.
/// The property names are the familiar format's (<c>cookies</c>: name, value, domain, path, expires, httpOnly, secure,
/// sameSite; <c>origins</c>: origin, localStorage of name and value), so a state saved by either library loads in the
/// other; other properties the familiar format may carry (such as indexedDB) are ignored when read.
/// </summary>
internal sealed class StorageState
{
    /// <summary>The cookies.</summary>
    public List<StorageStateCookie> Cookies { get; set; } = new List<StorageStateCookie>();

    /// <summary>The origins with localStorage items.</summary>
    public List<StorageStateOrigin> Origins { get; set; } = new List<StorageStateOrigin>();

    /// <summary>The state as JSON text.</summary>
    /// <returns>The text.</returns>
    public string ToJson() => JsonSerializer.Serialize(this, JsonDefaults.Protocol);

    /// <summary>Reads a saved state.</summary>
    /// <param name="json">The JSON text.</param>
    /// <param name="source">Where it came from, for the message (a file path), or null.</param>
    /// <returns>The state.</returns>
    /// <exception cref="PlayTestException">The text is not a saved state.</exception>
    public static StorageState Parse(string json, string source)
    {
        try
        {
            var state = JsonSerializer.Deserialize<StorageState>(json, JsonDefaults.Protocol) ?? new StorageState();
            state.Cookies ??= new List<StorageStateCookie>();
            state.Origins ??= new List<StorageStateOrigin>();
            foreach (var origin in state.Origins)
            {
                origin.LocalStorage ??= new List<StorageStateItem>();
            }
            return state;
        }
        catch (JsonException ex)
        {
            throw new PlayTestException("The saved storage state " + (source != null ? "in " + source + " " : "") + "is not valid JSON of the storage-state shape: " + ex.Message, ex);
        }
    }

    /// <summary>The cookies to write.</summary>
    /// <returns>The cookies.</returns>
    public IReadOnlyList<BackendCookie> BackendCookies()
        => Cookies.Select(c => new BackendCookie
        {
            Name = c.Name ?? "",
            Value = c.Value ?? "",
            Domain = c.Domain,
            Path = string.IsNullOrEmpty(c.Path) ? "/" : c.Path,
            Expires = c.Expires,
            HttpOnly = c.HttpOnly,
            Secure = c.Secure,
            SameSite = c.SameSite is "Strict" or "Lax" or "None" ? c.SameSite : null,
        }).ToList();

    /// <summary>A cookie of the state.</summary>
    /// <param name="cookie">The cookie as the back end read it.</param>
    /// <returns>The state's cookie.</returns>
    public static StorageStateCookie FromBackend(BackendCookie cookie) => new StorageStateCookie
    {
        Name = cookie.Name,
        Value = cookie.Value,
        Domain = cookie.Domain,
        Path = cookie.Path,
        Expires = cookie.Expires,
        HttpOnly = cookie.HttpOnly,
        Secure = cookie.Secure,
        SameSite = cookie.SameSite ?? "Lax",
    };
}

/// <summary>A cookie of a saved state.</summary>
internal sealed class StorageStateCookie
{
    /// <summary>The name.</summary>
    public string Name { get; set; }

    /// <summary>The value.</summary>
    public string Value { get; set; }

    /// <summary>The domain.</summary>
    public string Domain { get; set; }

    /// <summary>The path.</summary>
    public string Path { get; set; }

    /// <summary>Unix time in seconds, -1 for a session cookie.</summary>
    public double Expires { get; set; } = -1;

    /// <summary>True when the page's script cannot see it.</summary>
    public bool HttpOnly { get; set; }

    /// <summary>True when sent over HTTPS only.</summary>
    public bool Secure { get; set; }

    /// <summary>"Strict", "Lax" or "None".</summary>
    public string SameSite { get; set; }
}

/// <summary>An origin of a saved state.</summary>
internal sealed class StorageStateOrigin
{
    /// <summary>The origin, such as "http://127.0.0.1:41235".</summary>
    public string Origin { get; set; }

    /// <summary>The origin's localStorage items.</summary>
    public List<StorageStateItem> LocalStorage { get; set; } = new List<StorageStateItem>();

    /// <summary>The items as pairs.</summary>
    /// <returns>The pairs.</returns>
    public IReadOnlyList<KeyValuePair<string, string>> Items()
        => LocalStorage.Select(i => new KeyValuePair<string, string>(i.Name ?? "", i.Value ?? "")).ToList();

    /// <summary>The origin normalised ("scheme://host:port", no trailing slash), or null when it is not an http(s) origin.</summary>
    /// <param name="origin">The text.</param>
    /// <returns>The origin, or null.</returns>
    public static string Normalize(string origin)
        => Uri.TryCreate(origin, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
            ? uri.GetLeftPart(UriPartial.Authority)
            : null;
}

/// <summary>A localStorage item of a saved state.</summary>
internal sealed class StorageStateItem
{
    /// <summary>The key.</summary>
    public string Name { get; set; }

    /// <summary>The value.</summary>
    public string Value { get; set; }
}
