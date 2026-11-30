using System;
using System.Collections.Generic;
using CodeBrix.WebPlatform.Core.Mapping;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using PlayTestSite.Api.State;

namespace PlayTestSite.Api.Controllers;

/// <summary>
/// The test hooks for a test that does not run the backend in its own process: read the backend's state, and clear
/// it between tests; and two network hooks for the library's network tests: the request headers the backend received,
/// and a redirect. Not part of the generated frontend code ([WireIgnore]): the pages never call it. The POST needs
/// the request marker like every state-changing request: <c>X-Requested-With: PlayTestSite</c>.
/// </summary>
[ApiController]
[AllowAnonymous]
[WireIgnore]
[Route("api/test")]
public sealed class TestController : ControllerBase
{
    private readonly SiteState state;

    /// <summary>Creates the controller.</summary>
    /// <param name="state">The backend's state.</param>
    public TestController(SiteState state)
    {
        this.state = state;
    }

    /// <summary>Everything the backend remembers.</summary>
    /// <returns>200 with a copy of <see cref="SiteState"/>.</returns>
    [HttpGet("state")]
    [ProducesResponseType(typeof(SiteStateSnapshot), StatusCodes.Status200OK)]
    public IActionResult GetState()
    {
        Response.Headers.CacheControl = "no-store";
        return Ok(state.Snapshot());
    }

    /// <summary>Forgets everything the backend remembers (<see cref="SiteState.Reset"/>).</summary>
    /// <returns>204.</returns>
    [HttpPost("reset")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public IActionResult Reset()
    {
        state.Reset();
        return NoContent();
    }

    /// <summary>The headers of this request as the backend received them (names in lower case, repeated values joined with ", ").</summary>
    /// <returns>200 with a JSON object of the headers.</returns>
    [HttpGet("request-headers")]
    [ProducesResponseType(typeof(Dictionary<string, string>), StatusCodes.Status200OK)]
    public IActionResult RequestHeaders()
    {
        var headers = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var header in Request.Headers)
        {
            headers[header.Key.ToLowerInvariant()] = string.Join(", ", (IEnumerable<string>)header.Value);
        }
        Response.Headers.CacheControl = "no-store";
        return Ok(headers);
    }

    /// <summary>A redirect (302) to an address of this site.</summary>
    /// <param name="to">The path to go to; it must start with one "/" (only this site's addresses).</param>
    /// <returns>302 with the Location, or 400 for any other target.</returns>
    [HttpGet("redirect")]
    [ProducesResponseType(StatusCodes.Status302Found)]
    public IActionResult RedirectTo([FromQuery] string to = "/api/network/fast")
    {
        if (string.IsNullOrEmpty(to) || !to.StartsWith('/') || to.StartsWith("//", StringComparison.Ordinal))
        {
            return BadRequest();
        }
        Response.Headers.CacheControl = "no-store";
        return Redirect(to);
    }
}
