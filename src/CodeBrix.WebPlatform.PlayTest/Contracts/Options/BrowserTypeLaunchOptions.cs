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

using System;

namespace CodeBrix.WebPlatform.PlayTest; //was previously: Microsoft.Playwright;

/// <summary>
/// The optional settings for <see cref="IBrowserType.LaunchAsync"/>. Every setting is optional: one left unset keeps its default.
/// </summary>
public class BrowserTypeLaunchOptions
{
    /// <summary>Creates a set of options with every option unset, so each keeps its default.</summary>
    public BrowserTypeLaunchOptions() { }

    /// <summary>Creates a copy of another set of options.</summary>
    /// <param name="clone">The options to copy. When it is null, every option is left unset.</param>
    public BrowserTypeLaunchOptions(BrowserTypeLaunchOptions clone)
    {
        if (clone == null)
        {
            return;
        }

        Channel = clone.Channel;
        ExecutablePath = clone.ExecutablePath;
        Headless = clone.Headless;
        SlowMo = clone.SlowMo;
        Timeout = clone.Timeout;
    }

    /// <summary>
    /// Which installed Chromium-family browser to launch: <c>"chrome"</c> for Google Chrome (the default)
    /// or <c>"msedge"</c> for Microsoft Edge. The browser must already be installed; nothing is downloaded.
    /// Not used for Firefox, which is launched through <see cref="IPlayTest.Firefox"/>.
    /// </summary>
    public string Channel { get; set; }

    /// <summary>
    /// The full path of the browser program to launch, instead of the installed browser that discovery
    /// would find. A relative path is resolved against the current working directory.
    /// </summary>
    public string ExecutablePath { get; set; }

    /// <summary>
    /// Whether the browser runs without a visible window. When unset, the run's preference decides:
    /// headless unless the run asks for a headed browser. When set, this value wins over the run's
    /// preference.
    /// </summary>
    public bool? Headless { get; set; }

    /// <summary>
    /// A pause, in milliseconds, added before every operation the library sends to the browser, so a person
    /// watching a headed run can follow it. When unset, the run's preference decides: 250 ms for a headed
    /// browser and 0 for a headless one.
    /// </summary>
    public float? SlowMo { get; set; }

    /// <summary>
    /// Maximum time to wait for the browser to start and accept the connection, in milliseconds. Defaults
    /// to 180000 (3 minutes). 0 means no limit. When the time runs out, the launch throws
    /// <see cref="System.TimeoutException"/>.
    /// </summary>
    public float? Timeout { get; set; }
}
