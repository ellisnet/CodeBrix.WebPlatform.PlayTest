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
/// The optional settings for <see cref="ILocator.GetByRole"/>. Every setting is optional: one left unset keeps its default.
/// </summary>
public class LocatorGetByRoleOptions
{
    /// <summary>Creates a set of options with every option unset, so each keeps its default.</summary>
    public LocatorGetByRoleOptions() { }

    /// <summary>Creates a copy of another set of options.</summary>
    /// <param name="clone">The options to copy. When it is null, every option is left unset.</param>
    public LocatorGetByRoleOptions(LocatorGetByRoleOptions clone)
    {
        if (clone == null)
        {
            return;
        }

        Checked = clone.Checked;
        Description = clone.Description;
        DescriptionRegex = clone.DescriptionRegex;
        DescriptionString = clone.DescriptionString;
        Disabled = clone.Disabled;
        Exact = clone.Exact;
        Expanded = clone.Expanded;
        IncludeHidden = clone.IncludeHidden;
        Level = clone.Level;
        Name = clone.Name;
        NameRegex = clone.NameRegex;
        NameString = clone.NameString;
        Pressed = clone.Pressed;
        Selected = clone.Selected;
    }

    /// <summary>
    /// When set, matches only elements whose checked state is this value, as given by <c>aria-checked</c>
    /// or by a native checkbox or radio button. When unset, the checked state is not considered.
    /// </summary>
    public bool? Checked { get; set; }

    /// <summary>
    /// When set, matches only elements whose accessible description contains this text (case-insensitive,
    /// whitespace collapsed); with <c>Exact</c> set to true the whole description must equal it, case
    /// included. Set only one of <c>Description</c>, <c>DescriptionString</c> and <c>DescriptionRegex</c>.
    /// </summary>
    public string Description { get; set; }

    /// <summary>
    /// When set, matches only elements whose accessible description, with whitespace collapsed, matches
    /// this regular expression. Set only one of <c>Description</c>, <c>DescriptionString</c> and
    /// <c>DescriptionRegex</c>.
    /// </summary>
    public Regex DescriptionRegex { get; set; }

    /// <summary>
    /// The text form of the accessible-description filter: the same as <c>Description</c>. Set only one of
    /// <c>Description</c>, <c>DescriptionString</c> and <c>DescriptionRegex</c>.
    /// </summary>
    public string DescriptionString { get; set; }

    /// <summary>
    /// When set, matches only elements whose disabled state is this value, as given by
    /// <c>aria-disabled</c> or the <c>disabled</c> attribute. A disabled state is inherited: an element
    /// inside a disabled fieldset or group counts as disabled. When unset, the disabled state is not
    /// considered.
    /// </summary>
    public bool? Disabled { get; set; }

    /// <summary>
    /// When true, the accessible name (and description, when given) must match exactly: case-sensitive and
    /// whole-string, with whitespace still trimmed and collapsed. Defaults to false, which matches a
    /// case-insensitive substring. Ignored for a regular expression.
    /// </summary>
    public bool? Exact { get; set; }

    /// <summary>
    /// When set, matches only elements whose expanded state is this value, as given by
    /// <c>aria-expanded</c>. When unset, the expanded state is not considered.
    /// </summary>
    public bool? Expanded { get; set; }

    /// <summary>
    /// When true, elements hidden from assistive technology (for example by <c>display: none</c> or
    /// <c>aria-hidden="true"</c>) are matched too. Defaults to false, which matches only elements in the
    /// accessibility tree. Not supported on Firefox: the call fails with a message saying the test cannot
    /// pass on Firefox.
    /// </summary>
    public bool? IncludeHidden { get; set; }

    /// <summary>
    /// When set, matches only elements at this level, as given by <c>aria-level</c> or, for headings, by
    /// the element (<c>h1</c> is level 1 to <c>h6</c> level 6). Used with headings, list items, rows and
    /// tree items.
    /// </summary>
    public int? Level { get; set; }

    /// <summary>
    /// When set, matches only elements whose accessible name contains this text (case-insensitive,
    /// whitespace collapsed); with <c>Exact</c> set to true the whole name must equal it, case included.
    /// Set only one of <c>Name</c>, <c>NameString</c> and <c>NameRegex</c>.
    /// </summary>
    public string Name { get; set; }

    /// <summary>
    /// When set, matches only elements whose accessible name, with whitespace collapsed, matches this
    /// regular expression. Set only one of <c>Name</c>, <c>NameString</c> and <c>NameRegex</c>.
    /// </summary>
    public Regex NameRegex { get; set; }

    /// <summary>
    /// The text form of the accessible-name filter: the same as <c>Name</c>. Set only one of <c>Name</c>,
    /// <c>NameString</c> and <c>NameRegex</c>.
    /// </summary>
    public string NameString { get; set; }

    /// <summary>
    /// When set, matches only elements whose pressed state is this value, as given by
    /// <c>aria-pressed</c> (toggle buttons). When unset, the pressed state is not considered.
    /// </summary>
    public bool? Pressed { get; set; }

    /// <summary>
    /// When set, matches only elements whose selected state is this value, as given by
    /// <c>aria-selected</c> (for example tabs and options). When unset, the selected state is not
    /// considered.
    /// </summary>
    public bool? Selected { get; set; }
}
