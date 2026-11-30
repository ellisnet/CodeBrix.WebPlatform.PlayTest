using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Contracts;

public class TargetClosedExceptionTests
{
    [Fact]
    public void Constructor_with_null_message_uses_the_standard_message()
        => new TargetClosedException(null).Message.Should().Be("Target page, context or browser has been closed");
}
