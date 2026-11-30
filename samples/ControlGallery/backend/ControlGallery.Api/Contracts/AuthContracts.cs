using CodeBrix.WebPlatform.Core.Mapping;

namespace ControlGallery.Api.Contracts;

/// <summary>What the sign-in form posts (<c>POST /api/auth/sign-in</c>).</summary>
[WireRequired]
public sealed class SignInRequest
{
    /// <summary>The user name (alice or bob; see <see cref="State.GalleryUsers"/>).</summary>
    public string UserName { get; set; }

    /// <summary>The password.</summary>
    public string Password { get; set; }
}

/// <summary>The signed-in user, as the pages show it.</summary>
[WireRequired]
public sealed class SignedInUser
{
    /// <summary>The user name ("alice").</summary>
    public string UserName { get; set; }

    /// <summary>The name to show ("Alice Example").</summary>
    public string DisplayName { get; set; }
}

/// <summary>
/// Who is signed in, as every page asks when the application starts (<c>GET /api/auth/session</c>). It always answers
/// 200, so a visitor who is not signed in causes no failed request.
/// </summary>
[WireRequired]
public sealed class SessionInfo
{
    /// <summary>True when a user is signed in.</summary>
    public bool SignedIn { get; set; }

    /// <summary>The signed-in user, or null when nobody is.</summary>
    [WireOptional]
    public SignedInUser User { get; set; }
}
