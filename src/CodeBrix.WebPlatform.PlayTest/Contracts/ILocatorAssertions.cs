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

using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace CodeBrix.WebPlatform.PlayTest; //was previously: Microsoft.Playwright;

/// <summary>
/// <para>
/// Retrying assertions about the elements a locator finds, obtained with <c>Assertions.Expect(locator)</c>. Each
/// assertion checks its condition again and again until it holds or the timeout passes (5000 ms unless changed with
/// <c>Assertions.SetDefaultExpectTimeout</c> or the assertion's <c>Timeout</c> option), then throws a
/// <see cref="PlayTestAssertionException"/> describing what was expected and what was found.
/// </para>
/// <para>
/// Use <see cref="ILocatorAssertions.Not"/> to assert the opposite of any condition. Like every locator use, the
/// assertions look in the main frame only.
/// </para>
/// </summary>
public partial interface ILocatorAssertions
{
    /// <summary>
    /// The same assertions with every condition inverted, for example <c>Expect(locator).Not.ToBeVisibleAsync()</c>. The
    /// inverted assertion also retries until it holds.
    /// </summary>
    public ILocatorAssertions Not { get; }

    /// <summary>
    /// Asserts that the locator points to an element that is present in the page, visible or not. With
    /// <c>Attached = false</c> it asserts that no such element is present.
    /// </summary>
    /// <param name="options">Optional settings: attached or detached, timeout.</param>
    Task ToBeAttachedAsync(LocatorAssertionsToBeAttachedOptions options = default);

    /// <summary>
    /// Asserts that the locator points to a checked checkbox or radio button. With <c>Checked = false</c> it asserts that
    /// it is unchecked; with <c>Indeterminate = true</c> it asserts the mixed state.
    /// </summary>
    /// <param name="options">Optional settings: expected checked state, indeterminate, timeout.</param>
    Task ToBeCheckedAsync(LocatorAssertionsToBeCheckedOptions options = default);

    /// <summary>
    /// Asserts that the locator points to a disabled element: a form control with the <c>disabled</c> attribute (or in a
    /// disabled fieldset), or an element marked <c>aria-disabled="true"</c>.
    /// </summary>
    /// <param name="options">Optional settings, such as the timeout.</param>
    Task ToBeDisabledAsync(LocatorAssertionsToBeDisabledOptions options = default);

    /// <summary>
    /// Asserts that the locator points to an element that can be typed into: enabled and not read-only. With
    /// <c>Editable = false</c> it asserts the opposite.
    /// </summary>
    /// <param name="options">Optional settings: expected state, timeout.</param>
    Task ToBeEditableAsync(LocatorAssertionsToBeEditableOptions options = default);

    /// <summary>
    /// Asserts that the locator points to an empty input field, or to an element with no text content.
    /// </summary>
    /// <param name="options">Optional settings, such as the timeout.</param>
    Task ToBeEmptyAsync(LocatorAssertionsToBeEmptyOptions options = default);

    /// <summary>
    /// Asserts that the locator points to an enabled element. With <c>Enabled = false</c> it asserts that it is disabled.
    /// </summary>
    /// <param name="options">Optional settings: expected state, timeout.</param>
    Task ToBeEnabledAsync(LocatorAssertionsToBeEnabledOptions options = default);

    /// <summary>
    /// Asserts that the locator points to the element that has the keyboard focus.
    /// </summary>
    /// <param name="options">Optional settings, such as the timeout.</param>
    Task ToBeFocusedAsync(LocatorAssertionsToBeFocusedOptions options = default);

    /// <summary>
    /// Asserts that the locator points to no element, or only to elements that are not visible.
    /// </summary>
    /// <param name="options">Optional settings, such as the timeout.</param>
    Task ToBeHiddenAsync(LocatorAssertionsToBeHiddenOptions options = default);

    /// <summary>
    /// Asserts that the element overlaps the viewport. By default any overlap passes; <c>Ratio</c> sets the share of the
    /// element's area that must be inside the viewport.
    /// </summary>
    /// <param name="options">Optional settings: minimum ratio, timeout.</param>
    Task ToBeInViewportAsync(LocatorAssertionsToBeInViewportOptions options = default);

