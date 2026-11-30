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
using System.Threading.Tasks;

namespace CodeBrix.WebPlatform.PlayTest; //was previously: Microsoft.Playwright;

/// <summary>
/// A request by the page to choose files, made when the user would see a file dialog (for example after a
/// click on an <c>&lt;input type="file"&gt;</c>). No dialog appears under test; the test answers with
/// <see cref="IFileChooser.SetFilesAsync(string, FileChooserSetFilesOptions)"/>.
/// </summary>
public partial interface IFileChooser
{
    /// <summary>
    /// True when the input accepts more than one file.
    /// </summary>
    bool IsMultiple { get; }

    /// <summary>
    /// The page that asked for the files.
    /// </summary>
    IPage Page { get; }

    /// <summary>
    /// Gives files to the input that asked for them, as if the user had picked them; the page receives the usual
    /// <c>input</c> and <c>change</c> events. An empty list clears the selection.
    /// </summary>
    /// <param name="files">The file or files to give: paths to files on disk (a relative path is resolved against the current directory), or in-memory files with a name, a MIME type and content.</param>
    /// <param name="options">Settings such as the time limit.</param>
    Task SetFilesAsync(string files, FileChooserSetFilesOptions options = default);

    /// <summary>
    /// Gives files to the input that asked for them, as if the user had picked them; the page receives the usual
    /// <c>input</c> and <c>change</c> events. An empty list clears the selection.
    /// </summary>
    /// <param name="files">The file or files to give: paths to files on disk (a relative path is resolved against the current directory), or in-memory files with a name, a MIME type and content.</param>
    /// <param name="options">Settings such as the time limit.</param>
    Task SetFilesAsync(IEnumerable<string> files, FileChooserSetFilesOptions options = default);

    /// <summary>
    /// Gives files to the input that asked for them, as if the user had picked them; the page receives the usual
    /// <c>input</c> and <c>change</c> events. An empty list clears the selection.
    /// </summary>
    /// <param name="files">The file or files to give: paths to files on disk (a relative path is resolved against the current directory), or in-memory files with a name, a MIME type and content.</param>
    /// <param name="options">Settings such as the time limit.</param>
    Task SetFilesAsync(FilePayload files, FileChooserSetFilesOptions options = default);

    /// <summary>
    /// Gives files to the input that asked for them, as if the user had picked them; the page receives the usual
    /// <c>input</c> and <c>change</c> events. An empty list clears the selection.
    /// </summary>
    /// <param name="files">The file or files to give: paths to files on disk (a relative path is resolved against the current directory), or in-memory files with a name, a MIME type and content.</param>
    /// <param name="options">Settings such as the time limit.</param>
    Task SetFilesAsync(IEnumerable<FilePayload> files, FileChooserSetFilesOptions options = default);
}
