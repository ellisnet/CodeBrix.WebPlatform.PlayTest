using System;
using System.Text.Json;
using CodeBrix.WebPlatform.PlayTest.Engine;
using CodeBrix.WebPlatform.PlayTest.Protocols;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Engine;

public class EvaluationTests
{
    private static BackendEvaluation Remote(string json)
    {
        using var document = JsonDocument.Parse(json);
        return new BackendEvaluation { RemoteValue = document.RootElement.Clone() };
    }

    [Theory]
    [InlineData("  x => x  ", "x => x")]
    [InlineData("function (a) { return a; }", "(function (a) { return a; })")]
    [InlineData("async function () { return 1; }", "(async function () { return 1; })")]
    [InlineData("async () => 1", "async () => 1")]
    [InlineData("functionName()", "functionName()")]
    [InlineData("document.title", "document.title")]
    public void Normalize_applies_the_familiar_function_keyword_rule(string expression, string expected)
        => Evaluation.Normalize(expression).Should().Be(expected);

    [Fact]
    public void SerializeArgument_keeps_property_names_as_written_and_null_means_none()
    {
        //Act
        var json = Evaluation.SerializeArgument(new { Name = "a", count = 1 });
        var none = Evaluation.SerializeArgument(null);

        //Assert
        json.Value.GetRawText().Should().Be("{\"Name\":\"a\",\"count\":1}");
        none.Should().BeNull();
    }

    [Fact]
    public void Convert_returns_default_for_undefined()
    {
        //Act
        var number = Evaluation.Convert<int>(Remote("{\"type\":\"undefined\"}"));
        var text = Evaluation.Convert<string>(Remote("{\"type\":\"null\"}"));

        //Assert
        number.Should().Be(0);
        text.Should().BeNull();
    }

    [Fact]
    public void Convert_reads_named_floating_point_values()
        => double.IsPositiveInfinity(Evaluation.Convert<double>(Remote("{\"type\":\"number\",\"value\":\"Infinity\"}"))).Should().BeTrue();

    [Fact]
    public void Convert_of_a_value_that_does_not_fit_fails_naming_the_type()
    {
        //Act
        Action act = () => Evaluation.Convert<int>(Remote("{\"type\":\"string\",\"value\":\"x\"}"));

        //Assert
        act.Should().Throw<PlayTestException>().Which.Message.Should().Contain("Int32");
    }
}
