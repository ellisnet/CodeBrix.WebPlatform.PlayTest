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
/// The optional settings for <see cref="ILocator.Filter"/>. Every setting is optional: one left unset keeps its default.
/// </summary>
public class LocatorFilterOptions
{
    /// <summary>Creates a set of options with every option unset, so each keeps its default.</summary>
    public LocatorFilterOptions() { }

    /// <summary>Creates a copy of another set of options.</summary>
    /// <param name="clone">The options to copy. When it is null, every option is left unset.</param>
    public LocatorFilterOptions(LocatorFilterOptions clone)
    {
        if (clone == null)
        {
            return;
        }

        Has = clone.Has;
        HasNot = clone.HasNot;
        HasNotText = clone.HasNotText;
        HasNotTextRegex = clone.HasNotTextRegex;
        HasNotTextString = clone.HasNotTextString;
        HasText = clone.HasText;
        HasTextRegex = clone.HasTextRegex;
        HasTextString = clone.HasTextString;
        Visible = clone.Visible;
    }

    /// <summary>
    /// Keeps only elements that contain an element matching this locator. The inner locator is searched
    /// inside each candidate, not from the page root, so it must be written relative to the outer one.
    /// </summary>
    public ILocator Has { get; set; }

    /// <summary>
    /// Keeps only elements that do not contain an element matching this locator. The inner locator is
    /// searched inside each candidate, not from the page root.
    /// </summary>
    public ILocator HasNot { get; set; }

    /// <summary>
    /// Keeps only elements that do not contain this text anywhere inside them, in the element itself or a
    /// descendant. The text matches case-insensitively as a substring, with whitespace collapsed. Set only
    /// one of <c>HasNotText</c>, <c>HasNotTextString</c> and <c>HasNotTextRegex</c>.
    /// </summary>
    public string HasNotText { get; set; }

    /// <summary>
    /// Keeps only elements whose text, with whitespace collapsed, does not match this regular expression.
    /// Set only one of <c>HasNotText</c>, <c>HasNotTextString</c> and <c>HasNotTextRegex</c>.
    /// </summary>
    public Regex HasNotTextRegex { get; set; }

    /// <summary>
    /// The text form of the "does not contain text" filter: the same as <c>HasNotText</c>. Set only one of
    /// <c>HasNotText</c>, <c>HasNotTextString</c> and <c>HasNotTextRegex</c>.
    /// </summary>
    public string HasNotTextString { get; set; }

    /// <summary>
    /// Keeps only elements that contain this text somewhere inside them, in the element itself or a
    /// descendant. The text matches case-insensitively as a substring, with whitespace collapsed. Set only
    /// one of <c>HasText</c>, <c>HasTextString</c> and <c>HasTextRegex</c>.
    /// </summary>
    public string HasText { get; set; }

    /// <summary>
    /// Keeps only elements whose text, with whitespace collapsed, matches this regular expression. Set only
    /// one of <c>HasText</c>, <c>HasTextString</c> and <c>HasTextRegex</c>.
    /// </summary>
    public Regex HasTextRegex { get; set; }

    /// <summary>
    /// The text form of the "contains text" filter: the same as <c>HasText</c>. Set only one of
    /// <c>HasText</c>, <c>HasTextString</c> and <c>HasTextRegex</c>.
    /// </summary>
    public string HasTextString { get; set; }

    /// <summary>
    /// When true, keeps only visible elements; when false, only invisible ones. When unset, visibility is
    /// not considered. <see cref="ILocator.Visible"/> is a shorter way to keep only visible elements.
    /// </summary>
    public bool? Visible { get; set; }
}
