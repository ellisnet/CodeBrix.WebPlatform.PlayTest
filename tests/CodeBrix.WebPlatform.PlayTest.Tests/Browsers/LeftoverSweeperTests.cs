using System;
using System.IO;
using CodeBrix.WebPlatform.PlayTest.Browsers;
using CodeBrix.WebPlatform.PlayTest.Internal;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Browsers;

public class LeftoverSweeperTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "codebrix-playtest-tests-" + Guid.NewGuid().ToString("N"));

    public void Dispose() => LaunchFolder.DeleteDirectory(root, 10);

    [Fact]
    public void Sweep_removes_a_marked_folder_whose_owner_is_gone()
    {
        //Arrange
        var folder = LaunchFolder.Create(Browser.Chrome, root, "/opt/google/chrome/chrome");
        // A start time no running process has: the owner is "gone"; the recorded browser process likewise.
        folder.UpdateMarker(m =>
        {
            m.OwnerStart = "1";
            m.Processes.Add(new MarkerProcess { Pid = Environment.ProcessId, Start = "1" });
        });

        //Act
        var report = LeftoverSweeper.Sweep(root, ProcessTable.Current);

        //Assert
        report.Should().ContainSingle().Which.Should().StartWith("swept (owner " + Environment.ProcessId + " gone; 0 process(es) killed;");
        Directory.Exists(folder.FullPath).Should().BeFalse();
    }

    [Fact]
    public void Sweep_keeps_a_folder_whose_owner_still_runs()
    {
        //Arrange
        var folder = LaunchFolder.Create(Browser.Firefox, root, "/opt/firefox/firefox");

        //Act
        var report = LeftoverSweeper.Sweep(root, ProcessTable.Current);

        //Assert
        report.Should().ContainSingle().Which.Should().StartWith("kept (owner " + Environment.ProcessId + " still runs)");
        Directory.Exists(folder.FullPath).Should().BeTrue();
    }

    [Fact]
    public void Sweep_keeps_a_folder_without_a_marker()
    {
        //Arrange
        var unmarked = Path.Combine(root, "not-ours");
        Directory.CreateDirectory(unmarked);

        //Act
        var report = LeftoverSweeper.Sweep(root, ProcessTable.Current);

        //Assert
        report.Should().ContainSingle().Which.Should().StartWith("kept (no readable marker)");
        Directory.Exists(unmarked).Should().BeTrue();
    }

    [Fact]
    public void Sweep_keeps_a_folder_whose_owner_identity_is_unknown()
    {
        //Arrange
        var folder = LaunchFolder.Create(Browser.Edge, root, "/opt/microsoft/msedge/msedge");
        folder.UpdateMarker(m => m.OwnerStart = null);

        //Act
        var report = LeftoverSweeper.Sweep(root, ProcessTable.Current);

        //Assert
        report.Should().ContainSingle().Which.Should().StartWith("kept (owner identity unknown)");
        Directory.Exists(folder.FullPath).Should().BeTrue();
    }

    [Fact]
    public void Create_writes_the_marker_at_once()
    {
        //Act
        var folder = LaunchFolder.Create(Browser.Chrome, root, "/opt/google/chrome/chrome");
        var marker = OwnershipMarker.TryRead(folder.MarkerPath);

        //Assert
        marker.Should().NotBeNull();
        marker.Browser.Should().Be("Chrome");
        marker.OwnerPid.Should().Be(Environment.ProcessId);
        ProcessTable.Current.IsRunning(marker.Owner).Should().BeTrue();
        Directory.Exists(folder.ProfileDirectory).Should().BeTrue();
        Directory.Exists(folder.DownloadDirectory).Should().BeTrue();
    }
}
