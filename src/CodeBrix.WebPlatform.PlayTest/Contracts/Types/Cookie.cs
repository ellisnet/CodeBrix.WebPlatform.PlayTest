/*
 * MIT License
 *
 * Copyright (c) Microsoft Corporation.
 *
 * Permission is hereby granted, free of charge, to any person obtaining a copy
 * of this software and associated documentation files (the "Software"), to deal
 * in the Software without restriction, including without limitation the rights
 * to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
 * copies of the Software, and to permit persons to whom the Software is
 * furnished to do so, subject to the following conditions:
 *
 * The above copyright notice and this permission notice shall be included in all
 * copies or substantial portions of the Software.
 *
 * THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
 * IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
 * FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
 * AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
 * LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
 * OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
 * SOFTWARE.
 */

// Adapted for CodeBrix.WebPlatform.PlayTest: namespace changed, nullable annotations and
// serialization attributes removed, documentation rewritten.

namespace CodeBrix.WebPlatform.PlayTest; //was previously: Microsoft.Playwright;

/// <summary>
/// A cookie to add to a browser context with <see cref="IBrowserContext.AddCookiesAsync"/>.
/// Give either <see cref="Url"/>, or both <see cref="Domain"/> and <see cref="Path"/>.
/// </summary>
public partial class Cookie
{
    /// <summary>The cookie's name. Required.</summary>
    public string Name { get; set; }

    /// <summary>The cookie's value. Required.</summary>
    public string Value { get; set; }

    /// <summary>A URL that sets the cookie's domain, path and secure flag in one go. Use it instead of <see cref="Domain"/> and <see cref="Path"/>.</summary>
    public string Url { get; set; }

    /// <summary>The domain the cookie belongs to, used together with <see cref="Path"/>. Start it with a dot (".example.com") to include subdomains.</summary>
    public string Domain { get; set; }

    /// <summary>The URL path the cookie is limited to, used together with <see cref="Domain"/>.</summary>
    public string Path { get; set; }

    /// <summary>When the cookie expires, in seconds since 1970-01-01 UTC. Leave unset for a session cookie.</summary>
    public float? Expires { get; set; }

    /// <summary>Whether the cookie is hidden from page script. Defaults to false.</summary>
    public bool? HttpOnly { get; set; }

    /// <summary>Whether the cookie is sent over secure connections only. Defaults to false.</summary>
    public bool? Secure { get; set; }

    /// <summary>The cookie's same-site rule. Leave unset for the browser's default.</summary>
    public SameSiteAttribute? SameSite { get; set; }

    /// <summary>For a partitioned third-party cookie, the top-level site to partition it under. Leave unset for an ordinary cookie.</summary>
    public string PartitionKey { get; set; }
}
