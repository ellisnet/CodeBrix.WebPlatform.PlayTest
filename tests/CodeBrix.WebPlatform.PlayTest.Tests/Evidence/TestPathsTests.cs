using System.Reflection;
using CodeBrix.WebPlatform.PlayTest.Evidence;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Evidence;

public class TestPathsTests
{
    private static MethodInfo Method(string name) => typeof(TestPathsTests).GetMethod(name);

    private static PlayTestCaseInfo Case(string method, bool theory = false, Browser? browser = null)
        => new PlayTestCaseInfo("id-" + method, method, typeof(TestPathsTests), Method(method), theory, null, null, null, browser, null);

    [Fact]
    public void Next_leaves_out_the_root_namespace_and_adds_the_browser()
        => new TestPaths("CodeBrix.WebPlatform.PlayTest.Tests").Next(Case(nameof(Next_leaves_out_the_root_namespace_and_adds_the_browser), browser: Browser.Firefox))
            .Should().Be("Evidence/TestPathsTests/Next_leaves_out_the_root_namespace_and_adds_the_browser/Firefox");

    [Fact]
    public void Next_numbers_theory_rows_and_repeated_runs()
    {
        //Arrange
        var paths = new TestPaths("CodeBrix.WebPlatform.PlayTest.Tests");
        var row = Case(nameof(Next_numbers_theory_rows_and_repeated_runs), theory: true, browser: Browser.Chrome);
        var fact = Case(nameof(Next_leaves_out_the_root_namespace_and_adds_the_browser));

        //Act
        var first = paths.Next(row);
        var second = paths.Next(row);
        var once = paths.Next(fact);
        var again = paths.Next(fact);

        //Assert
        first.Should().EndWith("/Chrome/test-case-1");
        second.Should().EndWith("/Chrome/test-case-2");
        once.Should().EndWith("/Next_leaves_out_the_root_namespace_and_adds_the_browser");
        again.Should().EndWith("/Next_leaves_out_the_root_namespace_and_adds_the_browser/attempt-2");
    }

    [Theory]
    [InlineData("a/b", "a%002Fb")]
    [InlineData("CON", "_CON")]
    [InlineData("name.", "name._")]
    [InlineData("", "_")]
    public void SafeName_escapes_names_unsafe_on_any_system(string name, string safe)
        => TestPaths.SafeName(name).Should().Be(safe);

    [Fact]
    public void SafeName_shortens_long_names_with_a_hash()
    {
        //Act
        var safe = TestPaths.SafeName(new string('x', 150));

        //Assert
        safe.Length.Should().Be(93);
        safe.Should().StartWith(new string('x', 80) + "-");
    }

    [Fact]
    public void RootNamespaceOf_falls_back_to_the_assembly_name()
        => TestPaths.RootNamespaceOf(typeof(TestPathsTests).Assembly).Should().Be("CodeBrix.WebPlatform.PlayTest.Tests");
}
