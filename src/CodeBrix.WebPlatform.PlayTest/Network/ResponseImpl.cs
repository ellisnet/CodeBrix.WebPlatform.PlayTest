using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Protocols;

namespace CodeBrix.WebPlatform.PlayTest.Network;

/// <summary>
/// <see cref="IResponse"/>: the response to a request, read from the protocol's network events: status, its text,
/// URL, headers (as known when it started, and as they arrived where the browser reports both), and the body, read
/// from the browser once the request has finished (or the body a route answered with).
/// </summary>
internal sealed class ResponseImpl : IResponse
{
    private readonly BackendResponse response;
    private readonly HeaderList provisional;
    private readonly TaskCompletionSource<HeaderList> rawHeaders = new TaskCompletionSource<HeaderList>(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly object gate = new object();
    private Task<byte[]> body;

    /// <summary>Wraps a response.</summary>
    /// <param name="request">The request it answers.</param>
    /// <param name="response">The back end's report.</param>
    /// <param name="hasExtraHeaders">True when the headers as they arrived are reported separately (Chromium); false when the report's headers are final.</param>
    public ResponseImpl(RequestImpl request, BackendResponse response, bool hasExtraHeaders)
    {
        RequestImpl = request;
        this.response = response;
        provisional = new HeaderList(response.Headers);
        if (!hasExtraHeaders)
        {
            rawHeaders.TrySetResult(provisional);
        }
    }

    /// <summary>The request.</summary>
    internal RequestImpl RequestImpl { get; }

    /// <summary>True once the headers as they arrived are known.</summary>
    internal bool HasRawHeaders => rawHeaders.Task.IsCompleted;

    /// <inheritdoc/>
    public int Status => response.Status;

    /// <inheritdoc/>
    public string StatusText => response.StatusText;

    /// <inheritdoc/>
    public bool Ok => Status == 0 || (Status >= 200 && Status <= 299);

    /// <inheritdoc/>
    public string Url => response.Url ?? RequestImpl.Url;

    /// <inheritdoc/>
    public Dictionary<string, string> Headers => provisional.ToDictionary();

    /// <inheritdoc/>
    public IRequest Request => RequestImpl;

    /// <inheritdoc/>
    public async Task<Dictionary<string, string>> AllHeadersAsync() => (await rawHeaders.Task.ConfigureAwait(false)).ToDictionary();

    /// <inheritdoc/>
    public async Task<IReadOnlyList<Header>> HeadersArrayAsync() => (await rawHeaders.Task.ConfigureAwait(false)).Entries;

    /// <inheritdoc/>
    public async Task<string> HeaderValueAsync(string name) => (await rawHeaders.Task.ConfigureAwait(false)).Get(name);

    /// <inheritdoc/>
    public async Task<IReadOnlyList<string>> HeaderValuesAsync(string name) => (await rawHeaders.Task.ConfigureAwait(false)).GetAll(name);

    /// <inheritdoc/>
    public Task<byte[]> BodyAsync()
    {
        lock (gate)
        {
            body ??= ReadBodyAsync();
            return body;
        }
    }

    /// <inheritdoc/>
    public async Task<string> TextAsync() => Encoding.UTF8.GetString(await BodyAsync().ConfigureAwait(false));

    /// <inheritdoc/>
    public async Task<JsonElement?> JsonAsync()
    {
        var bytes = await BodyAsync().ConfigureAwait(false);
        using var document = JsonDocument.Parse(bytes);
        return document.RootElement.Clone();
    }

    /// <inheritdoc/>
    public async Task<T> JsonAsync<T>() => JsonSerializer.Deserialize<T>(await BodyAsync().ConfigureAwait(false));

    /// <inheritdoc/>
    public Task<string> FinishedAsync() => RequestImpl.Ended;

    /// <inheritdoc/>
    public override string ToString() => Status + " " + Url;

    /// <summary>The headers as they arrived were reported.</summary>
    /// <param name="headers">The headers.</param>
    internal void SetRawHeaders(IReadOnlyList<KeyValuePair<string, string>> headers) => rawHeaders.TrySetResult(new HeaderList(headers));

    /// <summary>No separate header report will come: the provisional headers are final.</summary>
    internal void UseProvisionalHeaders() => rawHeaders.TrySetResult(provisional);

    private async Task<byte[]> ReadBodyAsync()
    {
        // The body is complete only once the request has finished.
        var failure = await RequestImpl.Ended.ConfigureAwait(false);
        if (failure != null)
        {
            throw new PlayTestException("The response body is unavailable: the request failed (" + failure + ").");
        }
        if (RequestImpl.RedirectedToImpl != null || (Status >= 300 && Status <= 399 && provisional.Get("location") != null))
        {
            throw new PlayTestException("Response body is unavailable for redirect responses");
        }
        if (RequestImpl.FulfilledBody != null)
        {
            return RequestImpl.FulfilledBody;
        }
        var page = RequestImpl.PageImpl;
        if (page.IsClosed)
        {
            throw new PlayTestException("The response body is unavailable: the page has been closed.");
        }
        return await page.Backend.GetResponseBodyAsync(page.BackendPage, RequestImpl.Id, CancellationToken.None).ConfigureAwait(false);
    }
}
