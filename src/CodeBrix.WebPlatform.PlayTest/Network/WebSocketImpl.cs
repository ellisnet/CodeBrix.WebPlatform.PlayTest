using System;
using System.Text;
using CodeBrix.WebPlatform.PlayTest.Engine;
using CodeBrix.WebPlatform.PlayTest.Protocols;

namespace CodeBrix.WebPlatform.PlayTest.Network;

/// <summary>
/// <see cref="IWebSocket"/>: a WebSocket a page opened. Chrome and Edge report its frames, errors and closing (the
/// Network domain's WebSocket events). Firefox reports only the handshake request, so on Firefox adding a frame
/// handler fails with the <see cref="Capability.WebSocketFrames"/> message, and adding a Close or SocketError handler or
/// reading <see cref="IsClosed"/> fails with the <see cref="Capability.WebSocketClose"/> message.
/// </summary>
internal sealed class WebSocketImpl : IWebSocket
{
    private readonly object gate = new object();
    private readonly PageImpl page;
    private EventHandler<IWebSocket> closeHandlers;
    private EventHandler<IWebSocketFrame> receivedHandlers;
    private EventHandler<IWebSocketFrame> sentHandlers;
    private EventHandler<string> errorHandlers;
    private bool closed;

    /// <summary>Creates the connection.</summary>
    /// <param name="page">The page that opened it.</param>
    /// <param name="url">The ws: or wss: address.</param>
    public WebSocketImpl(PageImpl page, string url)
    {
        this.page = page;
        Url = url;
    }

    /// <inheritdoc/>
    public event EventHandler<IWebSocket> Close
    {
        add
        {
            Require(Capability.WebSocketClose);
            lock (gate)
            {
                closeHandlers += value;
            }
        }
        remove
        {
            lock (gate)
            {
                closeHandlers -= value;
            }
        }
    }

    /// <inheritdoc/>
    public event EventHandler<IWebSocketFrame> FrameReceived
    {
        add
        {
            Require(Capability.WebSocketFrames);
            lock (gate)
            {
                receivedHandlers += value;
            }
        }
        remove
        {
            lock (gate)
            {
                receivedHandlers -= value;
            }
        }
    }

    /// <inheritdoc/>
    public event EventHandler<IWebSocketFrame> FrameSent
    {
        add
        {
            Require(Capability.WebSocketFrames);
            lock (gate)
            {
                sentHandlers += value;
            }
        }
        remove
        {
            lock (gate)
            {
                sentHandlers -= value;
            }
        }
    }

    /// <inheritdoc/>
    public event EventHandler<string> SocketError
    {
        add
        {
            Require(Capability.WebSocketClose);
            lock (gate)
            {
                errorHandlers += value;
            }
        }
        remove
        {
            lock (gate)
            {
                errorHandlers -= value;
            }
        }
    }

    /// <inheritdoc/>
    public bool IsClosed
    {
        get
        {
            Require(Capability.WebSocketClose);
            lock (gate)
            {
                return closed;
            }
        }
    }

    /// <inheritdoc/>
    public string Url { get; }

    /// <inheritdoc/>
    public override string ToString() => Url;

    /// <summary>A frame was sent or received (text and binary frames only; control frames are not reported).</summary>
    /// <param name="sent">True for a frame the page sent.</param>
    /// <param name="opcode">The opcode.</param>
    /// <param name="payload">The text, or base64 for a binary frame.</param>
    internal void OnFrame(bool sent, int opcode, string payload)
    {
        if (opcode != 1 && opcode != 2)
        {
            return;
        }
        var frame = new WebSocketFrameImpl(opcode == 2 ? Convert.FromBase64String(payload ?? "") : Encoding.UTF8.GetBytes(payload ?? ""));
        EventHandler<IWebSocketFrame> handlers;
        lock (gate)
        {
            handlers = sent ? sentHandlers : receivedHandlers;
        }
        page.ContextImpl.BrowserImpl.Raise(() => handlers?.Invoke(this, frame), page.ContextImpl.Events);
    }

    /// <summary>The connection reported an error.</summary>
    /// <param name="message">The error text.</param>
    internal void OnError(string message)
    {
        EventHandler<string> handlers;
        lock (gate)
        {
            handlers = errorHandlers;
        }
        page.ContextImpl.BrowserImpl.Raise(() => handlers?.Invoke(this, message), page.ContextImpl.Events);
    }

    /// <summary>The connection closed (also when its page closed).</summary>
    internal void OnClosed()
    {
        EventHandler<IWebSocket> handlers;
        lock (gate)
        {
            if (closed)
            {
                return;
            }
            closed = true;
            handlers = closeHandlers;
        }
        page.ContextImpl.BrowserImpl.Raise(() => handlers?.Invoke(this, this), page.ContextImpl.Events);
    }

    private void Require(Capability capability) => page.Backend.Capabilities.Require(capability);
}

/// <summary><see cref="IWebSocketFrame"/>: one message frame; <see cref="Text"/> is its payload read as UTF-8.</summary>
internal sealed class WebSocketFrameImpl : IWebSocketFrame
{
    /// <summary>Creates the frame.</summary>
    /// <param name="payload">The payload.</param>
    public WebSocketFrameImpl(byte[] payload)
    {
        Binary = payload;
    }

    /// <inheritdoc/>
    public byte[] Binary { get; }

    /// <inheritdoc/>
    public string Text => Encoding.UTF8.GetString(Binary);

    /// <inheritdoc/>
    public override string ToString() => Text;
}
