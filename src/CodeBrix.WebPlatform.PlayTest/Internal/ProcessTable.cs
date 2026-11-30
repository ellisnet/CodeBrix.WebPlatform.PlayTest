using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;

namespace CodeBrix.WebPlatform.PlayTest.Internal;

/// <summary>
/// A process recorded by PlayTest: its id AND its start time, so that a process id reused by the
/// operating system for somebody else's process is never mistaken for ours.
/// </summary>
internal readonly struct ProcessIdentity : IEquatable<ProcessIdentity>
{
    /// <summary>Creates an identity.</summary>
    /// <param name="pid">The process id.</param>
    /// <param name="startToken">The start time, in the form the current <see cref="ProcessTable"/> reports it.</param>
    public ProcessIdentity(int pid, string startToken)
    {
        Pid = pid;
        StartToken = startToken;
    }

    /// <summary>The process id.</summary>
    public int Pid { get; }

    /// <summary>The start time as an opaque token (clock ticks since boot on Linux; UTC ticks elsewhere).</summary>
    public string StartToken { get; }

    /// <inheritdoc/>
    public bool Equals(ProcessIdentity other) => Pid == other.Pid && string.Equals(StartToken, other.StartToken, StringComparison.Ordinal);

    /// <inheritdoc/>
    public override bool Equals(object obj) => obj is ProcessIdentity other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Pid, StartToken);

    /// <inheritdoc/>
    public override string ToString() => Pid.ToString(CultureInfo.InvariantCulture) + "@" + StartToken;
}

/// <summary>
/// The small operating-system seam for process bookkeeping. Linux reads <c>/proc</c> (proved on the
/// laptop, phase 1); every other system uses <see cref="PortableProcessTable"/>, which knows only the
/// processes .NET can identify and relies on <see cref="Process.Kill(bool)"/> with
/// <c>entireProcessTree: true</c> for the children.
/// </summary>
internal abstract class ProcessTable
{
    /// <summary>The table for the current operating system.</summary>
    public static ProcessTable Current { get; } = OperatingSystem.IsLinux() ? new LinuxProcessTable() : new PortableProcessTable();

    /// <summary>True when <see cref="FindRelated"/> can see descendants and command lines.</summary>
    public abstract bool CanFindRelatedProcesses { get; }

    /// <summary>
    /// The start token of a running process, or null when no such process runs (a zombie counts as gone once none of
    /// its threads runs).
    /// </summary>
    /// <param name="pid">The process id.</param>
    /// <returns>The token, or null.</returns>
    public abstract string GetStartToken(int pid);

    /// <summary>
    /// Running processes that belong to a launch: the descendants of <paramref name="root"/> (when it
    /// still runs) and any process started no earlier than it whose command line contains
    /// <paramref name="commandLineFragment"/>.
    /// </summary>
    /// <param name="root">The process PlayTest started.</param>
    /// <param name="commandLineFragment">A path unique to the launch (its temporary directory).</param>
    /// <returns>The processes found, root included when it runs.</returns>
    public abstract IReadOnlyList<ProcessIdentity> FindRelated(ProcessIdentity root, string commandLineFragment);

    /// <summary>The first part of a process's command line, for reports; null when unknown.</summary>
    /// <param name="pid">The process id.</param>
    /// <returns>The text, or null.</returns>
    public abstract string DescribeCommandLine(int pid);

    /// <summary>True when some process has the file open; true also when that cannot be known (so it is never deleted).</summary>
    /// <param name="path">The file.</param>
    /// <returns>True when held or unknown.</returns>
    public abstract bool IsFileOpen(string path);

    /// <summary>The identity of a running process, or null when it does not run.</summary>
    /// <param name="pid">The process id.</param>
    /// <returns>The identity, or null.</returns>
    public ProcessIdentity? Identify(int pid)
    {
        var token = GetStartToken(pid);
        return token == null ? null : new ProcessIdentity(pid, token);
    }

    /// <summary>True when the recorded process is still the one running under that id.</summary>
    /// <param name="identity">The recorded identity.</param>
    /// <returns>True when it runs.</returns>
    public bool IsRunning(ProcessIdentity identity)
        => identity.StartToken != null && string.Equals(GetStartToken(identity.Pid), identity.StartToken, StringComparison.Ordinal);

    /// <summary>Kills a recorded process, but only after checking that its id and start time still match.</summary>
    /// <param name="identity">The recorded identity.</param>
    /// <returns>True when a kill was sent.</returns>
    public bool TryKill(ProcessIdentity identity)
    {
        if (!IsRunning(identity))
        {
            return false;
        }
        try
        {
            using var process = Process.GetProcessById(identity.Pid);
            if (!IsRunning(identity))
            {
                return false;
            }
            process.Kill();
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return false;
        }
    }
}

