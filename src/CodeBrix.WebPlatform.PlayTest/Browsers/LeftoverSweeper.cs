using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using CodeBrix.WebPlatform.PlayTest.Internal;

namespace CodeBrix.WebPlatform.PlayTest.Browsers;

/// <summary>
/// Cleans up after a test process that was killed hard (no exit hooks ran): at the first launch of a
/// process, every launch folder under the PlayTest-owned parent that carries an
/// <see cref="OwnershipMarker"/> whose OWNER process is gone is swept: its recorded browser
/// processes are killed when their id AND start time still match, its Chromium singleton folder is
/// removed when provably its own, and the folder is deleted. Folders without a readable marker, and
/// folders whose owner still runs (another test process, possibly another agent's), are never
/// touched.
/// </summary>
internal static class LeftoverSweeper
{
    private static readonly ConcurrentDictionary<string, bool> SweptRoots = new ConcurrentDictionary<string, bool>(StringComparer.Ordinal);

    /// <summary>Sweeps a parent folder once per process.</summary>
    /// <param name="root">The PlayTest-owned parent folder.</param>
    public static void EnsureSwept(string root)
    {
        if (SweptRoots.TryAdd(Path.GetFullPath(root), true))
        {
            try
            {
                Sweep(root, ProcessTable.Current);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                // A sweep that cannot read the folder must never stop a launch.
            }
        }
    }

    /// <summary>Sweeps a parent folder now.</summary>
    /// <param name="root">The PlayTest-owned parent folder.</param>
    /// <param name="table">The process table.</param>
    /// <returns>One line per folder looked at.</returns>
    public static IReadOnlyList<string> Sweep(string root, ProcessTable table)
    {
        var report = new List<string>();
        if (!Directory.Exists(root))
        {
            return report;
        }
        foreach (var folder in Directory.GetDirectories(root))
        {
            var marker = OwnershipMarker.TryRead(Path.Combine(folder, OwnershipMarker.FileName));
            if (marker == null)
            {
                report.Add("kept (no readable marker): " + folder);
                continue;
            }
            if (string.IsNullOrEmpty(marker.OwnerStart))
            {
                report.Add("kept (owner identity unknown): " + folder);
                continue;
            }
            if (table.IsRunning(marker.Owner))
            {
                report.Add("kept (owner " + marker.OwnerPid + " still runs): " + folder);
                continue;
            }
            var processes = marker.Processes.Select(p => new ProcessIdentity(p.Pid, p.Start)).ToList();
            int killed = processes.Count(table.TryKill);
            var clock = Stopwatch.StartNew();
            while (processes.Any(table.IsRunning) && clock.ElapsedMilliseconds < 3000)
            {
                Thread.Sleep(50);
            }
            ChromiumSingleton.TryRemove(marker.SingletonDirectory, marker.SingletonCookie, marker.CreatedUtc, out var singleton);
            foreach (var file in marker.TempFiles ?? new List<string>())
            {
                singleton += "; " + FirefoxLockFiles.RemoveIfOrphaned(file, table);
            }
            var error = LaunchFolder.DeleteDirectory(folder, 10);
            report.Add((error == null ? "swept" : "sweep FAILED (" + error + ")") + " (owner " + marker.OwnerPid + " gone; " + killed + " process(es) killed; " + singleton + "): " + folder);
        }
        return report;
    }
}
