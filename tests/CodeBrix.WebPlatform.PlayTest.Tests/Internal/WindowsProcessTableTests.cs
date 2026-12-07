using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Linq;
using System.Runtime.Versioning;
using CodeBrix.WebPlatform.PlayTest.Internal;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Internal;

/// <summary>
/// The Windows table over a process tree PlayTest starts itself: <c>cmd /c ping</c>, which lives a few
/// seconds and has a child of its own, so a tree of two levels is walked, not just the root's children.
/// Every test here stands down on Linux and macOS, which have their own tables: the attribute tells the
/// platform analyser that the Windows-only table is reached only from here, and the Assert.SkipUnless in
/// each test is what actually keeps it from running elsewhere.
/// </summary>
[SupportedOSPlatform("windows")]
public class WindowsProcessTableTests
{
    [Fact]
    public void FindRelated_walks_the_whole_tree_under_the_root()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "The Windows table; Linux and macOS have their own.");

        //Arrange
        var table = new WindowsProcessTable();
        using var child = StartTree();
        var root = table.Identify(child.Id);
        root.Should().NotBeNull();

        //Act
        // ping is a child of cmd, so it only appears if the walk goes deeper than one level. It takes a moment
        // for cmd to start it.
        var found = Poll(() => table.FindRelated(root.Value, null), f => f.Count > 1);

        //Assert
        found.Should().Contain(root.Value);
        found.Count.Should().BeGreaterThan(1);
        found.Should().OnlyContain(p => table.IsRunning(p));
    }

    [Fact]
    public void FindRelated_gives_nothing_once_the_root_has_gone()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "The Windows table; Linux and macOS have their own.");

        //Arrange
        var table = new WindowsProcessTable();
        using var child = StartTree();
        var root = table.Identify(child.Id).Value;

        //Act
        child.Kill(entireProcessTree: true);
        child.WaitForExit(10000);

        //Assert
        // The recorded identity carries the start time, so a reused id is not mistaken for the root.
        table.IsRunning(root).Should().BeFalse();
        table.FindRelated(root, null).Should().BeEmpty();
    }

    [Fact]
    public void FindRelated_leaves_out_a_process_older_than_the_root()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "The Windows table; Linux and macOS have their own.");

        //Arrange
        var table = new WindowsProcessTable();
        using var child = StartTree();
        var real = table.Identify(child.Id).Value;
        // The same id with a start time far in the future: every candidate child is then "older than the root"
        // and must be left out, which is what keeps a reused parent id from pulling in a stranger.
        var future = new ProcessIdentity(child.Id, long.MaxValue.ToString(CultureInfo.InvariantCulture));

        //Act
        var found = table.FindRelated(future, null);

        //Assert
        // The root itself does not match either, because its start token is not the recorded one.
        found.Should().BeEmpty();
        table.IsRunning(real).Should().BeTrue();
    }

    [Fact]
    public void IsFileOpen_answers_for_a_file_this_process_holds()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "The Windows table; Linux and macOS have their own.");

        //Arrange
        var table = new WindowsProcessTable();
        var path = Path.Combine(Path.GetTempPath(), "codebrix-playtest-tests-" + Guid.NewGuid().ToString("N") + ".tmp");

        //Act / Assert
        File.WriteAllText(path, "x");
        try
        {
            table.IsFileOpen(path).Should().BeFalse();
            using (var held = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                table.IsFileOpen(path).Should().BeTrue();
            }
            table.IsFileOpen(path).Should().BeFalse();
        }
        finally
        {
            File.Delete(path);
        }
        // A file that is not there is not held.
        table.IsFileOpen(path).Should().BeFalse();
    }

    [Fact]
    public void Current_is_the_windows_table_on_windows()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "The Windows table; Linux and macOS have their own.");

        //Assert
        ProcessTable.Current.Should().BeOfType<WindowsProcessTable>();
        ProcessTable.Current.CanFindRelatedProcesses.Should().BeTrue();
    }

    /// <summary>A short-lived tree: cmd, which starts ping as a child of its own.</summary>
    /// <returns>The root process (cmd).</returns>
    private static Process StartTree()
    {
        var start = new ProcessStartInfo("cmd.exe", "/c ping -n 20 127.0.0.1")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        var process = Process.Start(start);
        process.Should().NotBeNull();
        return process;
    }

    private static T Poll<T>(Func<T> read, Func<T, bool> done)
    {
        var clock = Stopwatch.StartNew();
        var value = read();
        while (!done(value) && clock.Elapsed < TimeSpan.FromSeconds(10))
        {
            Thread.Sleep(100);
            value = read();
        }
        return value;
    }
}
