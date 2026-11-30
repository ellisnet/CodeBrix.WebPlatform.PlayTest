using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using CodeBrix.WebPlatform.PlayTest.Protocols;

namespace CodeBrix.WebPlatform.PlayTest.Engine;

// The cookie rules (which cookies a URL gets, how a cookie given with a URL is written, which cookies a clear filter
// takes) follow packages/playwright-core/src/server/network.ts (filterCookies, cookieMatchesURL, domainMatches,
// pathMatches, isLocalHostname, rewriteCookies, cookieMatchesClearFilter) and browserContext.ts (clearCookies) of
// microsoft/playwright at v1.65.1, written in C# (Apache-2.0; THIRD-PARTY-NOTICES.txt, entry 2).

/// <summary>The cookie rules of <see cref="IBrowserContext"/>: reading for URLs, writing, and the clear filter.</summary>
internal static class CookieRules
{
    /// <summary>The latest expiry a cookie may have (the year 2038 limit browsers use, in seconds).</summary>
    private const double MaxExpires = 253402300799;

    /// <summary>The cookies a request to any of the URLs would carry (every cookie when no URL is given).</summary>
    /// <param name="cookies">The context's cookies.</param>
    /// <param name="urls">The URLs.</param>
    /// <returns>The matching cookies.</returns>
    public static IReadOnlyList<BackendCookie> ForUrls(IReadOnlyList<BackendCookie> cookies, IReadOnlyList<string> urls)
    {
        if (urls == null || urls.Count == 0)
        {
            return cookies;
        }
        var parsed = urls.Select(u => Uri.TryCreate(u, UriKind.Absolute, out var uri) ? uri : throw new ArgumentException("Not an absolute URL: " + u)).ToList();
        return cookies.Where(c => parsed.Any(u => MatchesUrl(c, u))).ToList();
    }

    /// <summary>A cookie as the familiar result type.</summary>
    /// <param name="cookie">The cookie.</param>
    /// <returns>The result.</returns>
    public static BrowserContextCookiesResult ToResult(BackendCookie cookie) => new BrowserContextCookiesResult
    {
        Name = cookie.Name,
        Value = cookie.Value,
        Domain = cookie.Domain,
        Path = cookie.Path,
        Expires = (float)cookie.Expires,
        HttpOnly = cookie.HttpOnly,
        Secure = cookie.Secure,
        SameSite = cookie.SameSite switch
        {
            "Strict" => SameSiteAttribute.Strict,
            "None" => SameSiteAttribute.None,
            _ => SameSiteAttribute.Lax,
        },
    };

    /// <summary>A cookie to write, checked, with a URL turned into its domain, path and secure flag.</summary>
    /// <param name="cookie">The caller's cookie.</param>
    /// <returns>The cookie to write.</returns>
    /// <exception cref="ArgumentException">The cookie is not well formed.</exception>
    public static BackendCookie ToWrite(Cookie cookie)
    {
        ArgumentNullException.ThrowIfNull(cookie);
        if (string.IsNullOrEmpty(cookie.Url) && (string.IsNullOrEmpty(cookie.Domain) || string.IsNullOrEmpty(cookie.Path)))
        {
            throw new ArgumentException("Cookie should have a url or a domain/path pair");
        }
        if (!string.IsNullOrEmpty(cookie.Url) && !string.IsNullOrEmpty(cookie.Domain))
        {
            throw new ArgumentException("Cookie should have either url or domain");
        }
        if (!string.IsNullOrEmpty(cookie.Url) && !string.IsNullOrEmpty(cookie.Path))
        {
            throw new ArgumentException("Cookie should have either url or path");
        }
        if (cookie.Expires != null && ((cookie.Expires < 0 && cookie.Expires != -1) || cookie.Expires > MaxExpires))
        {
            throw new ArgumentException("Cookie should have a valid expires, only -1 or a positive number for the unix timestamp in seconds is allowed");
        }
        string domain = cookie.Domain;
        string path = cookie.Path;
        bool secure = cookie.Secure ?? false;
        if (!string.IsNullOrEmpty(cookie.Url))
        {
            if (cookie.Url == "about:blank")
            {
                throw new ArgumentException("Blank page can not have cookie \"" + cookie.Name + "\"");
            }
            if (cookie.Url.StartsWith("data:", StringComparison.Ordinal))
            {
                throw new ArgumentException("Data URL page can not have cookie \"" + cookie.Name + "\"");
            }
            if (!Uri.TryCreate(cookie.Url, UriKind.Absolute, out var url))
            {
                throw new ArgumentException("Not an absolute URL: " + cookie.Url);
            }
            domain = url.Host;
            path = url.AbsolutePath.Substring(0, url.AbsolutePath.LastIndexOf('/') + 1);
            secure = url.Scheme == Uri.UriSchemeHttps;
        }
        return new BackendCookie
        {
            Name = cookie.Name ?? "",
            Value = cookie.Value ?? "",
            Domain = domain,
            Path = path,
            Expires = cookie.Expires ?? -1,
            HttpOnly = cookie.HttpOnly ?? false,
            Secure = secure,
            SameSite = cookie.SameSite switch
            {
                SameSiteAttribute.Strict => "Strict",
                SameSiteAttribute.Lax => "Lax",
                SameSiteAttribute.None => "None",
                _ => null,
            },
        };
    }

