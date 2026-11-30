using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Protocols;

namespace CodeBrix.WebPlatform.PlayTest.Network;

/// <summary>
/// <see cref="IRoute"/>: one paused request handed to the route handlers. Each handler must fulfil, abort, continue or
/// fall back the request; fulfil, abort and continue release it (exactly once), fall back passes it to the next
/// handler. The rules (which options win, the content type and length of a fulfilled answer, the abort codes) follow
/// the familiar API's documented behaviour.
/// </summary>
// The fulfil normalisation follows Route.cs of playwright-dotnet v1.65.1 (see THIRD-PARTY-NOTICES.txt); no code is copied.
internal sealed class RouteImpl : IRoute
{
    /// <summary>The abort codes the familiar API documents (<see cref="RequestAbortErrorCode"/>).</summary>
    internal static readonly HashSet<string> ErrorCodes = new HashSet<string>(StringComparer.Ordinal)
    {
        RequestAbortErrorCode.Aborted, RequestAbortErrorCode.AccessDenied, RequestAbortErrorCode.AddressUnreachable,
        RequestAbortErrorCode.BlockedByClient, RequestAbortErrorCode.BlockedByResponse, RequestAbortErrorCode.ConnectionAborted,
        RequestAbortErrorCode.ConnectionClosed, RequestAbortErrorCode.ConnectionFailed, RequestAbortErrorCode.ConnectionRefused,
        RequestAbortErrorCode.ConnectionReset, RequestAbortErrorCode.InternetDisconnected, RequestAbortErrorCode.NameNotResolved,
        RequestAbortErrorCode.TimedOut, RequestAbortErrorCode.Failed,
    };

    private readonly object gate = new object();
    private readonly BackendInterception interception;
    private TaskCompletionSource<bool> handling;
    private int released;

    /// <summary>Wraps a paused request.</summary>
    /// <param name="request">The request.</param>
    /// <param name="interception">The back end's handle of the pause.</param>
    public RouteImpl(RequestImpl request, BackendInterception interception)
    {
        RequestImpl = request;
        this.interception = interception;
    }

    /// <summary>The request.</summary>
    internal RequestImpl RequestImpl { get; }

    /// <summary>True once the request was fulfilled, aborted or continued.</summary>
    internal bool IsReleased => Volatile.Read(ref released) != 0;

    /// <inheritdoc/>
    public IRequest Request => RequestImpl;

