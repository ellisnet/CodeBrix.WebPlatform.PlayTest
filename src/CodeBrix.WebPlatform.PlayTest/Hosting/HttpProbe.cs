using System;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace CodeBrix.WebPlatform.PlayTest.Hosting;

/// <summary>Small network helpers of the launch layer: free loopback ports, "does this address answer", address forms.</summary>
internal static class HttpProbe
{
    private static readonly HttpClient Client = new HttpClient(new SocketsHttpHandler
    {
        AllowAutoRedirect = false,
        UseProxy = false,
        UseCookies = false,
        ConnectTimeout = TimeSpan.FromSeconds(2),
    })
    {
        Timeout = TimeSpan.FromSeconds(5),
    };

    /// <summary>A loopback port that is free now (the system picks it). Another program may take it before it is used.</summary>
    /// <returns>The port.</returns>
    public static int FreeLoopbackPort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        try
        {
            return ((IPEndPoint)listener.LocalEndpoint).Port;
        }
        finally
        {
            listener.Stop();
        }
    }

    /// <summary>True when a TCP connection to the address's host and port succeeds now.</summary>
    /// <param name="address">The address.</param>
    /// <returns>True when something listens there.</returns>
    public static async Task<bool> IsListeningAsync(Uri address)
    {
        using var client = new TcpClient(address.HostNameType == UriHostNameType.IPv6 ? AddressFamily.InterNetworkV6 : AddressFamily.InterNetwork);
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(2));
        try
        {
            await client.ConnectAsync(address.DnsSafeHost, address.Port, limit.Token).ConfigureAwait(false);
            return true;
        }
        catch (Exception ex) when (ex is SocketException || ex is OperationCanceledException)
        {
            return false;
        }
    }

    /// <summary>True when an HTTP GET of the address gets any answer (whatever its status).</summary>
    /// <param name="address">The address.</param>
    /// <returns>True when it answered.</returns>
    public static async Task<bool> AnswersAsync(Uri address)
    {
        try
        {
            using var response = await Client.GetAsync(address, HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(false);
            return true;
        }
        catch (Exception ex) when (ex is HttpRequestException || ex is TaskCanceledException || ex is IOException || ex is SocketException)
        {
            return false;
        }
    }

    /// <summary>Waits until the address answers an HTTP GET.</summary>
    /// <param name="address">The address.</param>
    /// <param name="timeout">How long to try.</param>
    /// <param name="stillWorthWaiting">Asked before every try; false ends the wait at once (for example: the program exited).</param>
    /// <returns>True when it answered in time; false on timeout or when <paramref name="stillWorthWaiting"/> said no.</returns>
    public static async Task<bool> WaitUntilAnswersAsync(Uri address, TimeSpan timeout, Func<bool> stillWorthWaiting)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (true)
        {
            if (stillWorthWaiting != null && !stillWorthWaiting())
            {
                return false;
            }
            if (await AnswersAsync(address).ConfigureAwait(false))
            {
                return true;
            }
            if (DateTime.UtcNow >= deadline)
            {
                return false;
            }
            await Task.Delay(100).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// The base address form of a URL: absolute http or https, the path ending in '/', no query or fragment.
    /// </summary>
    /// <param name="url">The URL.</param>
    /// <param name="parameterName">The parameter, for the exception.</param>
    /// <returns>The address.</returns>
    /// <exception cref="ArgumentException">Not an absolute http or https URL.</exception>
    public static Uri ToBaseAddress(string url, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(url) || !Uri.TryCreate(url.Trim(), UriKind.Absolute, out var parsed)
            || (parsed.Scheme != Uri.UriSchemeHttp && parsed.Scheme != Uri.UriSchemeHttps))
        {
            throw new ArgumentException("Give the site's address as an absolute http or https URL, such as http://127.0.0.1:5000/ (received '"
                                        + url + "').", parameterName);
        }
        var builder = new UriBuilder(parsed) { Query = "", Fragment = "" };
        if (!builder.Path.EndsWith('/'))
        {
            builder.Path += "/";
        }
        return builder.Uri;
    }

    /// <summary>The loopback address of a port: http://127.0.0.1:port/.</summary>
    /// <param name="port">The port.</param>
    /// <returns>The address.</returns>
    public static Uri LoopbackAddress(int port) => new Uri("http://127.0.0.1:" + port.ToString(CultureInfo.InvariantCulture) + "/");
}
