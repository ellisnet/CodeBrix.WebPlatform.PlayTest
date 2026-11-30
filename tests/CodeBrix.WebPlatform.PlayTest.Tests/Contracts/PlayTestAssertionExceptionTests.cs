using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Contracts;

public class PlayTestAssertionExceptionTests
{
    [Fact]
    public void PlayTestAssertionException_is_a_PlayTestException()
        => new PlayTestAssertionException("Expected the button to be visible.").Should().BeAssignableTo<PlayTestException>();
}
