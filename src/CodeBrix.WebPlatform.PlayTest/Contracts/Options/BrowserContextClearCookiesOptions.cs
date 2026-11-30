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
// serialization attributes removed, documentation written.

using System.Text.RegularExpressions;

namespace CodeBrix.WebPlatform.PlayTest; //was previously: Microsoft.Playwright;

/// <summary>
/// The optional settings for <see cref="IBrowserContext.ClearCookiesAsync"/>. Every setting is optional: one left unset keeps its default.
/// </summary>
public class BrowserContextClearCookiesOptions
{
    /// <summary>Creates a set of options with every option unset, so each keeps its default.</summary>
    public BrowserContextClearCookiesOptions() { }

    /// <summary>Creates a copy of another set of options.</summary>
    /// <param name="clone">The options to copy. When it is null, every option is left unset.</param>
    public BrowserContextClearCookiesOptions(BrowserContextClearCookiesOptions clone)
    {
        if (clone == null)
        {
            return;
        }

        Domain = clone.Domain;
        DomainRegex = clone.DomainRegex;
        DomainString = clone.DomainString;
        Name = clone.Name;
        NameRegex = clone.NameRegex;
        NameString = clone.NameString;
        Path = clone.Path;
        PathRegex = clone.PathRegex;
        PathString = clone.PathString;
    }

    /// <summary>
    /// When set, only cookies for this exact domain are removed. Set only one of <c>Domain</c>,
    /// <c>DomainString</c> and <c>DomainRegex</c>.
    /// </summary>
    public string Domain { get; set; }

    /// <summary>
    /// When set, only cookies whose domain matches this regular expression are removed. Set only one of
    /// <c>Domain</c>, <c>DomainString</c> and <c>DomainRegex</c>.
    /// </summary>
    public Regex DomainRegex { get; set; }

    /// <summary>
    /// The text form of the domain filter: the same as <c>Domain</c>. Set only one of <c>Domain</c>,
    /// <c>DomainString</c> and <c>DomainRegex</c>.
    /// </summary>
    public string DomainString { get; set; }

    /// <summary>
    /// When set, only cookies with this exact name are removed. Set only one of <c>Name</c>,
    /// <c>NameString</c> and <c>NameRegex</c>.
    /// </summary>
    public string Name { get; set; }

    /// <summary>
    /// When set, only cookies whose name matches this regular expression are removed. Set only one of
    /// <c>Name</c>, <c>NameString</c> and <c>NameRegex</c>.
    /// </summary>
    public Regex NameRegex { get; set; }

    /// <summary>
    /// The text form of the cookie name filter: the same as <c>Name</c>. Set only one of <c>Name</c>,
    /// <c>NameString</c> and <c>NameRegex</c>.
    /// </summary>
    public string NameString { get; set; }

    /// <summary>
    /// When set, only cookies with this exact path are removed. Set only one of <c>Path</c>,
    /// <c>PathString</c> and <c>PathRegex</c>.
    /// </summary>
    public string Path { get; set; }

    /// <summary>
    /// When set, only cookies whose path matches this regular expression are removed. Set only one of
    /// <c>Path</c>, <c>PathString</c> and <c>PathRegex</c>.
    /// </summary>
    public Regex PathRegex { get; set; }

    /// <summary>
    /// The text form of the cookie path filter: the same as <c>Path</c>. Set only one of <c>Path</c>,
    /// <c>PathString</c> and <c>PathRegex</c>.
    /// </summary>
    public string PathString { get; set; }
}
