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
/// A way to find elements on the page at the moment they are needed. A locator is lazy: it holds only the
/// description of what to find, and is resolved again every time it is used, so it keeps working while the
/// application re-renders. Locators search the main frame only.
/// </para>
/// <para>
/// A locator is strict: an action on a locator that matches more than one element fails with a
/// <see cref="PlayTestException"/> that names the matches. Before acting, an action waits until its element is
/// attached, visible, stable, enabled (and editable for typing) and actually receives the pointer at the click
/// point. Create locators with <c>IPage.GetByRole</c>, <c>IPage.GetByText</c> and the other <c>GetBy</c> methods,
/// then narrow them with <see cref="ILocator.Filter"/>, <see cref="ILocator.Nth"/> or further <c>GetBy</c> calls.
/// </para>
/// </summary>
public partial interface ILocator
{
    /// <summary>
    /// Returns one locator for each element the locator matches right now, in document order. It does not wait for
    /// elements to appear, so use it only once the list has finished loading.
    /// </summary>
    /// <returns>A locator per matching element; each one points at its element by position.</returns>
    Task<IReadOnlyList<ILocator>> AllAsync();

    /// <summary>
    /// Returns the rendered text (<c>innerText</c>) of every element the locator matches right now, in document
    /// order. It does not wait for elements to appear; prefer <c>ToHaveTextAsync</c> for checks that should retry.
    /// </summary>
    /// <returns>The rendered text of each matching element.</returns>
    Task<IReadOnlyList<string>> AllInnerTextsAsync();

    /// <summary>
    /// Returns the raw text content (<c>textContent</c>, including hidden text) of every element the locator matches
    /// right now, in document order. It does not wait for elements to appear.
    /// </summary>
    /// <returns>The text content of each matching element.</returns>
    Task<IReadOnlyList<string>> AllTextContentsAsync();

    /// <summary>
    /// Returns a locator that matches only the elements matched by both this locator and <paramref name="locator"/>,
    /// for example a button that also has a given title.
    /// </summary>
    /// <param name="locator">The second locator an element must also match.</param>
    /// <returns>The combined locator.</returns>
    ILocator And(ILocator locator);

    /// <summary>
    /// Returns the element's box in CSS pixels relative to the top-left corner of the viewport, or null when the
    /// element is not visible. The box moves with scrolling, so its x or y can be negative.
    /// </summary>
    /// <param name="options">Optional settings, such as the timeout for finding the element.</param>
    /// <returns>The element's box, or null when it is not visible.</returns>
    Task<LocatorBoundingBoxResult> BoundingBoxAsync(LocatorBoundingBoxOptions options = default);

    /// <summary>
    /// Checks a checkbox or radio button. Nothing happens when it is already checked. The element must be a
    /// checkbox or radio input (or a label for one); after the actionability checks it is clicked in its centre,
    /// and the call fails if the element is still not checked afterwards.
    /// </summary>
    /// <param name="options">Optional settings: position, force, trial run, timeout.</param>
    Task CheckAsync(LocatorCheckOptions options = default);

    /// <summary>
    /// Empties an <c>&lt;input&gt;</c>, <c>&lt;textarea&gt;</c> or contenteditable element after the actionability
    /// checks, firing an input event. A label for such a control clears the control. Any other element fails.
    /// </summary>
    /// <param name="options">Optional settings: force, timeout.</param>
    Task ClearAsync(LocatorClearOptions options = default);

    /// <summary>
    /// Clicks the element: waits for the actionability checks, scrolls it into view if needed, then moves the mouse
    /// to its centre (or to <c>Position</c>) and presses and releases the button. A click that starts a navigation
    /// waits for it to begin.
    /// </summary>
    /// <param name="options">Optional settings: button, click count, delay, modifier keys, position, force, trial run, timeout.</param>
    Task ClickAsync(LocatorClickOptions options = default);

    /// <summary>
    /// Returns how many elements the locator matches right now. It does not wait; use <c>ToHaveCountAsync</c> for a
    /// check that should retry.
    /// </summary>
    /// <returns>The number of matching elements.</returns>
    Task<int> CountAsync();

    /// <summary>
    /// Double-clicks the element after the actionability checks, at its centre or at <c>Position</c>. The page sees
    /// two clicks followed by a <c>dblclick</c> event.
    /// </summary>
    /// <param name="options">Optional settings: button, delay, modifier keys, position, force, trial run, timeout.</param>
    Task DblClickAsync(LocatorDblClickOptions options = default);

