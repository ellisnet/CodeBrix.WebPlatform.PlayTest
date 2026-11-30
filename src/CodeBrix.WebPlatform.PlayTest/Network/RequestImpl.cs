using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Web;
using CodeBrix.WebPlatform.PlayTest.Engine;
using CodeBrix.WebPlatform.PlayTest.Protocols;

namespace CodeBrix.WebPlatform.PlayTest.Network;

/// <summary>
/// <see cref="IRequest"/>: one network request of a page, made from the back end's report and updated as its
/// response, extra headers, end or failure arrive. The changes a route made with <see cref="IRoute.FallbackAsync"/> or
/// <see cref="IRoute.ContinueAsync"/> show in its URL, method, headers and body, as in the familiar API.
/// </summary>
internal sealed class RequestImpl : IRequest
{
    private readonly object gate = new object();
    private readonly TaskCompletionSource<ResponseImpl> responseArrived = new TaskCompletionSource<ResponseImpl>(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource<string> ended = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource<HeaderList> rawHeaders = new TaskCompletionSource<HeaderList>(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly HeaderList provisional;
    private ResponseImpl response;
    private string overrideUrl;
    private string overrideMethod;
    private IReadOnlyList<KeyValuePair<string, string>> overrideHeaders;
    private byte[] overridePostData;

    /// <summary>Creates the request.</summary>
    /// <param name="page">The page that sent it.</param>
    /// <param name="data">The back end's report.</param>
    /// <param name="redirectedFrom">The request this one follows a redirect of, or null.</param>
    public RequestImpl(PageImpl page, BackendRequest data, RequestImpl redirectedFrom)
    {
        PageImpl = page;
        Data = data;
        provisional = new HeaderList(data.Headers);
        if (data.HeadersAreFinal)
        {
            rawHeaders.TrySetResult(provisional);
        }
        if (redirectedFrom != null)
        {
            RedirectedFromImpl = redirectedFrom;
            redirectedFrom.RedirectedToImpl = this;
        }
    }

    /// <summary>The page.</summary>
    internal PageImpl PageImpl { get; }

    /// <summary>The back end's report.</summary>
    internal BackendRequest Data { get; }

    /// <summary>The request's protocol id.</summary>
    internal string Id => Data.Id;

    /// <summary>The request this one follows a redirect of, or null.</summary>
    internal RequestImpl RedirectedFromImpl { get; }

    /// <summary>The request this one was redirected to, or null.</summary>
    internal RequestImpl RedirectedToImpl { get; private set; }

    /// <summary>The body a route answered the request with, when it was fulfilled by the test; else null.</summary>
    internal byte[] FulfilledBody { get; set; }

    /// <summary>Completes with null when the request finished, or with the failure text when it failed.</summary>
    internal Task<string> Ended => ended.Task;

    /// <summary>True once the request finished or failed.</summary>
    internal bool HasEnded => ended.Task.IsCompleted;

    /// <summary>True once the headers the request was finally sent with are known.</summary>
    internal bool HasRawHeaders => rawHeaders.Task.IsCompleted;

    /// <inheritdoc/>
    public string Failure { get; private set; }

    /// <inheritdoc/>
    public Dictionary<string, string> Headers
    {
        get
        {
            var overridden = Volatile.Read(ref overrideHeaders);
            return overridden != null ? new HeaderList(overridden).ToDictionary() : provisional.ToDictionary();
        }
    }

    /// <inheritdoc/>
    public bool IsNavigationRequest => Data.NavigationId != null;

    /// <inheritdoc/>
    public string Method => string.IsNullOrEmpty(Volatile.Read(ref overrideMethod)) ? Data.Method : overrideMethod;

    /// <inheritdoc/>
    public string PostData
    {
        get
        {
            var buffer = PostDataBuffer;
            return buffer == null ? null : Encoding.UTF8.GetString(buffer);
        }
    }

    /// <inheritdoc/>
    public byte[] PostDataBuffer => Volatile.Read(ref overridePostData) ?? Data.PostData;

    /// <inheritdoc/>
    public IRequest RedirectedFrom => RedirectedFromImpl;

    /// <inheritdoc/>
    public IRequest RedirectedTo => RedirectedToImpl;

    /// <inheritdoc/>
    public string ResourceType => Data.ResourceType ?? "other";

    /// <inheritdoc/>
    public IResponse ExistingResponse
    {
        get
        {
            lock (gate)
            {
                return response;
            }
        }
    }

    /// <inheritdoc/>
    public string Url => string.IsNullOrEmpty(Volatile.Read(ref overrideUrl)) ? Data.Url : overrideUrl;

    /// <summary>The response, or null.</summary>
    internal ResponseImpl ResponseImpl
    {
        get
        {
            lock (gate)
            {
                return response;
            }
        }
    }

    /// <inheritdoc/>
    public async Task<Dictionary<string, string>> AllHeadersAsync() => (await ActualHeadersAsync().ConfigureAwait(false)).ToDictionary();

    /// <inheritdoc/>
    public async Task<IReadOnlyList<Header>> HeadersArrayAsync() => (await ActualHeadersAsync().ConfigureAwait(false)).Entries;

    /// <inheritdoc/>
    public async Task<string> HeaderValueAsync(string name) => (await ActualHeadersAsync().ConfigureAwait(false)).Get(name);

    /// <inheritdoc/>
    public JsonElement? PostDataJSON()
    {
        var text = PostData;
        if (text == null)
        {
            return null;
        }
        Headers.TryGetValue("content-type", out var contentType);
        if (contentType != null && contentType.Contains("application/x-www-form-urlencoded", StringComparison.OrdinalIgnoreCase))
        {
            // A form-encoded body is returned as an object of its fields (the last value of a repeated field).
            var fields = HttpUtility.ParseQueryString(text);
            var dictionary = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string key in fields.Keys)
            {
                if (key != null)
                {
                    dictionary[key] = fields[key];
                }
            }
            text = JsonSerializer.Serialize(dictionary);
        }
        using var document = JsonDocument.Parse(text);
        return document.RootElement.Clone();
    }

    /// <inheritdoc/>
    public async Task<IResponse> ResponseAsync() => await responseArrived.Task.ConfigureAwait(false);

    /// <inheritdoc/>
    public override string ToString() => Method + " " + Url;

    /// <summary>Applies the changes a route passed on (null members leave a value as it is).</summary>
    /// <param name="url">The new URL, or null.</param>
    /// <param name="method">The new method, or null.</param>
    /// <param name="headers">The new headers, or null.</param>
    /// <param name="postData">The new body, or null.</param>
    internal void ApplyOverrides(string url, string method, IEnumerable<KeyValuePair<string, string>> headers, byte[] postData)
    {
        if (!string.IsNullOrEmpty(url))
        {
            Volatile.Write(ref overrideUrl, url);
        }
        if (!string.IsNullOrEmpty(method))
        {
            Volatile.Write(ref overrideMethod, method);
        }
        if (headers != null)
        {
            Volatile.Write(ref overrideHeaders, (IReadOnlyList<KeyValuePair<string, string>>)new List<KeyValuePair<string, string>>(headers));
        }
        if (postData != null)
        {
            Volatile.Write(ref overridePostData, postData);
        }
    }

    /// <summary>The overrides to continue the request with, or null when a route changed nothing.</summary>
    /// <returns>The overrides.</returns>
    internal BackendRequestOverrides Overrides()
    {
        var url = Volatile.Read(ref overrideUrl);
        var method = Volatile.Read(ref overrideMethod);
        var headers = Volatile.Read(ref overrideHeaders);
        var postData = Volatile.Read(ref overridePostData);
        if (url == null && method == null && headers == null && postData == null)
        {
            return null;
        }
        return new BackendRequestOverrides { Url = url, Method = method, Headers = headers, PostData = postData };
    }

    /// <summary>The response arrived.</summary>
    /// <param name="arrived">The response.</param>
    internal void SetResponse(ResponseImpl arrived)
    {
        lock (gate)
        {
            response = arrived;
        }
        responseArrived.TrySetResult(arrived);
    }

    /// <summary>The headers the request was finally sent with arrived (Chromium's extra information).</summary>
    /// <param name="headers">The headers.</param>
    internal void SetRawHeaders(IReadOnlyList<KeyValuePair<string, string>> headers) => rawHeaders.TrySetResult(new HeaderList(headers));

    /// <summary>No extra header information will come: the provisional headers are the final ones.</summary>
    internal void UseProvisionalHeaders() => rawHeaders.TrySetResult(provisional);

    /// <summary>The request finished with its response.</summary>
    internal void Finish()
    {
        UseProvisionalHeaders();
        responseArrived.TrySetResult(null);
        ResponseImpl?.UseProvisionalHeaders();
        ended.TrySetResult(null);
    }

    /// <summary>The request failed.</summary>
    /// <param name="errorText">The browser's error text.</param>
    internal void Fail(string errorText)
    {
        Failure = errorText ?? "";
        UseProvisionalHeaders();
        responseArrived.TrySetResult(null);
        ResponseImpl?.UseProvisionalHeaders();
        ended.TrySetResult(Failure);
    }

    /// <summary>The page went away before the request ended: its waits end with the closed-target failure.</summary>
    /// <param name="error">The failure.</param>
    internal void Abandon(Exception error)
    {
        UseProvisionalHeaders();
        responseArrived.TrySetException(error);
        ResponseImpl?.UseProvisionalHeaders();
        ended.TrySetException(error);
        _ = responseArrived.Task.Exception;
        _ = ended.Task.Exception;
    }

    private Task<HeaderList> ActualHeadersAsync()
    {
        var overridden = Volatile.Read(ref overrideHeaders);
        return overridden != null ? Task.FromResult(new HeaderList(overridden)) : rawHeaders.Task;
    }
}
