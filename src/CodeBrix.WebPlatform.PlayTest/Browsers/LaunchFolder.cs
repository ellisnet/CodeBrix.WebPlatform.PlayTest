using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using CodeBrix.WebPlatform.PlayTest.Internal;

namespace CodeBrix.WebPlatform.PlayTest.Browsers;

/// <summary>
/// One launch's own temporary folder, under the PlayTest-owned parent
/// (<c>&lt;temp&gt;/codebrix-playtest/</c>): <c>profile/</c> (the fresh browser profile),
/// <c>downloads/</c>, and the <see cref="OwnershipMarker"/>. Its path is unique to the launch, so it
/// also identifies the launch's processes by command line (Chromium's crashpad handlers carry it).
/// </summary>
internal sealed class LaunchFolder
{
    /// <summary>The name of the PlayTest-owned parent folder under the system temp folder.</summary>
    public const string RootFolderName = "codebrix-playtest";

    private readonly object gate = new object();
    private readonly OwnershipMarker marker;
    private bool removed;

    private LaunchFolder(string path, OwnershipMarker marker)
    {
        FullPath = path;
        this.marker = marker;
    }

    /// <summary>The default parent folder: <c>&lt;system temp&gt;/codebrix-playtest</c>.</summary>
    public static string DefaultRoot => Path.Combine(Path.GetTempPath(), RootFolderName);

    /// <summary>
    /// How many 100 ms tries <see cref="Remove(int)"/> gets when the caller names no number: 10 s on Windows,
    /// 3 s elsewhere.
    /// <para>
    /// Windows refuses to delete a directory while anything inside it is open, and the kernel releases a killed
    /// process's handles a moment AFTER the process is reported gone. Under a parallel suite run that moment
    /// outlasted 3 s: the teardown had confirmed every recorded process ended and the profile's LevelDB
    /// '000003.log' was still held, so the launch folder was left behind. Linux and macOS unlink a file whatever
    /// has it open, so there the tries are only insurance against a slow disk and the short budget stays.
    /// </para>
    /// <para>
    /// The budget is only ever spent when the delete keeps failing - it returns on the first success - so a
    /// healthy teardown costs one try on every system.
    /// </para>
    /// </summary>
    public static int DefaultRemoveAttempts { get; } = OperatingSystem.IsWindows() ? 100 : 30;

    /// <summary>The launch folder.</summary>
    public string FullPath { get; }

    /// <summary>The browser profile folder.</summary>
    public string ProfileDirectory => Path.Combine(FullPath, "profile");

    /// <summary>The download folder.</summary>
    public string DownloadDirectory => Path.Combine(FullPath, "downloads");

    /// <summary>The marker file.</summary>
    public string MarkerPath => Path.Combine(FullPath, OwnershipMarker.FileName);

    /// <summary>Creates a fresh launch folder and writes its marker at once.</summary>
    /// <param name="browser">The browser.</param>
    /// <param name="root">The parent folder (created when missing, owner-only on Unix).</param>
    /// <param name="executable">The executable that will be launched.</param>
    /// <returns>The folder.</returns>
    public static LaunchFolder Create(Browser browser, string root, string executable)
    {
        CreatePrivateDirectory(root);
        var name = browser.ToString().ToLowerInvariant() + "-"
                   + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + "-"
                   + Guid.NewGuid().ToString("N").Substring(0, 12);
        var path = Path.Combine(root, name);
        CreatePrivateDirectory(path);
        var folder = new LaunchFolder(path, OwnershipMarker.ForCurrentProcess(browser, executable));
        folder.marker.Write(folder.MarkerPath);
        Directory.CreateDirectory(folder.ProfileDirectory);
        Directory.CreateDirectory(folder.DownloadDirectory);
        return folder;
    }

    /// <summary>Changes the marker and rewrites it (ignored once the folder is being removed).</summary>
    /// <param name="change">The change.</param>
    public void UpdateMarker(Action<OwnershipMarker> change)
    {
        lock (gate)
        {
            if (removed)
            {
                return;
            }
            change(marker);
            try
            {
                marker.Write(MarkerPath);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                // The previous marker stays; the next update tries again.
            }
        }
    }

    /// <summary>Deletes the folder, retrying while the browser still releases files.</summary>
    /// <param name="attempts">How many tries, 100 ms apart; 0 or less for <see cref="DefaultRemoveAttempts"/>.</param>
    /// <returns>Null when removed; otherwise the last error.</returns>
    public string Remove(int attempts = 0)
    {
        lock (gate)
        {
            removed = true;
        }
        var error = DeleteDirectory(FullPath, attempts > 0 ? attempts : DefaultRemoveAttempts);
        if (error == null)
        {
            RemoveRootIfEmpty(Path.GetDirectoryName(FullPath));
        }
        return error;
    }

    /// <summary>
    /// Removes the PlayTest-owned parent folder when no launch folder is left in it (a non-recursive
    /// delete, which fails harmlessly when another launch has just created its folder there).
    /// </summary>
    /// <param name="root">The parent folder.</param>
    public static void RemoveRootIfEmpty(string root)
    {
        if (string.IsNullOrEmpty(root) || !string.Equals(Path.GetFileName(root), RootFolderName, StringComparison.Ordinal))
        {
            return;
        }
        try
        {
            if (Directory.Exists(root) && !Directory.EnumerateFileSystemEntries(root).Any())
            {
                Directory.Delete(root, recursive: false);
            }
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
        {
            // Not empty any more, or already gone.
        }
    }

    /// <summary>Deletes a directory tree with retries; null on success (or when already gone).</summary>
    /// <param name="path">The directory.</param>
    /// <param name="attempts">How many tries, 100 ms apart.</param>
    /// <returns>Null when gone; otherwise the last error.</returns>
    public static string DeleteDirectory(string path, int attempts)
    {
        string error = null;
        for (int i = 0; i < attempts; i++)
        {
            try
            {
                if (!Directory.Exists(path))
                {
                    return null;
                }
                Directory.Delete(path, recursive: true);
                return null;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                error = ex.Message;
                Thread.Sleep(100);
            }
        }
        return Directory.Exists(path) ? error : null;
    }

    private static void CreatePrivateDirectory(string path)
    {
        if (OperatingSystem.IsWindows())
        {
            Directory.CreateDirectory(path);
        }
        else
        {
            Directory.CreateDirectory(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
    }

    /// <summary>The identities of processes recorded in the marker.</summary>
    internal ProcessIdentity[] MarkerProcesses()
    {
        lock (gate)
        {
            var list = new ProcessIdentity[marker.Processes.Count];
            for (int i = 0; i < list.Length; i++)
            {
                list[i] = new ProcessIdentity(marker.Processes[i].Pid, marker.Processes[i].Start);
            }
            return list;
        }
    }
}
