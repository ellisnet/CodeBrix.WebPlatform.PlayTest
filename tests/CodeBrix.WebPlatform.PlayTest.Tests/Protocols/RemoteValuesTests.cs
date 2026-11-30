using System.Text.Encodings.Web;
using System.Text.Json;
using CodeBrix.WebPlatform.PlayTest.Protocols;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Protocols;

public class RemoteValuesTests
{
    private static readonly JsonSerializerOptions Relaxed = new JsonSerializerOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private static string Plain(string remoteValue)
    {
        using var document = JsonDocument.Parse(remoteValue);
        return RemoteValues.ToPlainJson(document.RootElement)?.ToJsonString(Relaxed) ?? "null";
    }

    [Theory]
    [InlineData("{\"type\":\"undefined\"}", "null")]
    [InlineData("{\"type\":\"null\"}", "null")]
    [InlineData("{\"type\":\"string\",\"value\":\"a\"}", "\"a\"")]
    [InlineData("{\"type\":\"number\",\"value\":1.5}", "1.5")]
    [InlineData("{\"type\":\"number\",\"value\":\"NaN\"}", "\"NaN\"")]
    [InlineData("{\"type\":\"number\",\"value\":\"-Infinity\"}", "\"-Infinity\"")]
    [InlineData("{\"type\":\"boolean\",\"value\":true}", "true")]
    [InlineData("{\"type\":\"bigint\",\"value\":\"12\"}", "12")]
    [InlineData("{\"type\":\"date\",\"value\":\"2026-03-15T12:00:00.000Z\"}", "\"2026-03-15T12:00:00.000Z\"")]
    [InlineData("{\"type\":\"regexp\",\"value\":{\"pattern\":\"a+\",\"flags\":\"g\"}}", "\"/a+/g\"")]
    [InlineData("{\"type\":\"function\"}", "{}")]
    [InlineData("{\"type\":\"node\",\"sharedId\":\"x\"}", "{}")]
    public void ToPlainJson_converts_each_value_kind(string remoteValue, string expected)
        => Plain(remoteValue).Should().Be(expected);

    [Fact]
    public void ToPlainJson_converts_arrays_objects_maps_and_sets()
    {
        //Arrange
        const string remote = "{\"type\":\"object\",\"value\":[[\"list\",{\"type\":\"array\",\"value\":[{\"type\":\"number\",\"value\":1},{\"type\":\"undefined\"}]}],"
                              + "[\"map\",{\"type\":\"map\",\"value\":[[\"k\",{\"type\":\"string\",\"value\":\"v\"}],[{\"type\":\"number\",\"value\":2},{\"type\":\"boolean\",\"value\":false}]]}],"
                              + "[\"set\",{\"type\":\"set\",\"value\":[{\"type\":\"string\",\"value\":\"s\"}]}]]}";

        //Act
        var json = Plain(remote);

        //Assert
        json.Should().Be("{\"list\":[1,null],\"map\":{\"k\":\"v\",\"2\":false},\"set\":[\"s\"]}");
    }

    [Fact]
    public void ToLocalValue_writes_the_bidi_argument_shape()
    {
        //Arrange
        using var document = JsonDocument.Parse("{\"name\":\"a\",\"n\":3,\"ok\":true,\"none\":null,\"list\":[1]}");

        //Act
        var local = RemoteValues.ToLocalValue(document.RootElement).ToJsonString();

        //Assert
        local.Should().Be("{\"type\":\"object\",\"value\":[[\"name\",{\"type\":\"string\",\"value\":\"a\"}],[\"n\",{\"type\":\"number\",\"value\":3}],"
                          + "[\"ok\",{\"type\":\"boolean\",\"value\":true}],[\"none\",{\"type\":\"null\"}],[\"list\",{\"type\":\"array\",\"value\":[{\"type\":\"number\",\"value\":1}]}]]}");
    }
}
