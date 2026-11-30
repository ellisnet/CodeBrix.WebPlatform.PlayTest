using System;
using System.IO;
using System.Linq;
using System.Reflection;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Contracts;

/// <summary>
/// The shipped package has no unbuilt contract: every public interface has an implementation, and no scaffolding of
/// the build phases (members that threw until a later phase built them, in <c>*.Pending.cs</c> files) is left in
/// the source or in the assembly. A contract member that is not built is ABSENT (the parity record lists it as
/// future), never a stub.
/// </summary>
public class ContractImplementationTests
{
    private static readonly Assembly Library = typeof(PlayTestException).Assembly;

    [Fact]
    public void Every_public_contract_interface_has_an_implementation()
    {
        //Arrange
        var implementations = Library.GetTypes().Where(t => t.IsClass && !t.IsAbstract).ToList();

        //Act
        var unimplemented = Library.GetExportedTypes()
            .Where(t => t.IsInterface)
            .Where(i => !implementations.Any(c => i.IsAssignableFrom(c)))
            .Select(i => i.Name)
            .OrderBy(n => n, StringComparer.Ordinal)
            .ToList();

        //Assert
        unimplemented.Should().BeEmpty();
    }

    [Fact]
    public void No_pending_scaffolding_type_is_in_the_assembly()
        => Library.GetTypes().Select(t => t.FullName)
            .Where(n => n.Contains("PendingPhase", StringComparison.Ordinal))
            .Should().BeEmpty();

    [Fact]
    public void No_pending_scaffolding_file_is_in_the_source()
    {
        //Arrange
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null && !File.Exists(Path.Combine(directory.FullName, "MAINTAINER-README.txt")))
        {
            directory = directory.Parent;
        }
        directory.Should().NotBeNull("the tests run inside the repository");
        var source = Path.Combine(directory.FullName, "src", "CodeBrix.WebPlatform.PlayTest");

        //Act
        var files = Directory.EnumerateFiles(source, "*.Pending.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar, StringComparison.Ordinal)
                        && !f.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            .ToList();

        //Assert
        files.Should().BeEmpty();
    }
}
