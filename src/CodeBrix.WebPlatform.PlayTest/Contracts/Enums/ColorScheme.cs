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

// Adapted for CodeBrix.WebPlatform.PlayTest: namespace changed, serialization attributes removed,
// documentation written.

namespace CodeBrix.WebPlatform.PlayTest; //was previously: Microsoft.Playwright;

/// <summary>
/// The colour scheme a page is told the user prefers (the <c>prefers-color-scheme</c> media feature).
/// </summary>
public enum ColorScheme
{
    /// <summary>The user prefers a light theme.</summary>
    Light,
    /// <summary>The user prefers a dark theme.</summary>
    Dark,
    /// <summary>The user states no preference.</summary>
    NoPreference,
    /// <summary>Removes the emulation, so the context's own setting applies again.</summary>
    Null,
}
