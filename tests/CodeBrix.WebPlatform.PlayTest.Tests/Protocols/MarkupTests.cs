using CodeBrix.WebPlatform.PlayTest.Protocols;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Protocols;

public class MarkupTests
{
    [Fact]
    public void Markup_inner_from_outer_skips_the_start_tag_even_with_a_greater_than_sign_in_an_attribute()
        => Markup.InnerFromOuter("<p title=\"a > b\" data-x=\"&quot;\">Nested <strong>bold</strong></p>", "p").Should().Be("Nested <strong>bold</strong>");
}