    /// <summary>
    /// Asserts that the locator points to a visible element: one with a non-empty box that is not hidden by
    /// <c>visibility: hidden</c>. With <c>Visible = false</c> it asserts that it is hidden.
    /// </summary>
    /// <param name="options">Optional settings: expected visibility, timeout.</param>
    Task ToBeVisibleAsync(LocatorAssertionsToBeVisibleOptions options = default);

    /// <summary>
    /// Asserts that the element has every CSS class named in <paramref name="expected"/> (space-separated, any order),
    /// among any others it has. The list form compares element by element, in order: the locator must match as many
    /// elements as the list has entries.
    /// </summary>
    /// <param name="expected">The class names the element must have, or one such string per element.</param>
    /// <param name="options">Optional settings, such as the timeout.</param>
    Task ToContainClassAsync(string expected, LocatorAssertionsToContainClassOptions options = default);

    /// <summary>
    /// Asserts that the element has every CSS class named in <paramref name="expected"/> (space-separated, any order),
    /// among any others it has. The list form compares element by element, in order: the locator must match as many
    /// elements as the list has entries.
    /// </summary>
    /// <param name="expected">The class names the element must have, or one such string per element.</param>
    /// <param name="options">Optional settings, such as the timeout.</param>
    Task ToContainClassAsync(IEnumerable<string> expected, LocatorAssertionsToContainClassOptions options = default);

    /// <summary>
    /// Asserts that the element's text contains <paramref name="expected"/>, after whitespace is collapsed; a regular
    /// expression may match any part. The list form compares element by element, in order, each entry against the
    /// matching element.
    /// </summary>
    /// <param name="expected">The text or pattern to find, or one per element.</param>
    /// <param name="options">Optional settings: ignore case, use rendered text, timeout.</param>
    Task ToContainTextAsync(string expected, LocatorAssertionsToContainTextOptions options = default);

    /// <summary>
    /// Asserts that the element's text contains <paramref name="expected"/>, after whitespace is collapsed; a regular
    /// expression may match any part. The list form compares element by element, in order, each entry against the
    /// matching element.
    /// </summary>
    /// <param name="expected">The text or pattern to find, or one per element.</param>
    /// <param name="options">Optional settings: ignore case, use rendered text, timeout.</param>
    Task ToContainTextAsync(Regex expected, LocatorAssertionsToContainTextOptions options = default);

    /// <summary>
    /// Asserts that the element's text contains <paramref name="expected"/>, after whitespace is collapsed; a regular
    /// expression may match any part. The list form compares element by element, in order, each entry against the
    /// matching element.
    /// </summary>
    /// <param name="expected">The text or pattern to find, or one per element.</param>
    /// <param name="options">Optional settings: ignore case, use rendered text, timeout.</param>
    Task ToContainTextAsync(IEnumerable<string> expected, LocatorAssertionsToContainTextOptions options = default);

    /// <summary>
    /// Asserts that the element's text contains <paramref name="expected"/>, after whitespace is collapsed; a regular
    /// expression may match any part. The list form compares element by element, in order, each entry against the
    /// matching element.
    /// </summary>
    /// <param name="expected">The text or pattern to find, or one per element.</param>
    /// <param name="options">Optional settings: ignore case, use rendered text, timeout.</param>
    Task ToContainTextAsync(IEnumerable<Regex> expected, LocatorAssertionsToContainTextOptions options = default);

    /// <summary>
    /// Asserts that the element's accessible description, as the browser computes it, matches <paramref name="description"/>.
    /// </summary>
    /// <param name="description">The expected description, or a pattern for it.</param>
    /// <param name="options">Optional settings: ignore case, timeout.</param>
    Task ToHaveAccessibleDescriptionAsync(string description, LocatorAssertionsToHaveAccessibleDescriptionOptions options = default);

