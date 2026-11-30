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

// Adapted for CodeBrix.WebPlatform.PlayTest: namespace changed, renamed from
// PlaywrightAssertionException, documentation rewritten.

using System;

namespace CodeBrix.WebPlatform.PlayTest; //was previously: Microsoft.Playwright;

/// <summary>
/// The exception thrown when a retrying assertion (<c>Assertions.Expect</c>) is still not met when its
/// timeout runs out, for example a locator that never becomes visible. Other failures throw
/// <see cref="PlayTestException"/>, which this type derives from.
/// </summary>
public class PlayTestAssertionException : PlayTestException
{
    /// <summary>
    /// Initializes a new instance of the <see cref="PlayTestAssertionException"/> class with no message.
    /// </summary>
    public PlayTestAssertionException()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="PlayTestAssertionException"/> class with a message that
    /// describes the unmet expectation.
    /// </summary>
    /// <param name="message">The text that describes what was expected and what was found.</param>
    public PlayTestAssertionException(string message) : base(message)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="PlayTestAssertionException"/> class with a message and the
    /// exception that caused it.
    /// </summary>
    /// <param name="message">The text that describes what was expected and what was found.</param>
    /// <param name="innerException">The exception that caused this failure.</param>
    public PlayTestAssertionException(string message, Exception innerException) : base(message, innerException)
    {
    }
}
