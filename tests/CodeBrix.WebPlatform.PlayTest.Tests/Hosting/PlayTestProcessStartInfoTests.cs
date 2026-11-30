using System;
using System.IO;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Hosting;

public class PlayTestProcessStartInfoTests
{
    [Fact]
    public void ForProject_runs_the_project_without_its_launch_profile_in_its_folder()
    {
        //Act
        var info = PlayTestProcessStartInfo.ForProject(HostingSite.ProjectFile, "Release", noBuild: true);

        //Assert
        info.FileName.Should().Be("dotnet");
        info.Arguments.Should().Equal("run", "--project", HostingSite.ProjectFile, "--no-launch-profile", "--configuration", "Release", "--no-build", "--");
        info.WorkingDirectory.Should().Be(HostingSite.ProjectFolder);
        info.ContentRoot.Should().Be(HostingSite.ProjectFolder);
        info.Environment["MSBUILDDISABLENODEREUSE"].Should().Be("1");
        info.Environment["UseSharedCompilation"].Should().Be("false");
    }

    [Fact]
    public void ForProject_accepts_the_project_folder()
        => PlayTestProcessStartInfo.ForProject(HostingSite.ProjectFolder).WorkingDirectory.Should().Be(Path.GetFullPath(HostingSite.ProjectFolder));

    [Fact]
    public void ForProject_refuses_a_path_that_does_not_exist()
    {
        //Act
        Action act = () => PlayTestProcessStartInfo.ForProject(Path.Combine(HostingSite.ProjectFolder, "missing", "Missing.csproj"));

        //Assert
        act.Should().Throw<ArgumentException>().Which.Message.Should().Contain("was not found");
    }

    [Fact]
    public void Constructor_with_a_command_keeps_the_arguments_in_order()
    {
        //Act
        var info = new PlayTestProcessStartInfo("dotnet", "Site.dll", "--flag");

        //Assert
        info.Arguments.Should().Equal("Site.dll", "--flag");
        info.PassUrlsArgument.Should().BeTrue();
        info.CheckFrontendBuilt.Should().BeTrue();
        info.ToString().Should().Be("dotnet Site.dll --flag");
    }
}
