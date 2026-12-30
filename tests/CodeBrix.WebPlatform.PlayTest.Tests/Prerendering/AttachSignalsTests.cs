using CodeBrix.WebPlatform.PlayTest.Prerendering;
using CodeBrix.WebPlatform.PlayTest.Tests.Support;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Prerendering;

/// <summary>Whether the document a server sent carries the mark of a prerendered page.</summary>
public class AttachSignalsTests
{
    [Theory]
    [InlineData("<html><body><div id=\"main\" data-attach=\"145:0011223344556677\"></div></body></html>")]
    [InlineData("<div data-attach></div>")]
    [InlineData("<div\n\tid = 'main'\n data-attach = '1:2'>")]
    [InlineData("<div class=a/b DATA-ATTACH=1:2>")]
    [InlineData("<title>a < b</title><!-- <p> --><script>if (a<b) { '</p>' }</script><DIV id=main data-attach>")]
    [InlineData("a < b <br/><div title=\"x > y\" data-attach>")]
    public void IsMarked_finds_the_attribute_of_an_element(string html) => AttachSignals.IsMarked(html).Should().BeTrue();

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("<")]
    [InlineData("<div")]
    [InlineData("<div title=\"never closed data-attach>")]
    [InlineData("<!-- never closed <div data-attach>")]
    [InlineData("<script>never closed <div data-attach>")]
    [InlineData("<html><body><div id=\"main\"></div></body></html>")]
    [InlineData("<div data-attached=\"1\" data-attach-x other-data-attach></div data-attach>")]
    [InlineData(PrerenderedSite.MentionsTheMark)]
    public void IsMarked_is_false_for_a_document_that_only_mentions_it(string html) => AttachSignals.IsMarked(html).Should().BeFalse();
}