    /// <summary>
    /// Asserts that the element's accessible description, as the browser computes it, matches <paramref name="description"/>.
    /// </summary>
    /// <param name="description">The expected description, or a pattern for it.</param>
    /// <param name="options">Optional settings: ignore case, timeout.</param>
    Task ToHaveAccessibleDescriptionAsync(Regex description, LocatorAssertionsToHaveAccessibleDescriptionOptions options = default);

    /// <summary>
    /// Asserts that the element's accessible error message (the text of the element named by its
    /// <c>aria-errormessage</c>) matches <paramref name="errorMessage"/>.
    /// </summary>
    /// <param name="errorMessage">The expected error message, or a pattern for it.</param>
    /// <param name="options">Optional settings: ignore case, timeout.</param>
    Task ToHaveAccessibleErrorMessageAsync(string errorMessage, LocatorAssertionsToHaveAccessibleErrorMessageOptions options = default);

    /// <summary>
    /// Asserts that the element's accessible error message (the text of the element named by its
    /// <c>aria-errormessage</c>) matches <paramref name="errorMessage"/>.
    /// </summary>
    /// <param name="errorMessage">The expected error message, or a pattern for it.</param>
    /// <param name="options">Optional settings: ignore case, timeout.</param>
    Task ToHaveAccessibleErrorMessageAsync(Regex errorMessage, LocatorAssertionsToHaveAccessibleErrorMessageOptions options = default);

    /// <summary>
    /// Asserts that the element's accessible name, as the browser computes it, matches <paramref name="name"/>.
    /// </summary>
    /// <param name="name">The expected name, or a pattern for it.</param>
    /// <param name="options">Optional settings: ignore case, timeout.</param>
    Task ToHaveAccessibleNameAsync(string name, LocatorAssertionsToHaveAccessibleNameOptions options = default);

    /// <summary>
    /// Asserts that the element's accessible name, as the browser computes it, matches <paramref name="name"/>.
    /// </summary>
    /// <param name="name">The expected name, or a pattern for it.</param>
    /// <param name="options">Optional settings: ignore case, timeout.</param>
    Task ToHaveAccessibleNameAsync(Regex name, LocatorAssertionsToHaveAccessibleNameOptions options = default);

    /// <summary>
    /// Asserts that the element has the attribute <paramref name="name"/> with a value matching <paramref name="value"/>.
    /// </summary>
    /// <param name="name">The attribute name.</param>
    /// <param name="value">The expected value, or a pattern for it.</param>
    /// <param name="options">Optional settings: ignore case, timeout.</param>
    Task ToHaveAttributeAsync(string name, string value, LocatorAssertionsToHaveAttributeOptions options = default);

    /// <summary>
    /// Asserts that the element has the attribute <paramref name="name"/> with a value matching <paramref name="value"/>.
    /// </summary>
    /// <param name="name">The attribute name.</param>
    /// <param name="value">The expected value, or a pattern for it.</param>
    /// <param name="options">Optional settings: ignore case, timeout.</param>
    Task ToHaveAttributeAsync(string name, Regex value, LocatorAssertionsToHaveAttributeOptions options = default);

    /// <summary>
    /// Asserts that the element's whole <c>class</c> attribute equals <paramref name="expected"/>, or matches it when it is a
    /// regular expression; use <c>ToContainClassAsync</c> to check single classes. The list form compares element by
    /// element, in order.
    /// </summary>
    /// <param name="expected">The expected class attribute or pattern, or one per element.</param>
    /// <param name="options">Optional settings, such as the timeout.</param>
    Task ToHaveClassAsync(string expected, LocatorAssertionsToHaveClassOptions options = default);

    /// <summary>
    /// Asserts that the element's whole <c>class</c> attribute equals <paramref name="expected"/>, or matches it when it is a
    /// regular expression; use <c>ToContainClassAsync</c> to check single classes. The list form compares element by
    /// element, in order.
    /// </summary>
    /// <param name="expected">The expected class attribute or pattern, or one per element.</param>
    /// <param name="options">Optional settings, such as the timeout.</param>
    Task ToHaveClassAsync(Regex expected, LocatorAssertionsToHaveClassOptions options = default);

