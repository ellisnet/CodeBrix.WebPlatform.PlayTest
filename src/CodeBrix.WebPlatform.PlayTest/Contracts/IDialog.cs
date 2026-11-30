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
// documentation rewritten.

using System.Threading.Tasks;

namespace CodeBrix.WebPlatform.PlayTest; //was previously: Microsoft.Playwright;

/// <summary>
/// <para>
/// A JavaScript dialog opened by a page (<c>alert</c>, <c>confirm</c>, <c>prompt</c> or <c>beforeunload</c>),
/// as reported by the <c>Dialog</c> event of the page or its context.
/// </para>
/// <para>
/// The handler must call <see cref="IDialog.AcceptAsync"/> or <see cref="IDialog.DismissAsync"/>; until then
/// the page is blocked and actions on it do not finish. With no Dialog handler on the page or the context,
/// the dialog is dismissed automatically.
/// </para>
/// </summary>
public partial interface IDialog
{
    /// <summary>
    /// Accepts the dialog: OK for <c>confirm</c> and <c>prompt</c>, leave for <c>beforeunload</c>.
    /// </summary>
    /// <param name="promptText">For a <c>prompt</c> dialog, the text to answer with; ignored for other dialogs. When null, the prompt's default value is used.</param>
    Task AcceptAsync(string promptText = default);

    /// <summary>
    /// The default answer offered by a <c>prompt</c> dialog; empty for other dialogs.
    /// </summary>
    string DefaultValue { get; }

    /// <summary>
    /// Dismisses the dialog: Cancel for <c>confirm</c> and <c>prompt</c>, stay for <c>beforeunload</c>.
    /// </summary>
    Task DismissAsync();

    /// <summary>
    /// The message shown in the dialog.
    /// </summary>
    string Message { get; }

    /// <summary>
    /// The page that opened the dialog.
    /// </summary>
    IPage Page { get; }

    /// <summary>
    /// The kind of dialog, one of the <see cref="DialogType"/> values: <c>"alert"</c>, <c>"confirm"</c>,
    /// <c>"prompt"</c> or <c>"beforeunload"</c>.
    /// </summary>
    string Type { get; }
}
