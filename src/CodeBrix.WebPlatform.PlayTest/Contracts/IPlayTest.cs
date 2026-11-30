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
// members outside the supported scope removed, documentation rewritten,
// renamed from IPlaywright.

namespace CodeBrix.WebPlatform.PlayTest; //was previously: Microsoft.Playwright;

/// <summary>
/// <para>
/// The root object of the library, returned by <c>PlayTest.CreateAsync</c>. From it a test launches the
/// installed browsers: <see cref="IPlayTest.Chromium"/> for Google Chrome and Microsoft Edge, and
/// <see cref="IPlayTest.Firefox"/>.
/// </para>
/// <para>
/// Dispose it at the end of the run; that closes every browser it launched.
/// </para>
/// </summary>
public partial interface IPlayTest
{
    /// <summary>
    /// Launches Chromium-based browsers: Google Chrome (channel <c>"chrome"</c>, the default) or Microsoft
    /// Edge (channel <c>"msedge"</c>).
    /// </summary>
    public IBrowserType Chromium { get; }

    /// <summary>
    /// Launches Mozilla Firefox.
    /// </summary>
    public IBrowserType Firefox { get; }

    /// <summary>
    /// Settings for how locators find elements, such as the attribute that test ids are read from.
    /// </summary>
    public ISelectors Selectors { get; }
}
