using System;
using System.Collections.Generic;
using ControlGallery.Api.Contracts;

namespace ControlGallery.Api.State;

/// <summary>
/// The fixed test users of the site. They are not secrets: the passwords are documented in MAINTAINER-README.txt
/// so that tests can sign in.
/// </summary>
public static class GalleryUsers
{
    /// <summary>The first test user's name.</summary>
    public const string Alice = "alice";

    /// <summary>The first test user's password.</summary>
    public const string AlicePassword = "alice-password";

    /// <summary>The second test user's name.</summary>
    public const string Bob = "bob";

    /// <summary>The second test user's password.</summary>
    public const string BobPassword = "bob-password";

    private static readonly Dictionary<string, (string Password, string DisplayName)> Users =
        new Dictionary<string, (string Password, string DisplayName)>(StringComparer.Ordinal)
        {
            [Alice] = (AlicePassword, "Alice Example"),
            [Bob] = (BobPassword, "Bob Example"),
        };

    /// <summary>Checks a user name and password (both exact, case-sensitive).</summary>
    /// <param name="userName">The user name.</param>
    /// <param name="password">The password.</param>
    /// <returns>The user when both match; otherwise null.</returns>
    public static SignedInUser Check(string userName, string password)
    {
        if (userName == null || password == null || !Users.TryGetValue(userName, out var user) || user.Password != password)
        {
            return null;
        }

        return new SignedInUser { UserName = userName, DisplayName = user.DisplayName };
    }

    /// <summary>The user of a known name.</summary>
    /// <param name="userName">The user name.</param>
    /// <returns>The user, or null when there is no such test user.</returns>
    public static SignedInUser Find(string userName)
    {
        if (userName == null || !Users.TryGetValue(userName, out var user))
        {
            return null;
        }

        return new SignedInUser { UserName = userName, DisplayName = user.DisplayName };
    }
}