    /// <summary>
    /// Returns a locator for the same elements that carries a human-readable description, used in failure messages
    /// instead of the locator's own definition.
    /// </summary>
    /// <param name="description">The description to show, for example "Submit order button".</param>
    /// <returns>The described locator.</returns>
    ILocator Describe(string description);

    /// <summary>
    /// The description given with <see cref="ILocator.Describe"/>, or null when the locator has none.
    /// </summary>
    string Description { get; }

    /// <summary>
    /// Drags this element onto <paramref name="target"/>: presses the mouse over this element, moves to the target in
    /// steps and releases it there. Not supported on Firefox for HTML5 drag-and-drop (draggable elements and drop
    /// zones): the call fails with a message saying the test cannot pass on Firefox. Drags built on pointer events work.
    /// </summary>
    /// <param name="target">The element to drop onto.</param>
    /// <param name="options">Optional settings: source and target positions, steps, force, trial run, timeout.</param>
    Task DragToAsync(ILocator target, LocatorDragToOptions options = default);

    /// <summary>
    /// Runs the test author's own JavaScript in the page with the matched element as its first argument and
    /// <paramref name="arg"/> as its second, and returns the result converted to <typeparamref name="T"/>. The text
    /// may be an expression or a function; a returned promise is awaited. It works under the page's
    /// Content-Security-Policy.
    /// </summary>
    /// <typeparam name="T">The type the JSON result is deserialised to.</typeparam>
    /// <param name="expression">The JavaScript to run, usually a function such as <c>el =&gt; el.value</c>.</param>
    /// <param name="arg">An optional value passed to the function; it is serialised to JSON.</param>
    /// <param name="options">Optional settings, such as the timeout for finding the element.</param>
    /// <returns>The script's result as <typeparamref name="T"/>.</returns>
    Task<T> EvaluateAsync<T>(string expression, object arg = default, LocatorEvaluateOptions options = default);

    /// <summary>
    /// Runs the test author's own JavaScript in the page with an array of every matched element as its first argument
    /// and <paramref name="arg"/> as its second, and returns the result converted to <typeparamref name="T"/>. It does
    /// not wait for elements: an empty match gives an empty array.
    /// </summary>
    /// <typeparam name="T">The type the JSON result is deserialised to.</typeparam>
    /// <param name="expression">The JavaScript to run, usually a function such as <c>els =&gt; els.length</c>.</param>
    /// <param name="arg">An optional value passed to the function; it is serialised to JSON.</param>
    /// <returns>The script's result as <typeparamref name="T"/>.</returns>
    Task<T> EvaluateAllAsync<T>(string expression, object arg = default);

    /// <summary>
    /// Replaces the content of an <c>&lt;input&gt;</c>, <c>&lt;textarea&gt;</c> or contenteditable element with
    /// <paramref name="value"/> after the actionability checks, firing an input event. Pass an empty string to clear
    /// it. A label for such a control fills the control; any other element fails. Use
    /// <see cref="ILocator.PressSequentiallyAsync"/> when the page needs individual key events.
    /// </summary>
    /// <param name="value">The text to put in the field.</param>
    /// <param name="options">Optional settings: force, timeout.</param>
    Task FillAsync(string value, LocatorFillOptions options = default);

    /// <summary>
    /// Returns a narrower locator that keeps only the matched elements that pass the given tests: containing (or not
    /// containing) some text, containing (or not containing) an element found by another locator, or being visible.
    /// Filters can be chained.
    /// </summary>
    /// <param name="options">The tests to apply.</param>
    /// <returns>The filtered locator.</returns>
    ILocator Filter(LocatorFilterOptions options = default);

    /// <summary>
    /// A locator for the first element this locator matches, in document order.
    /// </summary>
    ILocator First { get; }

    /// <summary>
    /// Moves the keyboard focus to the element once it is attached.
    /// </summary>
    /// <param name="options">Optional settings, such as the timeout.</param>
    Task FocusAsync(LocatorFocusOptions options = default);

    /// <summary>
    /// Returns the value of an attribute of the element, or null when the element does not have it.
    /// </summary>
    /// <param name="name">The attribute name.</param>
    /// <param name="options">Optional settings, such as the timeout for finding the element.</param>
    /// <returns>The attribute value, or null.</returns>
    Task<string> GetAttributeAsync(string name, LocatorGetAttributeOptions options = default);

