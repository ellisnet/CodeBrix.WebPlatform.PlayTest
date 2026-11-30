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
// the default message (held by upstream in a driver-message class) moved into this file,
// documentation written.

using System;

namespace CodeBrix.WebPlatform.PlayTest; //was previously: Microsoft.Playwright;

/// <summary>
/// Thrown when an operation needs a page, context or browser that has already been closed.
/// </summary>
internal class TargetClosedException : PlayTestException
{
    private const string DefaultMessage = "Target page, context or browser has been closed";

    /// <summary>Creates the exception with the standard "has been closed" message.</summary>
    internal TargetClosedException() : base(DefaultMessage)
    {
    }

    /// <summary>Creates the exception with a message, or the standard message when it is null.</summary>
    /// <param name="message">The text that describes what was closed.</param>
    internal TargetClosedException(string message) : base(message ?? DefaultMessage)
    {
    }

    /// <summary>Creates the exception with a message and the exception that caused it.</summary>
    /// <param name="message">The text that describes what was closed.</param>
    /// <param name="innerException">The exception that caused this failure.</param>
    internal TargetClosedException(string message, Exception innerException) : base(message, innerException)
    {
    }
}