    /// <inheritdoc/>
    public async Task AbortAsync(string errorCode = default)
    {
        var code = string.IsNullOrEmpty(errorCode) ? RequestAbortErrorCode.Failed : errorCode;
        if (!ErrorCodes.Contains(code))
        {
            throw new PlayTestException("Unknown error code: " + code);
        }
        await ReleaseAsync("route.abort " + code, () => Backend.AbortInterceptedAsync(interception, code, CancellationToken.None)).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task ContinueAsync(RouteContinueOptions options = default)
    {
        CheckNotHandled();
        RequestImpl.ApplyOverrides(options?.Url, options?.Method, options?.Headers, options?.PostData);
        await ReleaseAsync("route.continue", () => Backend.ContinueInterceptedAsync(interception, RequestImpl.Overrides(), CancellationToken.None)).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public Task FallbackAsync(RouteFallbackOptions options = default)
    {
        CheckNotHandled();
        RequestImpl.ApplyOverrides(options?.Url, options?.Method, options?.Headers, options?.PostData);
        ReportHandled(false);
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public async Task FulfillAsync(RouteFulfillOptions options = default)
    {
        CheckNotHandled();
        var (status, headers, body) = Normalize(options ?? new RouteFulfillOptions());
        await ReleaseAsync("route.fulfill " + status.ToString(CultureInfo.InvariantCulture), async () =>
        {
            RequestImpl.FulfilledBody = body;
            await Backend.FulfillInterceptedAsync(interception, status, headers, body, CancellationToken.None).ConfigureAwait(false);
        }).ConfigureAwait(false);
    }

    /// <summary>Starts one handler's turn: completes with true when the handler released the request, false when it fell back.</summary>
    /// <returns>The turn's outcome.</returns>
    internal Task<bool> StartHandling()
    {
        lock (gate)
        {
            handling = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            return handling.Task;
        }
    }

    /// <summary>After every handler fell back (or none matched): the request goes on, with the changes the handlers passed.</summary>
    /// <returns>The work.</returns>
    internal async Task ContinueAfterChainAsync()
    {
        if (Interlocked.Exchange(ref released, 1) != 0)
        {
            return;
        }
        try
        {
            await Backend.ContinueInterceptedAsync(interception, RequestImpl.Overrides(), CancellationToken.None).ConfigureAwait(false);
        }
        catch (PlayTestException) when (RequestImpl.PageImpl.IsClosed)
        {
            // The page went away meanwhile.
        }
    }

    /// <summary>The page or context closed: the handler that waits is let go.</summary>
    internal void Abandon()
    {
        lock (gate)
        {
            handling?.TrySetResult(true);
        }
    }

    /// <summary>The familiar fulfil rules: one body source, the content type and length, lower-case header names, status 200 by default.</summary>
    /// <param name="options">The options.</param>
    /// <returns>The status, headers and body.</returns>
    internal static (int Status, IReadOnlyList<KeyValuePair<string, string>> Headers, byte[] Body) Normalize(RouteFulfillOptions options)
    {
        var body = options.Body;
        if (options.Json != null)
        {
            if (options.Body != null || options.BodyBytes != null || options.Path != null)
            {
                throw new ArgumentException("Give the fulfilled body only one way: Json, or one of Body, BodyBytes and Path.");
            }
            body = JsonSerializer.Serialize(options.Json);
        }
        byte[] bytes;
        if (!string.IsNullOrEmpty(options.Path))
        {
            bytes = File.ReadAllBytes(options.Path);
        }
        else if (!string.IsNullOrEmpty(body))
        {
            bytes = Encoding.UTF8.GetBytes(body);
        }
        else
        {
            bytes = options.BodyBytes ?? Array.Empty<byte>();
        }
        var headers = new List<KeyValuePair<string, string>>();
        void Set(string name, string value)
        {
            headers.RemoveAll(h => h.Key == name);
            headers.Add(new KeyValuePair<string, string>(name, value));
        }
        foreach (var header in options.Headers ?? Array.Empty<KeyValuePair<string, string>>())
        {
            Set(header.Key.ToLowerInvariant(), header.Value);
        }
        if (!string.IsNullOrEmpty(options.ContentType))
        {
            Set("content-type", options.ContentType);
        }
        else if (options.Json != null)
        {
            Set("content-type", "application/json");
        }
        else if (!string.IsNullOrEmpty(options.Path))
        {
            Set("content-type", MimeTypes.Of(options.Path));
        }
        if (bytes.Length > 0 && !headers.Exists(h => h.Key == "content-length"))
        {
            Set("content-length", bytes.Length.ToString(CultureInfo.InvariantCulture));
        }
        return (options.Status ?? 200, headers, bytes);
    }

    private IBrowserBackend Backend => RequestImpl.PageImpl.Backend;

    private void CheckNotHandled()
    {
        lock (gate)
        {
            if (handling == null || handling.Task.IsCompleted)
            {
                throw new PlayTestException("Route is already handled!");
            }
        }
    }

    private void ReportHandled(bool releasedRequest)
    {
        TaskCompletionSource<bool> turn;
        lock (gate)
        {
            turn = handling;
            handling = null;
        }
        turn?.TrySetResult(releasedRequest);
    }

    private async Task ReleaseAsync(string what, Func<Task> release)
    {
        CheckNotHandled();
        if (Interlocked.Exchange(ref released, 1) != 0)
        {
            throw new PlayTestException("Route is already handled!");
        }
        RequestImpl.PageImpl.ContextImpl.Events.Record(Engine.EventKind.Network, what, RequestImpl.Url, RequestImpl.PageImpl.Label);
        try
        {
            await release().ConfigureAwait(false);
        }
        catch (PlayTestException) when (RequestImpl.PageImpl.IsClosed)
        {
            // The page went away meanwhile: nothing is waiting for the request any more.
        }
        finally
        {
            ReportHandled(true);
        }
    }
}

/// <summary>The content type of a file a route answers with, from its extension.</summary>
internal static class MimeTypes
{
    private static readonly Dictionary<string, string> ByExtension = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        [".html"] = "text/html",
        [".htm"] = "text/html",
        [".css"] = "text/css",
        [".js"] = "application/javascript",
        [".mjs"] = "application/javascript",
        [".json"] = "application/json",
        [".txt"] = "text/plain",
        [".csv"] = "text/csv",
        [".xml"] = "application/xml",
        [".svg"] = "image/svg+xml",
        [".png"] = "image/png",
        [".jpg"] = "image/jpeg",
        [".jpeg"] = "image/jpeg",
        [".gif"] = "image/gif",
        [".webp"] = "image/webp",
        [".avif"] = "image/avif",
        [".ico"] = "image/x-icon",
        [".wasm"] = "application/wasm",
        [".pdf"] = "application/pdf",
        [".woff"] = "font/woff",
        [".woff2"] = "font/woff2",
        [".ttf"] = "font/ttf",
        [".otf"] = "font/otf",
        [".mp3"] = "audio/mpeg",
        [".wav"] = "audio/wav",
        [".ogg"] = "audio/ogg",
        [".mp4"] = "video/mp4",
        [".webm"] = "video/webm",
    };

    /// <summary>The content type of a path; application/octet-stream for an unknown extension.</summary>
    /// <param name="path">The path.</param>
    /// <returns>The content type.</returns>
    public static string Of(string path)
        => ByExtension.TryGetValue(Path.GetExtension(path) ?? "", out var type) ? type : "application/octet-stream";
}
