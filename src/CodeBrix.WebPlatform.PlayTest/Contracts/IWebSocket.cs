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

using System;

namespace CodeBrix.WebPlatform.PlayTest; //was previously: Microsoft.Playwright;

/// <summary>
/// <para>
/// A WebSocket connection opened by a page, as reported by the page's <c>WebSocket</c> event, for example the
/// connection behind a live-update hub.
/// </para>
/// <para>
/// Firefox reports only that the connection was opened and its URL: there, adding a handler to the frame events
/// (<see cref="IWebSocket.FrameReceived"/> and <see cref="IWebSocket.FrameSent"/>), to
/// <see cref="IWebSocket.Close"/> or to <see cref="IWebSocket.SocketError"/>, or reading
/// <see cref="IWebSocket.IsClosed"/>, fails with a message saying the test cannot pass on Firefox. Chrome and Edge
/// report all of them.
/// </para>
/// </summary>
public partial interface IWebSocket
{
    /// <summary>
    /// Raised when the connection closes (also when its page closes). Not supported on Firefox: adding a handler fails
    /// with a message saying the test cannot pass on Firefox.
    /// </summary>
    event EventHandler<IWebSocket> Close;

    /// <summary>
    /// Raised when the page receives a message frame over this connection. Not supported on Firefox: adding a handler
    /// fails with a message saying the test cannot pass on Firefox.
    /// </summary>
    event EventHandler<IWebSocketFrame> FrameReceived;

    /// <summary>
    /// Raised when the page sends a message frame over this connection. Not supported on Firefox: adding a handler fails
    /// with a message saying the test cannot pass on Firefox.
    /// </summary>
    event EventHandler<IWebSocketFrame> FrameSent;

    /// <summary>
    /// Raised when the connection reports an error; the argument is the error text. Not supported on Firefox: adding a
    /// handler fails with a message saying the test cannot pass on Firefox.
    /// </summary>
    event EventHandler<string> SocketError;

    /// <summary>
    /// True once the connection has closed. Not supported on Firefox: reading it fails with a message saying the test
    /// cannot pass on Firefox.
    /// </summary>
    bool IsClosed { get; }

    /// <summary>
    /// The URL the connection was opened to.
    /// </summary>
    string Url { get; }
}
