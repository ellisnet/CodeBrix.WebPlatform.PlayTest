using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Support;

/// <summary>
/// A throwaway protocol-smoke HTTP listener for the phase 2 gate: one plain HTML document with a
/// title and no script, on a dynamic loopback port. It is NOT the fixture site (the real fixture is a
/// WebPlatform application, used from phase 3 on). <c>/hang</c> accepts the request and never
/// answers, to keep a navigation pending; everything else but <c>/</c> is 404.
/// </summary>
internal sealed class SmokeSite : IDisposable
{
    /// <summary>The title of the smoke page.</summary>
    public const string Title = "PlayTest protocol smoke";

    private const string Page = "<!DOCTYPE html>\n<html lang=\"en\">\n<head>\n<meta charset=\"utf-8\">\n<title>  PlayTest   protocol\n smoke </title>\n</head>\n<body>\n<p>Protocol smoke page.</p>\n</body>\n</html>\n";

    private readonly TcpListener listener;
    private readonly CancellationTokenSource stop = new CancellationTokenSource();
    private readonly List<TcpClient> held = new List<TcpClient>();
    private readonly Task acceptLoop;

    private SmokeSite()
    {
        listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        acceptLoop = Task.Run(AcceptLoopAsync);
    }

    /// <summary>The page's address.</summary>
    public string Url => "http://127.0.0.1:" + ((IPEndPoint)listener.LocalEndpoint).Port + "/";

    /// <summary>An address that never answers.</summary>
    public string HangingUrl => Url + "hang";

    /// <summary>Starts the listener.</summary>
    public static SmokeSite Start() => new SmokeSite();

    /// <summary>A loopback address on which nothing listens (connection refused).</summary>
    public static string RefusedUrl()
    {
        var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        int port = ((IPEndPoint)probe.LocalEndpoint).Port;
        probe.Stop();
        return "http://127.0.0.1:" + port + "/";
    }

    /// <summary>Stops the listener and drops held connections.</summary>
    public void Dispose()
    {
        stop.Cancel();
        listener.Stop();
        lock (held)
        {
            foreach (var client in held)
            {
                client.Dispose();
            }
        }
        try
        {
            acceptLoop.Wait(2000);
        }
        catch (AggregateException)
        {
        }
    }

    private async Task AcceptLoopAsync()
    {
        while (!stop.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = await listener.AcceptTcpClientAsync(stop.Token);
            }
            catch (Exception ex) when (ex is OperationCanceledException || ex is SocketException || ex is ObjectDisposedException)
            {
                return;
            }
            _ = Task.Run(() => ServeAsync(client));
        }
    }

    private async Task ServeAsync(TcpClient client)
    {
        try
        {
            var stream = client.GetStream();
            var request = await ReadRequestLineAsync(stream);
            var path = request.Split(' ').Length > 1 ? request.Split(' ')[1] : "/";
            if (path == "/hang")
            {
                lock (held)
                {
                    held.Add(client);
                }
                return;
            }
            string status = path == "/" ? "200 OK" : "404 Not Found";
            var body = path == "/" ? Encoding.UTF8.GetBytes(Page) : Encoding.UTF8.GetBytes("not found");
            var head = "HTTP/1.1 " + status + "\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: " + body.Length + "\r\nCache-Control: no-store\r\nConnection: close\r\n\r\n";
            await stream.WriteAsync(Encoding.ASCII.GetBytes(head), stop.Token);
            await stream.WriteAsync(body, stop.Token);
            await stream.FlushAsync(stop.Token);
            client.Dispose();
        }
        catch (Exception ex) when (ex is IOException || ex is OperationCanceledException || ex is ObjectDisposedException || ex is SocketException)
        {
            client.Dispose();
        }
    }

    private async Task<string> ReadRequestLineAsync(Stream stream)
    {
        var bytes = new List<byte>();
        var one = new byte[1];
        string firstLine = null;
        while (true)
        {
            int read = await stream.ReadAsync(one, stop.Token);
            if (read == 0)
            {
                return firstLine ?? "";
            }
            bytes.Add(one[0]);
            int n = bytes.Count;
            if (firstLine == null && n >= 2 && bytes[n - 2] == '\r' && bytes[n - 1] == '\n')
            {
                firstLine = Encoding.ASCII.GetString(bytes.ToArray(), 0, n - 2);
            }
            if (n >= 4 && bytes[n - 4] == '\r' && bytes[n - 3] == '\n' && bytes[n - 2] == '\r' && bytes[n - 1] == '\n')
            {
                return firstLine ?? "";
            }
        }
    }
}
