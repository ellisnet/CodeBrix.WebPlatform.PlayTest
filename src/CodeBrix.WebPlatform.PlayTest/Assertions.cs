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

// Adapted for CodeBrix.WebPlatform.PlayTest: namespace changed, nullable annotations removed, the overloads for the
// HTTP-only API client removed, the implementation classes replaced by this library's own, documentation rewritten.

using System;
using CodeBrix.WebPlatform.PlayTest.Engine;

namespace CodeBrix.WebPlatform.PlayTest; //was previously: Microsoft.Playwright;

/// <summary>
/// The retrying assertions: <c>Expect(locator)</c> and <c>Expect(page)</c>. Every assertion checks its condition
/// again and again (the locator is resolved anew each time) until it holds or the time limit runs out, 5 seconds
/// unless changed with <see cref="SetDefaultExpectTimeout"/> or an assertion's own Timeout option; then it throws
/// <see cref="PlayTestAssertionException"/> with what was expected, what was last seen and the call log.
/// </summary>
public static class Assertions
{
    /// <summary>
    /// Sets the time limit of every assertion made from now on (an assertion's own Timeout option still wins).
    /// The default is 5 seconds.
    /// </summary>
    /// <param name="timeout">The limit in milliseconds; 0 means no limit.</param>
    public static void SetDefaultExpectTimeout(float timeout) => Expectation.SetDefaultTimeout(timeout);

    /// <summary>Assertions about the elements a locator finds.</summary>
    /// <param name="locator">The locator.</param>
    /// <returns>The assertions.</returns>
    public static ILocatorAssertions Expect(ILocator locator) => new LocatorAssertionsImpl(Locator(locator), false, null);

    /// <summary>Assertions about a page (its title and address).</summary>
    /// <param name="page">The page.</param>
    /// <returns>The assertions.</returns>
    public static IPageAssertions Expect(IPage page) => new PageAssertionsImpl(Page(page), false, null);

    /// <summary>
    /// Assertions about the elements a locator finds, whose failure message starts with <paramref name="message"/>
    /// (extra context for the test report).
    /// </summary>
    /// <param name="locator">The locator.</param>
    /// <param name="message">The text put before any failure message.</param>
    /// <returns>The assertions.</returns>
    public static ILocatorAssertions Expect(ILocator locator, string message) => new LocatorAssertionsImpl(Locator(locator), false, message);

    /// <summary>Assertions about a page, whose failure message starts with <paramref name="message"/>.</summary>
    /// <param name="page">The page.</param>
    /// <param name="message">The text put before any failure message.</param>
    /// <returns>The assertions.</returns>
    public static IPageAssertions Expect(IPage page, string message) => new PageAssertionsImpl(Page(page), false, message);

    private static LocatorImpl Locator(ILocator locator)
    {
        ArgumentNullException.ThrowIfNull(locator);
        return locator as LocatorImpl ?? throw new ArgumentException("The locator must come from this library.", nameof(locator));
    }

    private static PageImpl Page(IPage page)
    {
        ArgumentNullException.ThrowIfNull(page);
        return page as PageImpl ?? throw new ArgumentException("The page must come from this library.", nameof(page));
    }
}
