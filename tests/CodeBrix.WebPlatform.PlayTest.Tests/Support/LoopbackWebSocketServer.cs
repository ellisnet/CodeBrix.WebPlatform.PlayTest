using System;
using System.Buffers;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Protocols;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Support;

/// <summary>
/// An in-process WebSocket server on a dynamic loopback port, playing the browser's side in the
/// transport tests. Hand-made handshake over a <see cref="TcpListener"/> (port 0), then
/// <see cref="WebSocket.CreateFromStream(Stream, WebSocketCreationOptions)"/> as the server.
/// </summary>
internal sealed class LoopbackWebSocketServer : IAsyncDisposable
{
    private readonly TcpListener listener;
    private readonly List<TcpClient> clients = new List<TcpClient>();
    private readonly List<WebSocket> sockets = new List<WebSocket>();

    private LoopbackWebSocketServer()
    {
        listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
    }

    /// <summary>The address to connect to.</summary>
    public Uri Url => new Uri("ws://127.0.0.1:" + ((IPEndPoint)listener.LocalEndpoint).Port + "/devtools/browser/test");

    /// <summary>Starts a server.</summary>
    public static LoopbackWebSocketServer Start() => new LoopbackWebSocketServer();

    /// <summary>A started server, a client connection to it, and the server's end of the socket.</summary>
    public static async Task<(LoopbackWebSocketServer Server, ProtocolConnection Client, WebSocket Peer)> ConnectAsync(ProtocolDialect dialect, CancellationToken cancellationToken)
    {
        var server = Start();
        var accept = server.AcceptAsync(cancellationToken);
        var client = await ProtocolConnection.ConnectAsync(server.Url, dialect, "Test browser", null, TimeSpan.FromSeconds(5), cancellationToken);
        var peer = await accept;
        return (server, client, peer);
    }

    /// <summary>Accepts one client and completes the WebSocket handshake.</summary>
    public async Task<WebSocket> AcceptAsync(CancellationToken cancellationToken)
    {
        var tcp = await listener.AcceptTcpClientAsync(cancellationToken);
        lock (clients)
        {
            clients.Add(tcp);
        }
        var stream = tcp.GetStream();
        var header = await ReadHeaderAsync(stream, cancellationToken);
        var key = Regex.Match(header, @"Sec-WebSocket-Key:\s*(\S+)", RegexOptions.IgnoreCase).Groups[1].Value;
        var accept = Convert.ToBase64String(SHA1.HashData(Encoding.ASCII.GetBytes(key + "258EAFA5-E914-47DA-95CA-C5AB0DC85B11")));
        var response = "HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: " + accept + "\r\n\r\n";
        await stream.WriteAsync(Encoding.ASCII.GetBytes(response), cancellationToken);
        var socket = WebSocket.CreateFromStream(stream, new WebSocketCreationOptions { IsServer = true, KeepAliveInterval = TimeSpan.Zero });
        lock (sockets)
        {
            sockets.Add(socket);
        }
        return socket;
    }

    /// <summary>Reads one whole message (all fragments) as JSON.</summary>
    public static async Task<JsonElement> ReceiveJsonAsync(WebSocket socket, CancellationToken cancellationToken)
    {
        var buffer = new ArrayBufferWriter<byte>(64 * 1024);
        ValueWebSocketReceiveResult result;
        do
        {
            result = await socket.ReceiveAsync(buffer.GetMemory(64 * 1024), cancellationToken);
            if (result.MessageType == WebSocketMessageType.Close)
            {
                throw new IOException("the client closed the connection");
            }
            buffer.Advance(result.Count);
        }
        while (!result.EndOfMessage);
        using var document = JsonDocument.Parse(buffer.WrittenMemory, new JsonDocumentOptions { MaxDepth = 1024 });
        return document.RootElement.Clone();
    }

    /// <summary>Sends a text message, optionally split into fragments of <paramref name="fragmentSize"/> bytes.</summary>
    public static async Task SendTextAsync(WebSocket socket, string text, CancellationToken cancellationToken, int fragmentSize = 0)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        if (fragmentSize <= 0 || bytes.Length <= fragmentSize)
        {
            await socket.SendAsync(bytes, WebSocketMessageType.Text, true, cancellationToken);
            return;
        }
        for (int offset = 0; offset < bytes.Length; offset += fragmentSize)
        {
            int count = Math.Min(fragmentSize, bytes.Length - offset);
            await socket.SendAsync(new ArraySegment<byte>(bytes, offset, count), WebSocketMessageType.Text, offset + count == bytes.Length, cancellationToken);
        }
    }

    /// <summary>Stops listening and drops every connection.</summary>
    public ValueTask DisposeAsync()
    {
        listener.Stop();
        lock (sockets)
        {
            foreach (var socket in sockets)
            {
                socket.Abort();
                socket.Dispose();
            }
        }
        lock (clients)
        {
            foreach (var client in clients)
            {
                client.Dispose();
            }
        }
        return ValueTask.CompletedTask;
    }

    private static async Task<string> ReadHeaderAsync(Stream stream, CancellationToken cancellationToken)
    {
        var bytes = new List<byte>();
        var one = new byte[1];
        while (true)
        {
            int read = await stream.ReadAsync(one, cancellationToken);
            if (read == 0)
            {
                throw new IOException("the client went away during the handshake");
            }
            bytes.Add(one[0]);
            int n = bytes.Count;
            if (n >= 4 && bytes[n - 4] == '\r' && bytes[n - 3] == '\n' && bytes[n - 2] == '\r' && bytes[n - 1] == '\n')
            {
                return Encoding.ASCII.GetString(bytes.ToArray());
            }
        }
    }
}
