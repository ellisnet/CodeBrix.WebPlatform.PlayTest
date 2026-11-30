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

using System.IO;
using System.Threading.Tasks;

namespace CodeBrix.WebPlatform.PlayTest; //was previously: Microsoft.Playwright;

/// <summary>
/// <para>
/// A file the page downloaded, as reported by the <c>Download</c> event of the page or its context and
/// returned by the download waits.
/// </para>
/// <para>
/// Downloads are accepted by default. The file is kept in a temporary folder that is deleted when the
/// context closes; use <see cref="IDownload.SaveAsAsync"/> to keep a copy.
/// </para>
/// </summary>
public partial interface IDownload
{
    /// <summary>
    /// Cancels the download. Does nothing when it has already finished or been cancelled; after a cancel,
    /// <see cref="IDownload.FailureAsync"/> returns <c>"canceled"</c>.
    /// </summary>
    Task CancelAsync();

    /// <summary>
    /// Waits for the download to finish and opens the downloaded file for reading.
    /// </summary>
    /// <returns>A stream over the file. It fails when the download failed or was cancelled.</returns>
    Task<Stream> CreateReadStreamAsync();

    /// <summary>
    /// Waits for the download to finish, then deletes the downloaded file.
    /// </summary>
    Task DeleteAsync();

    /// <summary>
    /// Waits for the download to end and says whether it failed.
    /// </summary>
    /// <returns>Null when it finished, or the failure text (such as <c>"canceled"</c>) when it did not.</returns>
    Task<string> FailureAsync();

    /// <summary>
    /// The page that started the download.
    /// </summary>
    IPage Page { get; }

    /// <summary>
    /// Waits for the download to finish and gives the path of the downloaded file in the temporary folder.
    /// </summary>
    /// <returns>The full path of the file. It fails when the download failed or was cancelled.</returns>
    Task<string> PathAsync();

    /// <summary>
    /// Waits for the download to finish and copies the file to <paramref name="path"/>, which stays after the
    /// context closes. It can be called while the download is still running.
    /// </summary>
    /// <param name="path">The path to copy the file to; missing folders are created.</param>
    Task SaveAsAsync(string path);

    /// <summary>
    /// The file name the server or the page suggested, for example from a <c>Content-Disposition</c> header or a
    /// link's <c>download</c> attribute.
    /// </summary>
    string SuggestedFilename { get; }

    /// <summary>
    /// The URL the file was downloaded from.
    /// </summary>
    string Url { get; }
}
