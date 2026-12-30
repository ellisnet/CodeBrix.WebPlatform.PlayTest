using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Prerendering;

public class PrerenderCheckOptionsTests
{
    [Fact]
    public void Copy_constructor_copies_every_option()
    {
        //Arrange
        var options = new PrerenderCheckOptions { AllowNotPrerendered = true, PagesAtOnce = 7, Timeout = 1234 };

        //Act
        var copy = new PrerenderCheckOptions(options);

        //Assert
        typeof(PrerenderCheckOptions).GetProperties().Should().OnlyContain(p => p.GetValue(copy) != null && p.GetValue(copy).Equals(p.GetValue(options)));
    }

    [Fact]
    public void Copy_constructor_of_null_leaves_every_option_unset()
        => typeof(PrerenderCheckOptions).GetProperties().Should().OnlyContain(p => p.GetValue(new PrerenderCheckOptions(null)) == null);
}