    /// <summary>
    /// Returns a locator for the elements inside this one, usually images, whose <c>alt</c> text matches
    /// <paramref name="text"/>.
    /// </summary>
    /// <param name="text">The alt text to find: by default a case-insensitive substring, or a regular expression.</param>
    /// <param name="options">Optional settings, such as exact matching.</param>
    /// <returns>The new locator.</returns>
    ILocator GetByAltText(string text, LocatorGetByAltTextOptions options = default);

    /// <summary>
    /// Returns a locator for the elements inside this one, usually images, whose <c>alt</c> text matches
    /// <paramref name="text"/>.
    /// </summary>
    /// <param name="text">The alt text to find: by default a case-insensitive substring, or a regular expression.</param>
    /// <param name="options">Optional settings, such as exact matching.</param>
    /// <returns>The new locator.</returns>
    ILocator GetByAltText(Regex text, LocatorGetByAltTextOptions options = default);

    /// <summary>
    /// Returns a locator for the form controls inside this one whose label matches <paramref name="text"/>: the text of
    /// an associated <c>&lt;label&gt;</c>, an <c>aria-labelledby</c> target or an <c>aria-label</c>.
    /// </summary>
    /// <param name="text">The label text to find: by default a case-insensitive substring, or a regular expression.</param>
    /// <param name="options">Optional settings, such as exact matching.</param>
    /// <returns>The new locator.</returns>
    ILocator GetByLabel(string text, LocatorGetByLabelOptions options = default);

    /// <summary>
    /// Returns a locator for the form controls inside this one whose label matches <paramref name="text"/>: the text of
    /// an associated <c>&lt;label&gt;</c>, an <c>aria-labelledby</c> target or an <c>aria-label</c>.
    /// </summary>
    /// <param name="text">The label text to find: by default a case-insensitive substring, or a regular expression.</param>
    /// <param name="options">Optional settings, such as exact matching.</param>
    /// <returns>The new locator.</returns>
    ILocator GetByLabel(Regex text, LocatorGetByLabelOptions options = default);

    /// <summary>
    /// Returns a locator for the input elements inside this one whose <c>placeholder</c> matches <paramref name="text"/>.
    /// </summary>
    /// <param name="text">The placeholder to find: by default a case-insensitive substring, or a regular expression.</param>
    /// <param name="options">Optional settings, such as exact matching.</param>
    /// <returns>The new locator.</returns>
    ILocator GetByPlaceholder(string text, LocatorGetByPlaceholderOptions options = default);

    /// <summary>
    /// Returns a locator for the input elements inside this one whose <c>placeholder</c> matches <paramref name="text"/>.
    /// </summary>
    /// <param name="text">The placeholder to find: by default a case-insensitive substring, or a regular expression.</param>
    /// <param name="options">Optional settings, such as exact matching.</param>
    /// <returns>The new locator.</returns>
    ILocator GetByPlaceholder(Regex text, LocatorGetByPlaceholderOptions options = default);

    /// <summary>
    /// Returns a locator for the elements inside this one that have the given accessibility role, as the browser
    /// computes it, optionally narrowed by accessible name and by states such as checked, pressed, expanded,
    /// selected or disabled. This is the preferred way to find what a user sees and uses.
    /// </summary>
    /// <param name="role">The accessibility role to find.</param>
    /// <param name="options">Optional settings: name, exact matching, states, level, hidden elements.</param>
    /// <returns>The new locator.</returns>
    ILocator GetByRole(AriaRole role, LocatorGetByRoleOptions options = default);

    /// <summary>
    /// Returns a locator for the elements inside this one whose test id attribute matches <paramref name="testId"/>.
    /// The attribute is <c>data-testid</c> unless changed with <see cref="ISelectors.SetTestIdAttribute"/>.
    /// </summary>
    /// <param name="testId">The test id to find: a string matches exactly (case-sensitive), or a regular expression.</param>
    /// <returns>The new locator.</returns>
    ILocator GetByTestId(string testId);

    /// <summary>
    /// Returns a locator for the elements inside this one whose test id attribute matches <paramref name="testId"/>.
    /// The attribute is <c>data-testid</c> unless changed with <see cref="ISelectors.SetTestIdAttribute"/>.
    /// </summary>
    /// <param name="testId">The test id to find: a string matches exactly (case-sensitive), or a regular expression.</param>
    /// <returns>The new locator.</returns>
    ILocator GetByTestId(Regex testId);

