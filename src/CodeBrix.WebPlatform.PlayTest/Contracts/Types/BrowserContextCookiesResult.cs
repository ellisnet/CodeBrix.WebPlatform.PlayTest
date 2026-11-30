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
/// One cookie of a browser context, as returned by <see cref="IBrowserContext.CookiesAsync()"/>.
/// </summary>
public partial class BrowserContextCookiesResult
{
    /// <summary>The cookie's name.</summary>
    public string Name { get; set; }

    /// <summary>The cookie's value.</summary>
    public string Value { get; set; }

    /// <summary>The domain the cookie belongs to. A leading dot means it also applies to subdomains.</summary>
    public string Domain { get; set; }

    /// <summary>The URL path the cookie is limited to.</summary>
    public string Path { get; set; }

    /// <summary>When the cookie expires, in seconds since 1970-01-01 UTC; -1 for a session cookie.</summary>
    public float Expires { get; set; }

    /// <summary>Whether the cookie is hidden from page script (<c>document.cookie</c>).</summary>
    public bool HttpOnly { get; set; }

    /// <summary>Whether the cookie is sent over secure connections only.</summary>
    public bool Secure { get; set; }

    /// <summary>The cookie's same-site rule.</summary>
    public SameSiteAttribute SameSite { get; set; }

    /// <summary>For a partitioned third-party cookie, the top-level site it is partitioned under; null otherwise.</summary>
    public string PartitionKey { get; set; }
}
