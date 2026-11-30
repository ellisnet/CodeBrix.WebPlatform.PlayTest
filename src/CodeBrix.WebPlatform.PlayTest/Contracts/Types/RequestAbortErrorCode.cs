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

// Adapted for CodeBrix.WebPlatform.PlayTest: namespace changed, documentation rewritten.

namespace CodeBrix.WebPlatform.PlayTest; //was previously: Microsoft.Playwright;

/// <summary>
/// The error codes <see cref="IRoute.AbortAsync"/> accepts. The page sees the request fail with the
/// matching network error.
/// </summary>
public static class RequestAbortErrorCode
{
    /// <summary>The request was cancelled, as if by the user.</summary>
    public const string Aborted = "aborted";

    /// <summary>Access to a resource other than the network was refused.</summary>
    public const string AccessDenied = "accessdenied";

    /// <summary>The address cannot be reached; there is no route to the host or network.</summary>
    public const string AddressUnreachable = "addressunreachable";

    /// <summary>The client decided to block the request.</summary>
    public const string BlockedByClient = "blockedbyclient";

    /// <summary>The response came with requirements that were not met, such as frame-embedding rules.</summary>
    public const string BlockedByResponse = "blockedbyresponse";

    /// <summary>The connection timed out waiting for an acknowledgement of sent data.</summary>
    public const string ConnectionAborted = "connectionaborted";

    /// <summary>The connection was closed by the other side.</summary>
    public const string ConnectionClosed = "connectionclosed";

    /// <summary>The attempt to connect failed.</summary>
    public const string ConnectionFailed = "connectionfailed";

    /// <summary>The attempt to connect was refused.</summary>
    public const string ConnectionRefused = "connectionrefused";

    /// <summary>The connection was reset.</summary>
    public const string ConnectionReset = "connectionreset";

    /// <summary>The network connection was lost.</summary>
    public const string InternetDisconnected = "internetdisconnected";

    /// <summary>The host name could not be resolved.</summary>
    public const string NameNotResolved = "namenotresolved";

    /// <summary>The operation timed out.</summary>
    public const string TimedOut = "timedout";

    /// <summary>A general failure. This is the code used when none is given.</summary>
    public const string Failed = "failed";
}