    /// <summary>
    /// Returns a locator for the elements inside this one that contain <paramref name="text"/>. Matching takes the
    /// smallest element holding the text; whitespace is collapsed before comparing.
    /// </summary>
    /// <param name="text">The text to find: by default a case-insensitive substring, or a regular expression.</param>
    /// <param name="options">Optional settings, such as exact matching.</param>
    /// <returns>The new locator.</returns>
    ILocator GetByText(string text, LocatorGetByTextOptions options = default);

    /// <summary>
    /// Returns a locator for the elements inside this one that contain <paramref name="text"/>. Matching takes the
    /// smallest element holding the text; whitespace is collapsed before comparing.
    /// </summary>
    /// <param name="text">The text to find: by default a case-insensitive substring, or a regular expression.</param>
    /// <param name="options">Optional settings, such as exact matching.</param>
    /// <returns>The new locator.</returns>
    ILocator GetByText(Regex text, LocatorGetByTextOptions options = default);

    /// <summary>
    /// Returns a locator for the elements inside this one whose <c>title</c> attribute matches <paramref name="text"/>.
    /// </summary>
    /// <param name="text">The title to find: by default a case-insensitive substring, or a regular expression.</param>
    /// <param name="options">Optional settings, such as exact matching.</param>
    /// <returns>The new locator.</returns>
    ILocator GetByTitle(string text, LocatorGetByTitleOptions options = default);

    /// <summary>
    /// Returns a locator for the elements inside this one whose <c>title</c> attribute matches <paramref name="text"/>.
    /// </summary>
    /// <param name="text">The title to find: by default a case-insensitive substring, or a regular expression.</param>
    /// <param name="options">Optional settings, such as exact matching.</param>
    /// <returns>The new locator.</returns>
    ILocator GetByTitle(Regex text, LocatorGetByTitleOptions options = default);

    /// <summary>
    /// Moves the mouse over the element after the actionability checks, to its centre or to <c>Position</c>,
    /// scrolling it into view if needed.
    /// </summary>
    /// <param name="options">Optional settings: modifier keys, position, force, trial run, timeout.</param>
    Task HoverAsync(LocatorHoverOptions options = default);

    /// <summary>
    /// Returns the element's inner HTML markup.
    /// </summary>
    /// <param name="options">Optional settings, such as the timeout for finding the element.</param>
    /// <returns>The inner HTML.</returns>
    Task<string> InnerHTMLAsync(LocatorInnerHTMLOptions options = default);

    /// <summary>
    /// Returns the element's rendered text (<c>innerText</c>). For checks that should retry, prefer
    /// <c>ToHaveTextAsync</c> with <c>UseInnerText</c>.
    /// </summary>
    /// <param name="options">Optional settings, such as the timeout for finding the element.</param>
    /// <returns>The rendered text.</returns>
    Task<string> InnerTextAsync(LocatorInnerTextOptions options = default);

    /// <summary>
    /// Returns the current value of an <c>&lt;input&gt;</c>, <c>&lt;textarea&gt;</c> or <c>&lt;select&gt;</c> element
    /// (or of the control a label belongs to). Any other element fails.
    /// </summary>
    /// <param name="options">Optional settings, such as the timeout for finding the element.</param>
    /// <returns>The current value.</returns>
    Task<string> InputValueAsync(LocatorInputValueOptions options = default);

    /// <summary>
    /// Returns whether a checkbox or radio button is checked right now. Any other kind of element fails.
    /// </summary>
    /// <param name="options">Optional settings, such as the timeout for finding the element.</param>
    /// <returns>True when checked.</returns>
    Task<bool> IsCheckedAsync(LocatorIsCheckedOptions options = default);

    /// <summary>
    /// Returns whether the element is disabled right now: a form control with the <c>disabled</c> attribute (or inside
    /// a disabled fieldset), or an element marked <c>aria-disabled="true"</c>.
    /// </summary>
    /// <param name="options">Optional settings, such as the timeout for finding the element.</param>
    /// <returns>True when disabled.</returns>
    Task<bool> IsDisabledAsync(LocatorIsDisabledOptions options = default);

