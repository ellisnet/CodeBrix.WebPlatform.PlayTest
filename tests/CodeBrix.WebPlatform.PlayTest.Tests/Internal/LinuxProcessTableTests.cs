using System;
using System.IO;
using CodeBrix.WebPlatform.PlayTest.Internal;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Internal;

/// <summary>
/// The Linux process table over a fabricated <c>/proc</c> tree. The zombie-main-thread case is real (proved on the
/// laptop: a process whose main thread ended with the thread-only exit call showed 'Z' in /proc/[pid]/stat while its
/// other thread ran and its listening socket still accepted connections), and a killed multi-threaded process passes
/// through the same state while its threads are torn down.
/// </summary>
public sealed class LinuxProcessTableTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "codebrix-playtest-proc-tests-" + Guid.NewGuid().ToString("N"));

    /// <summary>Removes the fabricated tree.</summary>
    public void Dispose()
    {
        if (Directory.Exists(root))
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void GetStartToken_reports_a_running_process()
    {
        //Arrange
        Fake(4100, 1, 'S', 777, ('S', 4100));
        var table = new LinuxProcessTable(root);

        //Act
        var token = table.GetStartToken(4100);

        //Assert
        token.Should().Be("777");
    }

    [Fact]
    public void GetStartToken_counts_a_zombie_main_thread_with_a_running_thread_as_running()
    {
        //Arrange
        Fake(4200, 1, 'Z', 888, ('Z', 4200), ('S', 4201));
        var table = new LinuxProcessTable(root);

        //Act
        var token = table.GetStartToken(4200);

        //Assert
        token.Should().Be("888");
        table.IsRunning(new ProcessIdentity(4200, "888")).Should().BeTrue();
    }

    [Fact]
    public void GetStartToken_counts_a_process_whose_every_thread_ended_as_gone()
    {
        //Arrange
        Fake(4300, 1, 'Z', 999, ('Z', 4300), ('X', 4301));
        var table = new LinuxProcessTable(root);

        //Act
        var token = table.GetStartToken(4300);

        //Assert
        token.Should().BeNull();
    }

    [Fact]
    public void FindRelated_keeps_a_child_whose_main_thread_is_a_zombie_while_its_threads_run()
    {
        //Arrange
        Fake(4400, 1, 'S', 100, ('S', 4400));
        Fake(4401, 4400, 'Z', 120, ('Z', 4401), ('R', 4402));
        Fake(4403, 4400, 'Z', 130, ('Z', 4403));
        var table = new LinuxProcessTable(root);

        //Act
        var found = table.FindRelated(new ProcessIdentity(4400, "100"), null);

        //Assert
        found.Should().BeEquivalentTo(new[] { new ProcessIdentity(4400, "100"), new ProcessIdentity(4401, "120") });
    }

    private void Fake(int pid, int parent, char state, ulong start, params (char State, int Tid)[] threads)
    {
        var folder = Path.Combine(root, pid.ToString());
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "stat"), Stat(pid, state, parent, start));
        File.WriteAllText(Path.Combine(folder, "cmdline"), "fake\0program\0");
        foreach (var thread in threads)
        {
            var task = Path.Combine(folder, "task", thread.Tid.ToString());
            Directory.CreateDirectory(task);
            File.WriteAllText(Path.Combine(task, "stat"), Stat(thread.Tid, thread.State, parent, start));
        }
    }

    // "pid (comm) state ppid pgrp session tty tpgid flags minflt cminflt majflt cmajflt utime stime cutime cstime priority
    // nice threads itrealvalue starttime ..." - the start time is field 22.
    private static string Stat(int pid, char state, int parent, ulong start)
        => pid + " (fake prog) " + state + " " + parent + " 1 1 0 -1 0 0 0 0 0 0 0 0 0 20 0 2 0 " + start + " 0 0";
}
