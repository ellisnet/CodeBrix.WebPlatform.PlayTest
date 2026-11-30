using System;
using System.IO;
using CodeBrix.WebPlatform.PlayTest.Engine;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Engine;

public class InputFilesTests
{
    [Fact]
    public void FromPaths_refuses_a_file_that_does_not_exist()
    {
        //Act
        Action act = () => InputFiles.FromPaths(new[] { "/no/such/file-" + Guid.NewGuid().ToString("N") });

        //Assert
        act.Should().Throw<PlayTestException>().Which.Message.Should().StartWith("The file to set does not exist: ");
    }

    [Fact]
    public void FromPaths_makes_relative_paths_full()
    {
        //Arrange
        var name = "codebrix-playtest-input-files-" + Guid.NewGuid().ToString("N") + ".txt";
        File.WriteAllText(name, "x");
        try
        {
            //Act
            var files = InputFiles.FromPaths(new[] { name });

            //Assert
            files.Count.Should().Be(1);
            files.Materialize(null).Should().Equal(Path.GetFullPath(name));
        }
        finally
        {
            File.Delete(name);
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("..")]
    [InlineData("a/b.txt")]
    public void FromPayloads_refuses_a_name_that_is_not_a_file_name(string name)
    {
        //Act
        Action act = () => InputFiles.FromPayloads(new[] { new FilePayload { Name = name, Buffer = new byte[1] } });

        //Assert
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void An_empty_list_has_no_files()
        => InputFiles.FromPayloads(Array.Empty<FilePayload>()).Count.Should().Be(0);
}
