using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.Backend.Problems;
using CodeBrix.WebPlatform.Core.Mapping;
using CodeBrix.WebPlatform.Core.Problems;
using ControlGallery.Api.Contracts;
using ControlGallery.Api.State;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace ControlGallery.Api.Controllers;

/// <summary>
/// The network page's endpoints: a fast JSON answer, an echo, a configurable delay, a failure (500), a missing
/// thing (404), an answer with distinctive headers, and a picture that arrives late (the slow page's resource).
/// </summary>
[ApiController]
[AllowAnonymous]
[Route("api/network")]
public sealed class NetworkController : ControllerBase
{
    /// <summary>The longest delay the delayed endpoints wait, in milliseconds.</summary>
    public const int MaximumDelayMs = 30000;

    /// <summary>The title of the 500 answer of <see cref="Fail"/>.</summary>
    public const string FailTitle = "The call failed on purpose.";

    /// <summary>The title of the 404 answer of <see cref="Missing"/>.</summary>
    public const string MissingTitle = "There is nothing at this address.";

    private readonly GalleryState state;

    /// <summary>Creates the controller.</summary>
    /// <param name="state">The backend's state.</param>
    public NetworkController(GalleryState state)
    {
        this.state = state;
    }

    /// <summary>A fast JSON answer.</summary>
    /// <returns>200 with the message "fast" and the call count.</returns>
    [HttpGet("fast")]
    [ProducesResponseType(typeof(FastAnswer), StatusCodes.Status200OK)]
    public IActionResult Fast()
    {
        Response.Headers.CacheControl = "no-store";
        return Ok(new FastAnswer { Message = "fast", Count = state.NextFast() });
    }

    /// <summary>Echoes the text it is sent.</summary>
    /// <param name="request">The text.</param>
    /// <returns>200 with the same text, its length and the echo count.</returns>
    [HttpPost("echo")]
    [ProducesResponseType(typeof(EchoAnswer), StatusCodes.Status200OK)]
    public IActionResult Echo([FromBody] EchoRequest request)
    {
        var text = request?.Text ?? "";
        var count = state.NoteEcho(text);
        return Ok(new EchoAnswer { Text = text, Length = text.Length, Count = count });
    }

    /// <summary>Answers after a delay.</summary>
    /// <param name="ms">The delay in milliseconds (clamped to 0..<see cref="MaximumDelayMs"/>).</param>
    /// <param name="cancellationToken">Ends the wait when the browser gives up.</param>
    /// <returns>200 with the delay used.</returns>
    [HttpGet("slow")]
    [ProducesResponseType(typeof(SlowAnswer), StatusCodes.Status200OK)]
    public async Task<IActionResult> Slow([FromQuery] int ms = 1000, CancellationToken cancellationToken = default)
    {
        var delay = Math.Clamp(ms, 0, MaximumDelayMs);
        await Task.Delay(delay, cancellationToken);
        return Ok(new SlowAnswer { DelayMs = delay });
    }

    /// <summary>Always fails with 500 and the standard problem body (code server_error).</summary>
    /// <remarks>
    /// The 204 declaration is never sent: the backend mapper needs every action to declare a success answer, and a
    /// 204 with no body gives the generated client a function that returns nothing on success.
    /// </remarks>
    /// <returns>500.</returns>
    [HttpGet("fail")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public IActionResult Fail()
        => new ApiProblemResult(new ApiProblem
        {
            Title = FailTitle,
            Status = StatusCodes.Status500InternalServerError,
            Code = ApiProblemCodes.ServerError,
        });

    /// <summary>Always answers 404 with the standard problem body (code not_found).</summary>
    /// <remarks>
    /// The 204 declaration is never sent: the backend mapper needs every action to declare a success answer (see
    /// <see cref="Fail"/>).
    /// </remarks>
    /// <returns>404.</returns>
    [HttpGet("missing")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public IActionResult Missing() => new ApiProblemResult(ApiProblems.NotFound(MissingTitle));

    /// <summary>
    /// An answer with distinctive headers: <c>X-Gallery-Demo: headers</c>, <c>X-Gallery-Request-Id: n</c>
    /// (the call count) and <c>Cache-Control: no-store</c>.
    /// </summary>
    /// <returns>200 with the header names and the request id.</returns>
    [HttpGet("headers")]
    [ProducesResponseType(typeof(HeadersAnswer), StatusCodes.Status200OK)]
    public IActionResult Headers()
    {
        var id = state.NextHeaders();
        Response.Headers["X-Gallery-Demo"] = "headers";
        Response.Headers["X-Gallery-Request-Id"] = id.ToString(CultureInfo.InvariantCulture);
        Response.Headers.CacheControl = "no-store";
        return Ok(new HeadersAnswer
        {
            HeaderNames = new List<string> { "X-Gallery-Demo", "X-Gallery-Request-Id", "Cache-Control" },
            RequestId = id,
        });
    }

    /// <summary>The gallery's picture (an SVG), answered after a delay: the resource the slow page waits for.</summary>
    /// <param name="ms">The delay in milliseconds (clamped to 0..<see cref="MaximumDelayMs"/>).</param>
    /// <param name="cancellationToken">Ends the wait when the browser gives up.</param>
    /// <returns>200 image/svg+xml, never stored.</returns>
    [HttpGet("slow-picture.svg")]
    [WireFile]
    public async Task<IActionResult> SlowPicture([FromQuery] int ms = 1500, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Math.Clamp(ms, 0, MaximumDelayMs), cancellationToken);
        Response.Headers.CacheControl = "no-store";
        return File(Encoding.UTF8.GetBytes(GalleryPicture.Svg), "image/svg+xml");
    }
}