/// <summary>
/// Linux: <c>/proc/[pid]/stat</c> gives the parent and the start time (field 22, clock ticks since
/// boot); <c>/proc/[pid]/cmdline</c> gives the arguments. This finds Chromium's crashpad handlers,
/// which are re-parented to PID 1 at once and are tied to the launch only by the profile path in their
/// command line (proved in phase 1).
/// </summary>
internal sealed class LinuxProcessTable : ProcessTable
{
    private readonly string procRoot;

    /// <summary>The table over the system's <c>/proc</c>.</summary>
    public LinuxProcessTable()
        : this("/proc")
    {
    }

    /// <summary>The table over another folder laid out as <c>/proc</c> (the suite's fabricated process trees).</summary>
    /// <param name="procRoot">The folder.</param>
    internal LinuxProcessTable(string procRoot)
    {
        this.procRoot = procRoot;
    }

    /// <inheritdoc/>
    public override bool CanFindRelatedProcesses => true;

    /// <inheritdoc/>
    public override string GetStartToken(int pid)
    {
        if (!TryReadStat(pid, out _, out var state, out var start) || !IsAlive(pid, state))
        {
            return null;
        }
        return start.ToString(CultureInfo.InvariantCulture);
    }

    /// <inheritdoc/>
    public override IReadOnlyList<ProcessIdentity> FindRelated(ProcessIdentity root, string commandLineFragment)
    {
        ulong rootStart = ulong.TryParse(root.StartToken, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed) ? parsed : 0;
        var children = new Dictionary<int, List<int>>();
        var starts = new Dictionary<int, ulong>();
        foreach (var directory in EnumerateProcessDirectories())
        {
            if (!int.TryParse(Path.GetFileName(directory), NumberStyles.None, CultureInfo.InvariantCulture, out var pid))
            {
                continue;
            }
            if (!TryReadStat(pid, out var parent, out var state, out var start) || !IsAlive(pid, state))
            {
                continue;
            }
            starts[pid] = start;
            if (!children.TryGetValue(parent, out var list))
            {
                list = new List<int>();
                children[parent] = list;
            }
            list.Add(pid);
        }

        var found = new HashSet<int>();
        if (IsRunning(root))
        {
            var queue = new Queue<int>();
            queue.Enqueue(root.Pid);
            found.Add(root.Pid);
            while (queue.Count > 0)
            {
                if (!children.TryGetValue(queue.Dequeue(), out var list))
                {
                    continue;
                }
                foreach (var child in list)
                {
                    if (found.Add(child))
                    {
                        queue.Enqueue(child);
                    }
                }
            }
        }
        if (!string.IsNullOrEmpty(commandLineFragment))
        {
            foreach (var pair in starts)
            {
                if (found.Contains(pair.Key) || pair.Value < rootStart)
                {
                    continue;
                }
                var commandLine = ReadCommandLine(pair.Key);
                if (commandLine != null && commandLine.Contains(commandLineFragment, StringComparison.Ordinal))
                {
                    found.Add(pair.Key);
                }
            }
        }

        var result = new List<ProcessIdentity>(found.Count);
        foreach (var pid in found)
        {
            if (starts.TryGetValue(pid, out var start))
            {
                result.Add(new ProcessIdentity(pid, start.ToString(CultureInfo.InvariantCulture)));
            }
        }
        return result;
    }

    /// <inheritdoc/>
    public override string DescribeCommandLine(int pid)
    {
        var text = ReadCommandLine(pid);
        if (text == null)
        {
            return null;
        }
        return text.Length > 160 ? text.Substring(0, 160) + "..." : text;
    }

    /// <inheritdoc/>
    public override bool IsFileOpen(string path)
    {
        foreach (var directory in EnumerateProcessDirectories())
        {
            string[] descriptors;
            try
            {
                descriptors = Directory.GetFiles(Path.Combine(directory, "fd"));
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                // Another user's process, or gone.
                continue;
            }
            foreach (var descriptor in descriptors)
            {
                try
                {
                    if (string.Equals(new FileInfo(descriptor).LinkTarget, path, StringComparison.Ordinal))
                    {
                        return true;
                    }
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    // Closed meanwhile.
                }
            }
        }
        return false;
    }

