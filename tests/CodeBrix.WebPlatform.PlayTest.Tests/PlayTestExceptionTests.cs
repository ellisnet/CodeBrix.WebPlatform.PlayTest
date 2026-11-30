using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests;

public class PlayTestExceptionTests
{
    [Fact]
    public void Constructor_with_message_sets_message()
        => new PlayTestException("The element never became visible.").Message.Should().Be("The element never became visible.");
}
