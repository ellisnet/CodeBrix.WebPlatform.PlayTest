using System.Text.Json;
using CodeBrix.WebPlatform.PlayTest.Protocols;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Protocols;

public class ProtocolDialectTests
{
    [Fact]
    public void Classify_reads_a_chromium_reply_error_and_event()
    {
        //Arrange
        using var reply = JsonDocument.Parse("{\"id\":7,\"sessionId\":\"S\",\"result\":{\"a\":1}}");
        using var error = JsonDocument.Parse("{\"id\":8,\"error\":{\"code\":-32601,\"message\":\"'X.y' wasn't found\",\"data\":\"detail\"}}");
        using var evt = JsonDocument.Parse("{\"method\":\"Target.attachedToTarget\",\"params\":{\"sessionId\":\"S2\"}}");

        //Act
        var r = ChromiumDialect.Instance.Classify(reply.RootElement);
        var e = ChromiumDialect.Instance.Classify(error.RootElement);
        var v = ChromiumDialect.Instance.Classify(evt.RootElement);

        //Assert
        r.Kind.Should().Be(IncomingKind.Reply);
        r.Id.Should().Be(7);
        r.SessionId.Should().Be("S");
        r.Payload.GetProperty("a").GetInt32().Should().Be(1);
        e.Kind.Should().Be(IncomingKind.ErrorReply);
        e.ErrorCode.Should().Be("-32601");
        e.ErrorMessage.Should().Be("'X.y' wasn't found (detail)");
        v.Kind.Should().Be(IncomingKind.Event);
        v.Method.Should().Be("Target.attachedToTarget");
    }

    [Fact]
    public void Classify_reads_a_bidi_success_error_without_id_and_event()
    {
        //Arrange
        using var success = JsonDocument.Parse("{\"type\":\"success\",\"id\":3,\"result\":{}}");
        using var error = JsonDocument.Parse("{\"type\":\"error\",\"id\":null,\"error\":\"invalid argument\",\"message\":\"bad\"}");
        using var evt = JsonDocument.Parse("{\"type\":\"event\",\"method\":\"log.entryAdded\",\"params\":{\"text\":\"hi\"}}");

        //Act
        var s = BiDiDialect.Instance.Classify(success.RootElement);
        var e = BiDiDialect.Instance.Classify(error.RootElement);
        var v = BiDiDialect.Instance.Classify(evt.RootElement);

        //Assert
        s.Kind.Should().Be(IncomingKind.Reply);
        s.Id.Should().Be(3);
        e.Kind.Should().Be(IncomingKind.ErrorReply);
        e.Id.Should().Be(-1);
        e.ErrorCode.Should().Be("invalid argument");
        v.Kind.Should().Be(IncomingKind.Event);
        v.Payload.GetProperty("text").GetString().Should().Be("hi");
    }

    [Fact]
    public void Classify_marks_anything_else_unmatched()
        => ChromiumDialect.Instance.Classify(JsonDocument.Parse("[1,2]").RootElement).Kind.Should().Be(IncomingKind.Unmatched);
}
