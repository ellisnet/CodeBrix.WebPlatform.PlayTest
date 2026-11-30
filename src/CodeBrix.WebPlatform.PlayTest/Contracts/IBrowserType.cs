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

// Adapted for CodeBrix.WebPlatform.PlayTest: namespace changed, nullable annotations removed,
// members outside the supported scope removed, documentation rewritten.

using System.Threading.Tasks;

namespace CodeBrix.WebPlatform.PlayTest; //was previously: Microsoft.Playwright;

/// <summary>
/// A kind of browser that can be launched: <see cref="IPlayTest.Chromium"/> (Google Chrome or Microsoft
/// Edge) or <see cref="IPlayTest.Firefox"/>. The browser must be installed on the host; nothing is
/// downloaded.
/// </summary>
public partial interface IBrowserType
{
    /// <summary>
    /// The path of the installed browser program this type launches by default, as found on the host.
    /// </summary>
    string ExecutablePath { get; }

    /// <summary>
    /// <para>
    /// Starts the installed browser with a fresh temporary profile and connects to it.
    /// </para>
    /// <para>
    /// For Chromium the <c>Channel</c> option chooses the browser: <c>"chrome"</c> (Google Chrome, the
    /// default) or <c>"msedge"</c> (Microsoft Edge). <c>ExecutablePath</c> overrides the discovery of the
    /// program. The launch fails with a <see cref="PlayTestException"/> that names the browser when it is not
    /// installed.
    /// </para>
    /// </summary>
    /// <param name="options">Settings for the launch, such as channel, headless mode and SlowMo.</param>
    /// <returns>The running browser.</returns>
    Task<IBrowser> LaunchAsync(BrowserTypeLaunchOptions options = default);

    /// <summary>
    /// The name of this browser type: <c>"chromium"</c> or <c>"firefox"</c> (see <see cref="BrowserType"/>).
    /// </summary>
    string Name { get; }
}
