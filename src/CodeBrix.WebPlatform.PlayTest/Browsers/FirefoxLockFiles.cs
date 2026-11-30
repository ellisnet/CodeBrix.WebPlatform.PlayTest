using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CodeBrix.WebPlatform.PlayTest.Internal;

namespace CodeBrix.WebPlatform.PlayTest.Browsers;

/// <summary>
/// Firefox's multi-instance lock file on Linux (found in phase 2): every Firefox opens and holds
/// <c>/tmp/MozillaUpdateLock-&lt;hash of its install folder&gt;</c> while it runs (the path ignores
/// TMPDIR). A clean exit of the last instance removes it; a KILLED Firefox leaves it behind. The name
/// is shared by every Firefox from the same install, the user's own included, so it is removed only
/// when it did not exist before THIS launch and no running process holds it open (which is also the
/// rule Firefox applies on a clean exit).
/// </summary>
internal static class FirefoxLockFiles
{
    private const string LockDirectory = "/tmp";
    private const string Prefix = "MozillaUpdateLock-";

    /// <summary>The lock files present now (Linux; empty elsewhere).</summary>
    /// <returns>Full paths.</returns>
    public static IReadOnlyCollection<string> Snapshot()
    {
        if (!OperatingSystem.IsLinux())
        {
            return Array.Empty<string>();
        }
        try
        {
            return new HashSet<string>(Directory.GetFiles(LockDirectory, Prefix + "*"), StringComparer.Ordinal);
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
        {
            return Array.Empty<string>();
        }
    }

    /// <summary>The lock files present now that were not in <paramref name="before"/>.</summary>
    /// <param name="before">The snapshot taken before the launch.</param>
    /// <returns>Full paths.</returns>
    public static IReadOnlyList<string> CreatedSince(IReadOnlyCollection<string> before)
        => Snapshot().Where(p => !before.Contains(p)).ToArray();

    /// <summary>Removes a lock file this launch created, unless a running process holds it.</summary>
    /// <param name="path">The recorded path.</param>
    /// <param name="table">The process table (open-file check).</param>
    /// <returns>What happened, for the teardown report.</returns>
    public static string RemoveIfOrphaned(string path, ProcessTable table)
    {
        if (string.IsNullOrEmpty(path)
            || !string.Equals(Path.GetDirectoryName(path), LockDirectory, StringComparison.Ordinal)
            || !Path.GetFileName(path).StartsWith(Prefix, StringComparison.Ordinal))
        {
            return "lock file name not recognised, not touched: " + path;
        }
        if (!File.Exists(path))
        {
            return "lock file already removed by the browser: " + path;
        }
        if (table.IsFileOpen(path))
        {
            return "lock file kept (another Firefox holds it): " + path;
        }
        try
        {
            File.Delete(path);
            return "lock file left by the browser, removed: " + path;
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
        {
            return "lock file LEFT (" + ex.Message + "): " + path;
        }
    }
}
