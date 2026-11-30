using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace CodeBrix.WebPlatform.PlayTest.Browsers;

/// <summary>
/// Chromium's process-singleton folder: Chrome and Edge create <c>&lt;temp&gt;/com.google.Chrome.XXXXXX</c>
/// / <c>com.microsoft.Edge.XXXXXX</c> holding <c>SingletonSocket</c> and <c>SingletonCookie</c>, and
/// link the profile's own <c>SingletonSocket</c> / <c>SingletonCookie</c> to it. A clean close removes
/// it; a KILLED browser leaves it behind (proved in phase 1). Hundreds of such folders from
/// other sessions may exist: only the one THIS launch's profile points to, carrying the same cookie,
/// is ever removed.
/// </summary>
internal static class ChromiumSingleton
{
    private static readonly Regex NamePattern = new Regex(@"^\.?com\.(google\.Chrome|microsoft\.Edge)[A-Za-z.]*\.[A-Za-z0-9]{6,}$", RegexOptions.CultureInvariant);

    /// <summary>Reads the singleton folder and cookie from a profile's links; nulls when absent.</summary>
    /// <param name="profileDirectory">The launch's profile.</param>
    /// <returns>The folder and the cookie.</returns>
    public static (string Directory, string Cookie) Read(string profileDirectory)
    {
        string directory = null;
        var socketTarget = LinkTarget(Path.Combine(profileDirectory, "SingletonSocket"));
        if (socketTarget != null)
        {
            directory = Path.GetDirectoryName(socketTarget);
        }
        var cookie = LinkTarget(Path.Combine(profileDirectory, "SingletonCookie"));
        return (directory, cookie);
    }

    /// <summary>
    /// Removes the launch's singleton folder when it is provably ours: the name has Chromium's form,
    /// and its <c>SingletonCookie</c> link carries our cookie (or, when the cookie link is gone, it holds
    /// nothing but singleton entries and was created after the launch started).
    /// </summary>
    /// <param name="directory">The folder recorded for the launch (null: nothing to do).</param>
    /// <param name="expectedCookie">The cookie recorded from the profile.</param>
    /// <param name="launchedUtc">When the launch started.</param>
    /// <param name="outcome">What happened, for the teardown report.</param>
    /// <returns>True when the folder is gone (removed now or already).</returns>
    public static bool TryRemove(string directory, string expectedCookie, DateTimeOffset launchedUtc, out string outcome)
    {
        if (string.IsNullOrEmpty(directory))
        {
            outcome = "no singleton folder recorded";
            return true;
        }
        if (!Directory.Exists(directory))
        {
            outcome = "singleton folder already removed by the browser: " + directory;
            return true;
        }
        if (!NamePattern.IsMatch(Path.GetFileName(directory)))
        {
            outcome = "singleton folder LEFT (name not recognised, not touched): " + directory;
            return false;
        }
        var cookie = LinkTarget(Path.Combine(directory, "SingletonCookie"));
        bool ours;
        if (cookie != null)
        {
            ours = expectedCookie != null && string.Equals(cookie, expectedCookie, StringComparison.Ordinal);
        }
        else
        {
            bool onlySingletonEntries = Directory.EnumerateFileSystemEntries(directory)
                .Select(Path.GetFileName)
                .All(n => n.StartsWith("Singleton", StringComparison.Ordinal));
            ours = onlySingletonEntries && Directory.GetCreationTimeUtc(directory) >= launchedUtc.UtcDateTime.AddSeconds(-5);
        }
        if (!ours)
        {
            outcome = "singleton folder LEFT (cookie does not match this launch, not touched): " + directory;
            return false;
        }
        var error = LaunchFolder.DeleteDirectory(directory, 10);
        outcome = error == null ? "singleton folder left by the browser, removed: " + directory : "singleton folder LEFT (" + error + "): " + directory;
        return error == null;
    }

    private static string LinkTarget(string path)
    {
        try
        {
            var info = new FileInfo(path);
            return info.LinkTarget;
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
        {
            return null;
        }
    }
}
