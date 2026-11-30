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

using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace CodeBrix.WebPlatform.PlayTest; //was previously: Microsoft.Playwright;

/// <summary>
/// <para>
/// A running browser, launched by <see cref="IBrowserType.LaunchAsync"/> from the browser installed on the
/// host, with a fresh temporary profile. It holds any number of isolated contexts.
/// </para>
/// <para>
/// Close or dispose it when done; the browser process ends and its temporary profile is deleted.
/// </para>
/// </summary>
public partial interface IBrowser
{
    /// <summary>
    /// Raised when a new context is created in this browser.
    /// </summary>
    event EventHandler<IBrowserContext> Context;

    /// <summary>
    /// Raised when the library loses the browser: after <see cref="IBrowser.CloseAsync"/>, or when the browser
    /// process ends or crashes.
    /// </summary>
    event EventHandler<IBrowser> Disconnected;

    /// <summary>
    /// The browser type that launched this browser.
    /// </summary>
    IBrowserType BrowserType { get; }

    /// <summary>
    /// Closes every context and page of this browser, ends the browser process and deletes its temporary
    /// profile. After this the browser cannot be used.
    /// </summary>
    /// <param name="options">Settings for closing, such as the reason reported to operations that are interrupted.</param>
    Task CloseAsync(BrowserCloseOptions options = default);

    /// <summary>
    /// The contexts of this browser that are open now.
    /// </summary>
    IReadOnlyList<IBrowserContext> Contexts { get; }

    /// <summary>
    /// True while the library is connected to the browser.
    /// </summary>
    bool IsConnected { get; }

    /// <summary>
    /// Creates a new isolated context in this browser, with its own cookies, storage and settings.
    /// </summary>
    /// <param name="options">Settings for the context, such as viewport, colour scheme, locale or saved sign-in state.</param>
    /// <returns>The new context.</returns>
    Task<IBrowserContext> NewContextAsync(BrowserNewContextOptions options = default);

    /// <summary>
    /// <para>
    /// Creates a new context with one page in it, as a shortcut for a test that needs a single page. Closing the
    /// page also closes its context.
    /// </para>
    /// <para>
    /// Use <see cref="IBrowser.NewContextAsync"/> and <see cref="IBrowserContext.NewPageAsync"/> when a test needs
    /// several pages that share one session.
    /// </para>
    /// </summary>
    /// <param name="options">Settings for the new context.</param>
    /// <returns>The new page.</returns>
    Task<IPage> NewPageAsync(BrowserNewPageOptions options = default);

    /// <summary>
    /// The browser's version as the browser reports it, for example <c>"158.0.8127.88"</c>.
    /// </summary>
    string Version { get; }
}
