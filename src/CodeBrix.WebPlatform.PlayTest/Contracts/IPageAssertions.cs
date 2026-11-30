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

using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace CodeBrix.WebPlatform.PlayTest; //was previously: Microsoft.Playwright;

/// <summary>
/// Retrying assertions about a page, obtained with <c>Assertions.Expect(page)</c>. Each assertion checks its condition
/// again and again until it holds or the timeout passes (5000 ms unless changed with
/// <c>Assertions.SetDefaultExpectTimeout</c> or the assertion's <c>Timeout</c> option), then throws a
/// <see cref="PlayTestAssertionException"/>. Use <see cref="IPageAssertions.Not"/> to assert the opposite.
/// </summary>
public partial interface IPageAssertions
{
    /// <summary>
    /// The same assertions with every condition inverted, for example <c>Expect(page).Not.ToHaveURLAsync(...)</c>. The
    /// inverted assertion also retries until it holds.
    /// </summary>
    public IPageAssertions Not { get; }

    /// <summary>
    /// Asserts that the page's title equals <paramref name="titleOrRegExp"/>, or matches it when it is a regular expression.
    /// </summary>
    /// <param name="titleOrRegExp">The expected title, or a pattern for it.</param>
    /// <param name="options">Optional settings, such as the timeout.</param>
    Task ToHaveTitleAsync(string titleOrRegExp, PageAssertionsToHaveTitleOptions options = default);

    /// <summary>
    /// Asserts that the page's title equals <paramref name="titleOrRegExp"/>, or matches it when it is a regular expression.
    /// </summary>
    /// <param name="titleOrRegExp">The expected title, or a pattern for it.</param>
    /// <param name="options">Optional settings, such as the timeout.</param>
    Task ToHaveTitleAsync(Regex titleOrRegExp, PageAssertionsToHaveTitleOptions options = default);

    /// <summary>
    /// Asserts that the page's current URL equals <paramref name="urlOrRegExp"/>, or matches it when it is a regular
    /// expression. A relative string is resolved against the context's base URL.
    /// </summary>
    /// <param name="urlOrRegExp">The expected URL, or a pattern for it.</param>
    /// <param name="options">Optional settings: ignore case, timeout.</param>
    Task ToHaveURLAsync(string urlOrRegExp, PageAssertionsToHaveURLOptions options = default);

    /// <summary>
    /// Asserts that the page's current URL equals <paramref name="urlOrRegExp"/>, or matches it when it is a regular
    /// expression. A relative string is resolved against the context's base URL.
    /// </summary>
    /// <param name="urlOrRegExp">The expected URL, or a pattern for it.</param>
    /// <param name="options">Optional settings: ignore case, timeout.</param>
    Task ToHaveURLAsync(Regex urlOrRegExp, PageAssertionsToHaveURLOptions options = default);
}