    /// <summary>
    /// True while the process runs. The state in <c>/proc/[pid]/stat</c> is its MAIN thread's: a zombie main thread
    /// ('Z') can belong to a process whose other threads still run and still hold its files and sockets (a main thread
    /// that ended on its own, or a killed multi-threaded process while its threads are torn down). Such a process
    /// counts as running until no thread of it is left (<c>/proc/[pid]/task</c>).
    /// </summary>
    /// <param name="pid">The process id.</param>
    /// <param name="state">The main thread's state.</param>
    /// <returns>True while some thread of the process runs.</returns>
    private bool IsAlive(int pid, char state)
    {
        if (state != 'Z' && state != 'X')
        {
            return true;
        }
        string[] tasks;
        try
        {
            tasks = Directory.GetDirectories(Path.Combine(procRoot, pid.ToString(CultureInfo.InvariantCulture), "task"));
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
        {
            return false;
        }
        foreach (var task in tasks)
        {
            if (TryReadStatFile(Path.Combine(task, "stat"), out _, out var taskState, out _) && taskState != 'Z' && taskState != 'X')
            {
                return true;
            }
        }
        return false;
    }

    private IEnumerable<string> EnumerateProcessDirectories()
    {
        try
        {
            return Directory.GetDirectories(procRoot);
        }
        catch (IOException)
        {
            return Array.Empty<string>();
        }
        catch (UnauthorizedAccessException)
        {
            return Array.Empty<string>();
        }
    }

    private bool TryReadStat(int pid, out int parent, out char state, out ulong start)
        => TryReadStatFile(Path.Combine(procRoot, pid.ToString(CultureInfo.InvariantCulture), "stat"), out parent, out state, out start);

    private static bool TryReadStatFile(string path, out int parent, out char state, out ulong start)
    {
        parent = -1;
        state = '?';
        start = 0;
        string stat;
        try
        {
            stat = File.ReadAllText(path);
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
        // "pid (comm) state ppid ... starttime(22) ..." - comm may contain spaces and ')', so split after the LAST ')'.
        int close = stat.LastIndexOf(')');
        if (close < 0 || close + 2 >= stat.Length)
        {
            return false;
        }
        var fields = stat.Substring(close + 2).Split(' ');
        if (fields.Length < 20 || fields[0].Length == 0)
        {
            return false;
        }
        state = fields[0][0];
        return int.TryParse(fields[1], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out parent)
            && ulong.TryParse(fields[19], NumberStyles.None, CultureInfo.InvariantCulture, out start);
    }

    private string ReadCommandLine(int pid)
    {
        try
        {
            return File.ReadAllText(Path.Combine(procRoot, pid.ToString(CultureInfo.InvariantCulture), "cmdline")).Replace('\0', ' ');
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }
}

/// <summary>
/// Every system other than Linux (Windows, macOS). Written from documentation; NOT yet run on those
/// systems. It identifies a process by <see cref="Process.StartTime"/> and finds only the root, so
/// teardown there depends on <see cref="Process.Kill(bool)"/> with <c>entireProcessTree: true</c>,
/// which .NET implements by walking parent links while the root still runs.
/// Seams for later, once tried on those systems:
/// Windows - put the browser into a job object with JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE (no
/// re-parenting problem, and the job ends every child even after the root died); command lines need
/// WMI (Win32_Process) or NtQueryInformationProcess.
/// macOS - children through <c>proc_listchildpids</c> / <c>sysctl(KERN_PROC)</c>, command lines
/// through <c>sysctl(KERN_PROCARGS2)</c>; Chromium's crashpad handler is a child there too.
/// </summary>
internal sealed class PortableProcessTable : ProcessTable
{
    /// <inheritdoc/>
    public override bool CanFindRelatedProcesses => false;

    /// <inheritdoc/>
    public override string GetStartToken(int pid)
    {
        try
        {
            using var process = Process.GetProcessById(pid);
            if (process.HasExited)
            {
                return null;
            }
            return process.StartTime.ToUniversalTime().Ticks.ToString(CultureInfo.InvariantCulture);
        }
        catch (ArgumentException)
        {
            return null;
        }
        catch (InvalidOperationException)
        {
            return null;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return null;
        }
        catch (NotSupportedException)
        {
            return null;
        }
    }

    /// <inheritdoc/>
    public override IReadOnlyList<ProcessIdentity> FindRelated(ProcessIdentity root, string commandLineFragment)
        => IsRunning(root) ? new[] { root } : Array.Empty<ProcessIdentity>();

    /// <inheritdoc/>
    public override string DescribeCommandLine(int pid) => null;

    /// <inheritdoc/>
    public override bool IsFileOpen(string path) => true;
}