    /// <summary>
    /// Returns whether the element can be typed into right now: enabled and not read-only.
    /// </summary>
    /// <param name="options">Optional settings, such as the timeout for finding the element.</param>
    /// <returns>True when editable.</returns>
    Task<bool> IsEditableAsync(LocatorIsEditableOptions options = default);

    /// <summary>
    /// Returns whether the element is enabled right now (the opposite of <see cref="ILocator.IsDisabledAsync"/>).
    /// </summary>
    /// <param name="options">Optional settings, such as the timeout for finding the element.</param>
    /// <returns>True when enabled.</returns>
    Task<bool> IsEnabledAsync(LocatorIsEnabledOptions options = default);

    /// <summary>
    /// Returns whether the element is hidden right now: not present, or present but not visible. It does not wait.
    /// </summary>
    /// <param name="options">Optional settings; there are none in this version.</param>
    /// <returns>True when hidden or absent.</returns>
    Task<bool> IsHiddenAsync(LocatorIsHiddenOptions options = default);

    /// <summary>
    /// Returns whether the element is visible right now: it has a non-empty box and is not hidden by
    /// <c>visibility: hidden</c>. It does not wait; use <c>ToBeVisibleAsync</c> for a check that should retry.
    /// </summary>
    /// <param name="options">Optional settings; there are none in this version.</param>
    /// <returns>True when visible.</returns>
    Task<bool> IsVisibleAsync(LocatorIsVisibleOptions options = default);

    /// <summary>
    /// A locator for the last element this locator matches, in document order.
    /// </summary>
    ILocator Last { get; }

    /// <summary>
    /// Returns a locator for the elements inside this one that match a CSS selector or another locator, optionally
    /// filtered further by the options.
    /// </summary>
    /// <param name="selectorOrLocator">A CSS selector, or a locator searched for inside each element of this one.</param>
    /// <param name="options">Optional filters, the same as for <see cref="ILocator.Filter"/>.</param>
    /// <returns>The new locator.</returns>
    ILocator Locator(string selectorOrLocator, LocatorLocatorOptions options = default);

    /// <summary>
    /// Returns a locator for the elements inside this one that match a CSS selector or another locator, optionally
    /// filtered further by the options.
    /// </summary>
    /// <param name="selectorOrLocator">A CSS selector, or a locator searched for inside each element of this one.</param>
    /// <param name="options">Optional filters, the same as for <see cref="ILocator.Filter"/>.</param>
    /// <returns>The new locator.</returns>
    ILocator Locator(ILocator selectorOrLocator, LocatorLocatorOptions options = default);

    /// <summary>
    /// A locator for the element at a zero-based position among this locator's matches, in document order. A negative
    /// index counts from the end.
    /// </summary>
    /// <param name="index">The zero-based position.</param>
    /// <returns>The new locator.</returns>
    ILocator Nth(int index);

    /// <summary>
    /// Returns a locator that matches the elements of either this locator or <paramref name="locator"/>, useful when one
    /// of two things may appear. When both match, the result has several matches and an action on it fails as strict.
    /// </summary>
    /// <param name="locator">The alternative locator.</param>
    /// <returns>The combined locator.</returns>
    ILocator Or(ILocator locator);

    /// <summary>
    /// The page this locator searches.
    /// </summary>
    IPage Page { get; }

    /// <summary>
    /// Focuses the element and presses a key or a key chord, such as <c>Enter</c>, <c>ArrowDown</c>, <c>a</c> or
    /// <c>Control+Shift+K</c>. Key names follow the browser's <c>KeyboardEvent.key</c> values;
    /// <c>ControlOrMeta</c> means Control on Windows and Linux and Meta on macOS.
    /// </summary>
    /// <param name="key">The key or chord to press; keys in a chord are joined with <c>+</c>.</param>
    /// <param name="options">Optional settings: delay between key down and up, timeout.</param>
    Task PressAsync(string key, LocatorPressOptions options = default);

    /// <summary>
    /// Focuses the element and types <paramref name="text"/> one character at a time, sending key down, input and key
    /// up events for each. Use it when the page reacts to individual keys; otherwise <see cref="ILocator.FillAsync"/> is
    /// faster.
    /// </summary>
    /// <param name="text">The text to type.</param>
    /// <param name="options">Optional settings: delay between keys, timeout.</param>
    Task PressSequentiallyAsync(string text, LocatorPressSequentiallyOptions options = default);

