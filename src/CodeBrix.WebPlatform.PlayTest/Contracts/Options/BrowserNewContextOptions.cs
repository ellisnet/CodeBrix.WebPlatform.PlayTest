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
// serialization attributes removed, options outside the supported scope removed, documentation
// written.

using System.Collections.Generic;

namespace CodeBrix.WebPlatform.PlayTest; //was previously: Microsoft.Playwright;

/// <summary>
/// The optional settings for <see cref="IBrowser.NewContextAsync"/>. Every setting is optional: one left unset keeps its default.
/// </summary>
public class BrowserNewContextOptions
{
    /// <summary>Creates a set of options with every option unset, so each keeps its default.</summary>
    public BrowserNewContextOptions() { }

    /// <summary>Creates a copy of another set of options.</summary>
    /// <param name="clone">The options to copy. When it is null, every option is left unset.</param>
    public BrowserNewContextOptions(BrowserNewContextOptions clone)
    {
        if (clone == null)
        {
            return;
        }

        AcceptDownloads = clone.AcceptDownloads;
        BaseURL = clone.BaseURL;
        ColorScheme = clone.ColorScheme;
        ExtraHTTPHeaders = clone.ExtraHTTPHeaders;
        HasTouch = clone.HasTouch;
        Locale = clone.Locale;
        Offline = clone.Offline;
        Permissions = clone.Permissions;
        StorageState = clone.StorageState;
        StorageStatePath = clone.StorageStatePath;
        StrictSelectors = clone.StrictSelectors;
        TimezoneId = clone.TimezoneId;
        ViewportSize = clone.ViewportSize;
    }

    /// <summary>
    /// Whether downloads started by pages in this context are accepted. Defaults to true: each download is
    /// kept in a temporary folder that is deleted when the context closes. When false, downloads are refused.
    /// </summary>
    public bool? AcceptDownloads { get; set; }

    /// <summary>
    /// A base address for relative URLs in this context. When set, a relative URL passed to navigation,
    /// routing and request or response waits (for example <see cref="IPage.GotoAsync"/>) is resolved
    /// against it the way a browser resolves a link: with <c>http://localhost:5000/app/</c>,
    /// <c>"items"</c> becomes <c>http://localhost:5000/app/items</c>, and <c>"/items"</c> becomes
    /// <c>http://localhost:5000/items</c>. Unset by default.
    /// </summary>
    public string BaseURL { get; set; }

    /// <summary>
    /// The colour scheme the pages of this context see through the <c>prefers-color-scheme</c> media
    /// feature. When unset, the run's theme preference decides (light unless the run asks for dark).
    /// </summary>
    public ColorScheme? ColorScheme { get; set; }

    /// <summary>
    /// Extra HTTP headers sent with every request made by the pages of this context. None by default.
    /// </summary>
    public IEnumerable<KeyValuePair<string, string>> ExtraHTTPHeaders { get; set; }

    /// <summary>
    /// When true, the pages of this context accept touch input: <c>TapAsync</c> and <c>Touchscreen.TapAsync</c>
    /// work only in such a context. Chrome and Edge also report a touch screen to the page (touch events
    /// and <c>navigator.maxTouchPoints</c>); Firefox delivers the taps as touch events but cannot make the
    /// page's touch-screen detection report one. Defaults to false.
    /// </summary>
    public bool? HasTouch { get; set; }

    /// <summary>
    /// The locale the pages of this context use, for example <c>en-GB</c> or <c>de-DE</c>. It sets
    /// <c>navigator.language</c>, the <c>Accept-Language</c> request header and the number and date
    /// formats. When unset, the browser's own locale is used.
    /// </summary>
    public string Locale { get; set; }

    /// <summary>
    /// When true, the pages of this context behave as if the network were down: requests fail and
    /// <c>navigator.onLine</c> is false. Defaults to false.
    /// </summary>
    public bool? Offline { get; set; }

    /// <summary>
    /// Permissions granted to every page of this context from the start, for example
    /// <c>"notifications"</c>; see <see cref="IBrowserContext.GrantPermissionsAsync"/> for the names. None by
    /// default.
    /// </summary>
    public IEnumerable<string> Permissions { get; set; }

    /// <summary>
    /// Saved sign-in state to start the context with: the JSON text returned by
    /// <see cref="IBrowserContext.StorageStateAsync"/>, holding cookies and each origin's localStorage. Use
    /// it to start a test already signed in. Set only one of <c>StorageState</c> and
    /// <c>StorageStatePath</c>.
    /// </summary>
    public string StorageState { get; set; }

    /// <summary>
    /// The path of a file holding saved sign-in state, as written by
    /// <see cref="IBrowserContext.StorageStateAsync"/>, to start the context with. Set only one of
    /// <c>StorageState</c> and <c>StorageStatePath</c>.
    /// </summary>
    public string StorageStatePath { get; set; }

    /// <summary>
    /// When true, every page-level method that takes a selector (for example
    /// <see cref="IPage.ClickAsync"/>) fails with a <see cref="PlayTestException"/> if the selector matches
    /// more than one element. Defaults to false, which makes those methods use the first matching element
    /// unless their own <c>Strict</c> option is set. Locators are always strict, whatever this says.
    /// </summary>
    public bool? StrictSelectors { get; set; }

    /// <summary>
    /// The time zone the pages of this context use, as an IANA name such as <c>Europe/Berlin</c> or
    /// <c>America/Los_Angeles</c>. When unset, the machine's time zone is used.
    /// </summary>
    public string TimezoneId { get; set; }

    /// <summary>
    /// The size of the visible page area for every page of this context, in CSS pixels. When unset, the
    /// library's fixed viewport is used: 1920x1080 for a landscape run or 1080x1920 for a portrait run, at a
    /// device scale factor of 1.
    /// </summary>
    public ViewportSize ViewportSize { get; set; }
}
