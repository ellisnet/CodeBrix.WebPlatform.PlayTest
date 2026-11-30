using CodeBrix.WebPlatform.Core.Mapping;

namespace PlayTestSite.Api.Contracts;

/// <summary>What the sign-in form posts (<c>POST /api/auth/sign-in</c>).</summary>
[WireRequired]
public sealed class SignInRequest
{
    /// <summary>The user name (alice or bob; see <see cref="State.TestUsers"/>).</summary>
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