    /// <summary>
    /// Asserts that the element's whole <c>class</c> attribute equals <paramref name="expected"/>, or matches it when it is a
    /// regular expression; use <c>ToContainClassAsync</c> to check single classes. The list form compares element by
    /// element, in order.
    /// </summary>
    /// <param name="expected">The expected class attribute or pattern, or one per element.</param>
    /// <param name="options">Optional settings, such as the timeout.</param>
    Task ToHaveClassAsync(IEnumerable<string> expected, LocatorAssertionsToHaveClassOptions options = default);

    /// <summary>
    /// Asserts that the element's whole <c>class</c> attribute equals <paramref name="expected"/>, or matches it when it is a
    /// regular expression; use <c>ToContainClassAsync</c> to check single classes. The list form compares element by
    /// element, in order.
    /// </summary>
    /// <param name="expected">The expected class attribute or pattern, or one per element.</param>
    /// <param name="options">Optional settings, such as the timeout.</param>
    Task ToHaveClassAsync(IEnumerable<Regex> expected, LocatorAssertionsToHaveClassOptions options = default);

    /// <summary>
    /// Asserts that the locator matches exactly <paramref name="count"/> elements.
    /// </summary>
    /// <param name="count">The expected number of elements.</param>
    /// <param name="options">Optional settings, such as the timeout.</param>
    Task ToHaveCountAsync(int count, LocatorAssertionsToHaveCountOptions options = default);

    /// <summary>
    /// Asserts that the computed value of the CSS property <paramref name="name"/> on the element matches
    /// <paramref name="value"/>, for example <c>display</c> equal to <c>flex</c>.
    /// </summary>
    /// <param name="name">The CSS property name.</param>
    /// <param name="value">The expected computed value, or a pattern for it.</param>
    /// <param name="options">Optional settings: a pseudo-element, timeout.</param>
    Task ToHaveCSSAsync(string name, string value, LocatorAssertionsToHaveCSSOptions options = default);

    /// <summary>
    /// Asserts that the computed value of the CSS property <paramref name="name"/> on the element matches
    /// <paramref name="value"/>, for example <c>display</c> equal to <c>flex</c>.
    /// </summary>
    /// <param name="name">The CSS property name.</param>
    /// <param name="value">The expected computed value, or a pattern for it.</param>
    /// <param name="options">Optional settings: a pseudo-element, timeout.</param>
    Task ToHaveCSSAsync(string name, Regex value, LocatorAssertionsToHaveCSSOptions options = default);

    /// <summary>
    /// Asserts that the element's <c>id</c> attribute matches <paramref name="id"/>.
    /// </summary>
    /// <param name="id">The expected id, or a pattern for it.</param>
    /// <param name="options">Optional settings, such as the timeout.</param>
    Task ToHaveIdAsync(string id, LocatorAssertionsToHaveIdOptions options = default);

    /// <summary>
    /// Asserts that the element's <c>id</c> attribute matches <paramref name="id"/>.
    /// </summary>
    /// <param name="id">The expected id, or a pattern for it.</param>
    /// <param name="options">Optional settings, such as the timeout.</param>
    Task ToHaveIdAsync(Regex id, LocatorAssertionsToHaveIdOptions options = default);

    /// <summary>
    /// Asserts that the JavaScript property <paramref name="name"/> of the element equals <paramref name="value"/>. The value
    /// may be a primitive or a plain object; both sides are compared as JSON.
    /// </summary>
    /// <param name="name">The property name.</param>
    /// <param name="value">The expected value.</param>
    /// <param name="options">Optional settings, such as the timeout.</param>
    Task ToHaveJSPropertyAsync(string name, object value, LocatorAssertionsToHaveJSPropertyOptions options = default);

    /// <summary>
    /// Asserts that the element has the accessibility role <paramref name="role"/>, as the browser computes it.
    /// </summary>
    /// <param name="role">The expected role.</param>
    /// <param name="options">Optional settings, such as the timeout.</param>
    Task ToHaveRoleAsync(AriaRole role, LocatorAssertionsToHaveRoleOptions options = default);