    /// <summary>True when the clear filter takes the cookie (every set part must match).</summary>
    /// <param name="cookie">The cookie.</param>
    /// <param name="options">The filter.</param>
    /// <returns>True when it matches.</returns>
    public static bool MatchesClearFilter(BackendCookie cookie, BrowserContextClearCookiesOptions options)
        => Matches(cookie.Name, options.NameRegex, options.NameString ?? options.Name)
           && Matches(cookie.Domain, options.DomainRegex, options.DomainString ?? options.Domain)
           && Matches(cookie.Path, options.PathRegex, options.PathString ?? options.Path);

    /// <summary>True when the clear options name any filter at all.</summary>
    /// <param name="options">The options, or null.</param>
    /// <returns>True with a filter.</returns>
    public static bool HasClearFilter(BrowserContextClearCookiesOptions options)
        => options != null && (options.Name != null || options.NameString != null || options.NameRegex != null
                               || options.Domain != null || options.DomainString != null || options.DomainRegex != null
                               || options.Path != null || options.PathString != null || options.PathRegex != null);

    /// <summary>The same cookie, expired (writing it removes it).</summary>
    /// <param name="cookie">The cookie.</param>
    /// <returns>The expired copy.</returns>
    public static BackendCookie Expired(BackendCookie cookie) => new BackendCookie
    {
        Name = cookie.Name,
        Value = cookie.Value,
        Domain = cookie.Domain,
        Path = cookie.Path,
        Expires = 0,
        HttpOnly = cookie.HttpOnly,
        Secure = cookie.Secure,
        SameSite = cookie.SameSite,
    };

    private static bool Matches(string value, Regex regex, string text)
    {
        if (regex != null)
        {
            return regex.IsMatch(value ?? "");
        }
        return text == null || string.Equals(value, text, StringComparison.Ordinal);
    }

    private static bool MatchesUrl(BackendCookie cookie, Uri url)
    {
        if (!DomainMatches(url.Host, cookie.Domain))
        {
            return false;
        }
        if (!PathMatches(url.AbsolutePath, cookie.Path))
        {
            return false;
        }
        return !cookie.Secure || url.Scheme == Uri.UriSchemeHttps || IsLocalHostname(url.Host);
    }

    // A cookie domain without a leading dot is host-only: the host must be the same. Others domain-match.
    private static bool DomainMatches(string hostname, string cookieDomain)
    {
        if (string.Equals(hostname, cookieDomain, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }
        if (cookieDomain == null || !cookieDomain.StartsWith('.'))
        {
            return false;
        }
        return ("." + hostname).EndsWith(cookieDomain, StringComparison.OrdinalIgnoreCase);
    }

    private static bool PathMatches(string requestPath, string cookiePath)
    {
        if (string.Equals(requestPath, cookiePath, StringComparison.Ordinal))
        {
            return true;
        }
        if (cookiePath == null || !requestPath.StartsWith(cookiePath, StringComparison.Ordinal))
        {
            return false;
        }
        return cookiePath.EndsWith('/') || requestPath[cookiePath.Length] == '/';
    }

    private static bool IsLocalHostname(string hostname)
        => hostname == "localhost" || hostname.EndsWith(".localhost", StringComparison.Ordinal) || hostname == "[::1]"
           || Regex.IsMatch(hostname, "^127\\.\\d+\\.\\d+\\.\\d+$", RegexOptions.CultureInvariant);
}