    /// <summary>
    /// Captures a PNG (or JPEG or WebP) image of the element after scrolling it into view, and returns its bytes. The
    /// capture is made at scale 1 and can also be saved to a file.
    /// </summary>
    /// <param name="options">Optional settings: file path, image type and quality, animations, caret, background, timeout.</param>
    /// <returns>The image bytes.</returns>
    Task<byte[]> ScreenshotAsync(LocatorScreenshotOptions options = default);

    /// <summary>
    /// Scrolls the element into view, unless it is already fully visible, after waiting for it to be visible and stable.
    /// </summary>
    /// <param name="options">Optional settings, such as the timeout.</param>
    Task ScrollIntoViewIfNeededAsync(LocatorScrollIntoViewIfNeededOptions options = default);

    /// <summary>
    /// Selects options in a <c>&lt;select&gt;</c> element (or the select a label belongs to) and fires input and change
    /// events. Options are matched by value or label, or as described by <see cref="SelectOptionValue"/>; the previous
    /// selection is replaced. An empty list clears a multiple select.
    /// </summary>
    /// <param name="values">The option or options to select.</param>
    /// <param name="options">Optional settings: force, timeout.</param>
    /// <returns>The values of the options that are selected afterwards.</returns>
    Task<IReadOnlyList<string>> SelectOptionAsync(string values, LocatorSelectOptionOptions options = default);

    /// <summary>
    /// Selects options in a <c>&lt;select&gt;</c> element (or the select a label belongs to) and fires input and change
    /// events. Options are matched by value or label, or as described by <see cref="SelectOptionValue"/>; the previous
    /// selection is replaced. An empty list clears a multiple select.
    /// </summary>
    /// <param name="values">The option or options to select.</param>
    /// <param name="options">Optional settings: force, timeout.</param>
    /// <returns>The values of the options that are selected afterwards.</returns>
    Task<IReadOnlyList<string>> SelectOptionAsync(IEnumerable<string> values, LocatorSelectOptionOptions options = default);

    /// <summary>
    /// Selects options in a <c>&lt;select&gt;</c> element (or the select a label belongs to) and fires input and change
    /// events. Options are matched by value or label, or as described by <see cref="SelectOptionValue"/>; the previous
    /// selection is replaced. An empty list clears a multiple select.
    /// </summary>
    /// <param name="values">The option or options to select.</param>
    /// <param name="options">Optional settings: force, timeout.</param>
    /// <returns>The values of the options that are selected afterwards.</returns>
    Task<IReadOnlyList<string>> SelectOptionAsync(SelectOptionValue values, LocatorSelectOptionOptions options = default);

    /// <summary>
    /// Selects options in a <c>&lt;select&gt;</c> element (or the select a label belongs to) and fires input and change
    /// events. Options are matched by value or label, or as described by <see cref="SelectOptionValue"/>; the previous
    /// selection is replaced. An empty list clears a multiple select.
    /// </summary>
    /// <param name="values">The option or options to select.</param>
    /// <param name="options">Optional settings: force, timeout.</param>
    /// <returns>The values of the options that are selected afterwards.</returns>
    Task<IReadOnlyList<string>> SelectOptionAsync(IEnumerable<SelectOptionValue> values, LocatorSelectOptionOptions options = default);

    /// <summary>
    /// Checks or unchecks a checkbox or radio button so that it ends in <paramref name="checkedState"/>; nothing happens
    /// when it is already in that state. Works like <see cref="ILocator.CheckAsync"/> and <see cref="ILocator.UncheckAsync"/>.
    /// </summary>
    /// <param name="checkedState">True to check, false to uncheck.</param>
    /// <param name="options">Optional settings: position, force, trial run, timeout.</param>
    Task SetCheckedAsync(bool checkedState, LocatorSetCheckedOptions options = default);

    /// <summary>
    /// Sets the files of an <c>&lt;input type="file"&gt;</c> element (or the file input a label belongs to), as if the user
    /// had chosen them, and fires input and change events. Paths may be relative to the current directory; an empty list
    /// clears the selection. Several files need an input with the <c>multiple</c> attribute.
    /// </summary>
    /// <param name="files">A file path, several paths, or in-memory file contents.</param>
    /// <param name="options">Optional settings, such as the timeout.</param>
    Task SetInputFilesAsync(string files, LocatorSetInputFilesOptions options = default);

