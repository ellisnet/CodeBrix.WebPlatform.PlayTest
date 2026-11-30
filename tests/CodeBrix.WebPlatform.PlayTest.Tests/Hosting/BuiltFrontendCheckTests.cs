using System.IO;
using CodeBrix.WebPlatform.PlayTest.Hosting;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Hosting;

public class BuiltFrontendCheckTests
{
    [Fact]
    public void FindProblem_accepts_the_fixture_backend()
        => BuiltFrontendCheck.FindProblem(HostingSite.ProjectFolder).Should().BeNull();

    [Fact]
    public void FindProblem_names_a_missing_folder()
    {
        //Arrange
        using var temporary = HostingSite.NewTemporaryFolder();

        //Act
        var problem = BuiltFrontendCheck.FindProblem(temporary.FullPath);

        //Assert
        problem.Should().Contain("has no frontend-built folder");
    }

    [Fact]
    public void FindProblem_names_a_missing_manifest()
    {
        //Arrange
        using var temporary = HostingSite.NewTemporaryFolder();
        File.WriteAllText(Path.Combine(temporary.Folder("frontend-built"), "index.html"), "<html></html>");

        //Act
        var problem = BuiltFrontendCheck.FindProblem(temporary.FullPath);

        //Assert
        problem.Should().Contain("codebrix-frontends.toml");
    }

    [Fact]
    public void FindProblem_names_a_folder_without_an_application()
    {
        //Arrange
        using var temporary = HostingSite.NewTemporaryFolder();
        File.WriteAllText(Path.Combine(temporary.Folder("frontend-built"), "codebrix-frontends.toml"), "");

        //Act
        var problem = BuiltFrontendCheck.FindProblem(temporary.FullPath);

        //Assert
        problem.Should().Contain("no index.html");
    }

    [Fact]
    public void FindProblem_accepts_a_named_application_in_a_sub_folder()
    {
        //Arrange
        using var temporary = HostingSite.NewTemporaryFolder();
        var folder = temporary.Folder("frontend-built");
        File.WriteAllText(Path.Combine(folder, "codebrix-frontends.toml"), "");
        File.WriteAllText(Path.Combine(temporary.Folder("frontend-built/sales"), "index.html"), "<html></html>");

        //Act
        var problem = BuiltFrontendCheck.FindProblem(temporary.FullPath);

        //Assert
        problem.Should().BeNull();
    }

    [Fact]
    public void FindBuildProgram_finds_the_build_program_of_the_platform_layout()
    {
        //Arrange
        using var temporary = HostingSite.NewTemporaryFolder();
        var backend = temporary.Folder("App/backend/App.Api");
        var project = Path.Combine(temporary.Folder("App/build/App.BuildFrontend"), "App.BuildFrontend.csproj");
        File.WriteAllText(project, "<Project />");

        //Act
        var found = BuiltFrontendCheck.FindBuildProgram(backend);

        //Assert
        found.Should().Be(project);
    }

    [Fact]
    public void RefusalMessage_falls_back_to_the_usual_command()
    {
        //Arrange
        using var temporary = HostingSite.NewTemporaryFolder();

        //Act
        var message = BuiltFrontendCheck.RefusalMessage("The folder is empty.", temporary.FullPath, "the backend Sample.Api");

        //Assert
        message.Should().StartWith("Cannot test the backend Sample.Api. The folder is empty.");
        message.Should().Contain("usually: dotnet run --project build/<Application>.BuildFrontend -- build");
        message.Should().Contain("PlayTestOptions.EnsureFrontendBuilt");
    }
}
