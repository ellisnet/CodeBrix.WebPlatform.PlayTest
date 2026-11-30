using CodeBrix.WebPlatform.Core.Mapping;
using ControlGallery.Api.State;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace ControlGallery.Api.Controllers;

/// <summary>
/// The test hooks for a test that does not run the backend in its own process: read the backend's state, and clear
/// it between tests. Not part of the generated frontend code ([WireIgnore]): the pages never call it. The POST needs
/// the request marker like every state-changing request: <c>X-Requested-With: ControlGallery</c>.
/// </summary>
[ApiController]
[AllowAnonymous]
[WireIgnore]
[Route("api/test")]
public sealed class TestHooksController : ControllerBase
{
    private readonly GalleryState state;

    /// <summary>Creates the controller.</summary>
    /// <param name="state">The backend's state.</param>
    public TestHooksController(GalleryState state)
    {
        this.state = state;
    }

    /// <summary>Everything the backend remembers.</summary>
    /// <returns>200 with a copy of <see cref="GalleryState"/>.</returns>
    [HttpGet("state")]
    [ProducesResponseType(typeof(GalleryStateSnapshot), StatusCodes.Status200OK)]
    public IActionResult GetState()
    {
        Response.Headers.CacheControl = "no-store";
        return Ok(state.Snapshot());
    }

    /// <summary>Forgets everything the backend remembers (<see cref="GalleryState.Reset"/>).</summary>
    /// <returns>204.</returns>
    [HttpPost("reset")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public IActionResult Reset()
    {
        state.Reset();
        return NoContent();
    }
}