    /// <summary>
    /// Sets the files of an <c>&lt;input type="file"&gt;</c> element (or the file input a label belongs to), as if the user
    /// had chosen them, and fires input and change events. Paths may be relative to the current directory; an empty list
    /// clears the selection. Several files need an input with the <c>multiple</c> attribute.
    /// </summary>
    /// <param name="files">A file path, several paths, or in-memory file contents.</param>
    /// <param name="options">Optional settings, such as the timeout.</param>
    Task SetInputFilesAsync(IEnumerable<string> files, LocatorSetInputFilesOptions options = default);

    /// <summary>
    /// Sets the files of an <c>&lt;input type="file"&gt;</c> element (or the file input a label belongs to), as if the user
    /// had chosen them, and fires input and change events. Paths may be relative to the current directory; an empty list
    /// clears the selection. Several files need an input with the <c>multiple</c> attribute.
    /// </summary>
    /// <param name="files">A file path, several paths, or in-memory file contents.</param>
    /// <param name="options">Optional settings, such as the timeout.</param>
    Task SetInputFilesAsync(FilePayload files, LocatorSetInputFilesOptions options = default);

    /// <summary>
    /// Sets the files of an <c>&lt;input type="file"&gt;</c> element (or the file input a label belongs to), as if the user
    /// had chosen them, and fires input and change events. Paths may be relative to the current directory; an empty list
    /// clears the selection. Several files need an input with the <c>multiple</c> attribute.
    /// </summary>
    /// <param name="files">A file path, several paths, or in-memory file contents.</param>
    /// <param name="options">Optional settings, such as the timeout.</param>
    Task SetInputFilesAsync(IEnumerable<FilePayload> files, LocatorSetInputFilesOptions options = default);

    /// <summary>
    /// Taps the element with a touch after the actionability checks, at its centre or at <c>Position</c>, scrolling it into
    /// view if needed.
    /// </summary>
    /// <param name="options">Optional settings: modifier keys, position, force, trial run, timeout.</param>
    Task TapAsync(LocatorTapOptions options = default);

    /// <summary>
    /// Returns the element's raw text content (<c>textContent</c>, including hidden text), or null when it has none.
    /// </summary>
    /// <param name="options">Optional settings, such as the timeout for finding the element.</param>
    /// <returns>The text content, or null.</returns>
    Task<string> TextContentAsync(LocatorTextContentOptions options = default);

    /// <summary>
    /// Unchecks a checkbox. Nothing happens when it is already unchecked. After the actionability checks it is clicked in its
    /// centre, and the call fails if it is still checked afterwards.
    /// </summary>
    /// <param name="options">Optional settings: position, force, trial run, timeout.</param>
    Task UncheckAsync(LocatorUncheckOptions options = default);

    /// <summary>
    /// A locator that matches only the visible elements of this locator. Visibility is checked each time the locator is used.
    /// </summary>
    ILocator Visible { get; }

    /// <summary>
    /// Waits until the element reaches a state: attached, detached, visible (the default) or hidden. Returns at once when it is
    /// already there.
    /// </summary>
    /// <param name="options">Optional settings: the state to wait for, timeout.</param>
    Task WaitForAsync(LocatorWaitForOptions options = default);

    /// <summary>
    /// Waits until the test author's JavaScript returns a truthy value when called with the matched element and
    /// <paramref name="arg"/>. The locator is resolved again on every try, so the element may be re-rendered meanwhile. A
    /// script that throws ends the wait with an error.
    /// </summary>
    /// <param name="expression">The JavaScript to run, usually a function such as <c>el =&gt; el.dataset.ready === 'yes'</c>.</param>
    /// <param name="arg">An optional value passed to the function; it is serialised to JSON.</param>
    /// <param name="options">Optional settings, such as the timeout.</param>
    Task WaitForFunctionAsync(string expression, object arg = default, LocatorWaitForFunctionOptions options = default);

    /// <summary>
    /// Returns a locator for this locator's elements found inside each element matched by <paramref name="locator"/>.
    /// Position-based parts such as <see cref="ILocator.Nth"/> are resolved separately inside each parent, so
    /// <c>GetByRole(AriaRole.Cell).Nth(2).Within(rows)</c> gives the third cell of every row.
    /// </summary>
    /// <param name="locator">The locator for the parent elements to search in.</param>
    /// <returns>The new locator.</returns>
    ILocator Within(ILocator locator);
}
