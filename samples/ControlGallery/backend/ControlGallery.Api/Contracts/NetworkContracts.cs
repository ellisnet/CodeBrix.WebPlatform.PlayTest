using System.Collections.Generic;
using CodeBrix.WebPlatform.Core.Mapping;

namespace ControlGallery.Api.Contracts;

/// <summary>The answer of the fast JSON endpoint (<c>GET /api/network/fast</c>).</summary>
[WireRequired]
public sealed class FastAnswer
{
    /// <summary>Always "fast".</summary>
    public string Message { get; set; }

    /// <summary>How many times the endpoint has been called since the start (or the last reset), this call included.</summary>
    public int Count { get; set; }
}

/// <summary>What the page sends to the echo endpoint (<c>POST /api/network/echo</c>).</summary>
[WireRequired]
public sealed class EchoRequest
{
    /// <summary>The text to echo.</summary>
    public string Text { get; set; }
}

/// <summary>The echo endpoint's answer.</summary>
[WireRequired]
public sealed class EchoAnswer
{
    /// <summary>The text that was sent, unchanged.</summary>
    public string Text { get; set; }

    /// <summary>The number of characters in the text.</summary>
    public int Length { get; set; }

    /// <summary>How many echo requests the backend has received since the start (or the last reset).</summary>
    public int Count { get; set; }
}

/// <summary>The answer of the delayed endpoint (<c>GET /api/network/slow?ms=</c>).</summary>
[WireRequired]
public sealed class SlowAnswer
{
    /// <summary>The delay asked for, in milliseconds (after clamping to 0..30000).</summary>
    public int DelayMs { get; set; }
}

/// <summary>The answer of the endpoint with distinctive response headers (<c>GET /api/network/headers</c>).</summary>
[WireRequired]
public sealed class HeadersAnswer
{
    /// <summary>The names of the distinctive headers the answer carries, in the order they were set.</summary>
    public List<string> HeaderNames { get; set; }

    /// <summary>The value of the <c>X-Gallery-Request-Id</c> header of this answer.</summary>
    public int RequestId { get; set; }
}
