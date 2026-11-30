using System.Collections.Generic;
using System.Security.Claims;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.Backend.Problems;
using CodeBrix.WebPlatform.Core.Mapping;
using CodeBrix.WebPlatform.Core.Problems;
using ControlGallery.Api.Contracts;
using ControlGallery.Api.State;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace ControlGallery.Api.Controllers;

/// <summary>
/// Sign-in with the gallery's two demonstration users (<see cref="GalleryUsers"/>), a cookie session (ASP.NET Core's
/// cookie authentication, cookie <see cref="SessionCookieName"/>, HttpOnly, SameSite=Strict, path /api), sign-out,
/// who is signed in, and the session refresh the platform's client calls when an endpoint that needs sign-in answers
/// 401.
/// </summary>
[ApiController]
[Route("api/auth")]
public sealed class AuthController : ControllerBase
{
    /// <summary>The name of the session cookie.</summary>
    public const string SessionCookieName = "gallery_session";

    /// <summary>The path the session cookie is scoped to (every API address, the hubs included).</summary>
    public const string SessionCookiePath = "/api";

    /// <summary>The title of the 401 answer to wrong credentials.</summary>
    public const string InvalidCredentialsTitle = "The user name or password is wrong.";

    private readonly GalleryState state;

    /// <summary>Creates the controller.</summary>
    /// <param name="state">The backend's state.</param>
    public AuthController(GalleryState state)
    {
        this.state = state;
    }

    /// <summary>Signs a test user in and sets the session cookie.</summary>
    /// <param name="request">The user name and password.</param>
    /// <returns>200 with the user; 401 invalid_credentials (with a body) for a wrong name or password.</returns>
    [HttpPost("sign-in")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(SignedInUser), StatusCodes.Status200OK)]
    public async Task<IActionResult> SignInUser([FromBody] SignInRequest request)
    {
        var user = GalleryUsers.Check(request?.UserName, request?.Password);
        if (user == null)
        {
            return new ApiProblemResult(new ApiProblem
            {
                Title = InvalidCredentialsTitle,
                Status = StatusCodes.Status401Unauthorized,
                Code = ApiProblemCodes.InvalidCredentials,
            });
        }

        var identity = new ClaimsIdentity(new List<Claim> { new Claim(ClaimTypes.Name, user.UserName) },
            CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identity));
        state.NoteSignIn(user.UserName);
        return Ok(user);
    }

    /// <summary>Signs out: the session cookie is removed.</summary>
    /// <returns>204.</returns>
    [HttpPost("sign-out")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> SignOutUser()
    {
        var name = User?.Identity?.IsAuthenticated == true ? User.Identity.Name : null;
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        state.NoteSignOut(name);
        return NoContent();
    }

    /// <summary>Who is signed in. Open to everyone: it answers 200 whether or not anybody is signed in.</summary>
    /// <returns>200 with the session.</returns>
    [HttpGet("session")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(SessionInfo), StatusCodes.Status200OK)]
    public IActionResult Session()
    {
        Response.Headers.CacheControl = "no-store";
        var user = User?.Identity?.IsAuthenticated == true ? GalleryUsers.Find(User.Identity.Name) : null;
        return Ok(new SessionInfo { SignedIn = user != null, User = user });
    }

    /// <summary>
    /// Renews the session: the cookie session needs no renewal, so this answers the signed-in user while the cookie
    /// is valid, and 401 with an empty body when it is not (the platform's client then ends the session).
    /// </summary>
    /// <returns>200 with the user, or 401 with an empty body.</returns>
    [HttpPost("refresh")]
    [AllowAnonymous]
    [WireSessionRefresh]
    [ProducesResponseType(typeof(SignedInUser), StatusCodes.Status200OK)]
    public IActionResult Refresh()
    {
        var user = User?.Identity?.IsAuthenticated == true ? GalleryUsers.Find(User.Identity.Name) : null;
        return user == null ? Unauthorized() : Ok(user);
    }
}