    /// <summary>
    /// Asserts that the element's whole text equals <paramref name="expected"/> after whitespace is collapsed, or matches it
    /// when it is a regular expression. The list form compares element by element, in order: the locator must match as many
    /// elements as the list has entries.
    /// </summary>
    /// <param name="expected">The expected text or pattern, or one per element.</param>
    /// <param name="options">Optional settings: ignore case, use rendered text, timeout.</param>
    Task ToHaveTextAsync(string expected, LocatorAssertionsToHaveTextOptions options = default);

    /// <summary>
    /// Asserts that the element's whole text equals <paramref name="expected"/> after whitespace is collapsed, or matches it
    /// when it is a regular expression. The list form compares element by element, in order: the locator must match as many
    /// elements as the list has entries.
    /// </summary>
    /// <param name="expected">The expected text or pattern, or one per element.</param>
    /// <param name="options">Optional settings: ignore case, use rendered text, timeout.</param>
    Task ToHaveTextAsync(Regex expected, LocatorAssertionsToHaveTextOptions options = default);

    /// <summary>
    /// Asserts that the element's whole text equals <paramref name="expected"/> after whitespace is collapsed, or matches it
    /// when it is a regular expression. The list form compares element by element, in order: the locator must match as many
    /// elements as the list has entries.
    /// </summary>
    /// <param name="expected">The expected text or pattern, or one per element.</param>
    /// <param name="options">Optional settings: ignore case, use rendered text, timeout.</param>
    Task ToHaveTextAsync(IEnumerable<string> expected, LocatorAssertionsToHaveTextOptions options = default);

    /// <summary>
    /// Asserts that the element's whole text equals <paramref name="expected"/> after whitespace is collapsed, or matches it
    /// when it is a regular expression. The list form compares element by element, in order: the locator must match as many
    /// elements as the list has entries.
    /// </summary>
    /// <param name="expected">The expected text or pattern, or one per element.</param>
    /// <param name="options">Optional settings: ignore case, use rendered text, timeout.</param>
    Task ToHaveTextAsync(IEnumerable<Regex> expected, LocatorAssertionsToHaveTextOptions options = default);

    /// <summary>
    /// Asserts that the current value of an <c>&lt;input&gt;</c>, <c>&lt;textarea&gt;</c> or <c>&lt;select&gt;</c> element matches
    /// <paramref name="value"/>.
    /// </summary>
    /// <param name="value">The expected value, or a pattern for it.</param>
    /// <param name="options">Optional settings, such as the timeout.</param>
    Task ToHaveValueAsync(string value, LocatorAssertionsToHaveValueOptions options = default);

    /// <summary>
    /// Asserts that the current value of an <c>&lt;input&gt;</c>, <c>&lt;textarea&gt;</c> or <c>&lt;select&gt;</c> element matches
    /// <paramref name="value"/>.
    /// </summary>
    /// <param name="value">The expected value, or a pattern for it.</param>
    /// <param name="options">Optional settings, such as the timeout.</param>
    Task ToHaveValueAsync(Regex value, LocatorAssertionsToHaveValueOptions options = default);

    /// <summary>
    /// Asserts that a multiple <c>&lt;select&gt;</c> element has exactly the given options selected: one entry per selected
    /// option, in order, each matched against the option's value.
    /// </summary>
    /// <param name="values">The expected selected values, or patterns for them.</param>
    /// <param name="options">Optional settings, such as the timeout.</param>
    Task ToHaveValuesAsync(IEnumerable<string> values, LocatorAssertionsToHaveValuesOptions options = default);

    /// <summary>
    /// Asserts that a multiple <c>&lt;select&gt;</c> element has exactly the given options selected: one entry per selected
    /// option, in order, each matched against the option's value.
    /// </summary>
    /// <param name="values">The expected selected values, or patterns for them.</param>
    /// <param name="options">Optional settings, such as the timeout.</param>
    Task ToHaveValuesAsync(IEnumerable<Regex> values, LocatorAssertionsToHaveValuesOptions options = default);
}
