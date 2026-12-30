using System;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Protocols;
using CodeBrix.WebPlatform.PlayTest.Tests.Support;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Protocols;

/// <summary>Half a character in a browser's message: the helper by itself, and what a caller reads on each browser.</summary>
public class LoneSurrogatesTests
{
    [Theory]
    [InlineData("\"a\\ud808\\u2026\"", "a\ufffd…")]                              // a pair cut in two and shortened with an ellipsis
    [InlineData("\"\\uD808\"", "\ufffd")]                                        // at the end, upper-case digits
    [InlineData("\"\\udc00b\"", "\ufffdb")]                                      // a second half alone
    [InlineData("\"\\udc00\\ud808\"", "\ufffd\ufffd")]                           // the halves the wrong way round
    [InlineData("\"\\ud808\\ud808\\udc00\"", "\ufffd\U00012000")]                // a lone half before a whole character
    [InlineData("\"\\ud808\\n\\\\\"", "\ufffd\n\\")]                             // other escapes after it
    [InlineData("\"\\ud808\\\\udc00\"", "\ufffd\\udc00")]                        // an escaped backslash, not the other half
    [InlineData("\"\\ud808𒀀\"", "\ufffd\U00012000")]                             // before a character that is not escaped
    public void Replace_makes_a_lone_half_the_replacement_character(string json, string expected)
    {
        //Arrange
        var bytes = Encoding.UTF8.GetBytes(json);

        //Act
        int replaced = LoneSurrogates.Replace(bytes);

        //Assert
        replaced.Should().Be(expected.Count(c => c == '\ufffd'));
        JsonSerializer.Deserialize<string>(bytes).Should().Be(expected);
    }

    [Theory]
    [InlineData("")]
    [InlineData("{\"text\":\"\\ud808\\udc00 \\uD83D\\uDE00 \\u00d8 \\ufffd 𒀀 😀 \\\\ud808 \\\\\\\\udc00 \\\"\\n\\/\",\"n\":[1,true,null]}")]
    [InlineData("\"\\ud7ff\\ue000\\u0d80\"")]
    [InlineData("\"\\")]
    [InlineData("\"\\ud80")]
    public void Replace_leaves_a_well_formed_or_unfinished_text_alone(string json)
    {
        //Arrange
        var bytes = Encoding.UTF8.GetBytes(json);

        //Act
        int replaced = LoneSurrogates.Replace(bytes);

        //Assert
        replaced.Should().Be(0);
        Encoding.UTF8.GetString(bytes).Should().Be(json);
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    [Trait("Category", "Integration")]
    public async Task A_page_with_a_long_text_outside_the_first_plane_can_be_read(Browser browser)
    {
        // Chrome and Edge shorten a long text node in the DOM they send. With one letter more in front, the cut falls
        // between the two halves of a sign on one page or on the other, wherever the limit is.
        //Arrange
        await using var site = await PrerenderedSite.StartAsync();
        var (context, page) = await BrowserTest.NewPageAsync(browser);
        await using var owner = context;

        for (int letters = 0; letters < 2; letters++)
        {
            //Act
            await page.GotoAsync(site.Url + "long-text/" + letters);
            var sign = page.GetByTestId("sign");
            var content = await page.GetByTestId("long").TextContentAsync();
            var inner = await page.GetByTestId("long").InnerTextAsync();
            var html = await page.GetByTestId("long").InnerHTMLAsync();
            var whole = PrerenderedSite.LongText(letters);

            //Assert
            content.Should().StartWith(whole.Substring(0, letters + 2000), "the text begins as the page has it");
            inner.Should().Be(whole);
            html.Should().Be(whole);
            (await sign.TextContentAsync()).Should().Be("𒀀 😀");
            (await sign.GetAttributeAsync("title")).Should().Be("𒀭");
            (await page.GetByText("𒀀 😀").CountAsync()).Should().Be(1);
            await Assertions.Expect(sign).ToHaveTextAsync("𒀀 😀");
            await Assertions.Expect(page.GetByTestId("long")).ToContainTextAsync("𒀀𒀀𒀀");
            await Assertions.Expect(page.GetByTestId("long")).ToHaveTextAsync(whole, new() { UseInnerText = true });
        }
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    [Trait("Category", "Integration")]
    public async Task Half_a_character_of_the_page_itself_reads_as_the_replacement_character(Browser browser)
    {
        //Arrange
        await using var site = await PrerenderedSite.StartAsync();
        var (context, page) = await BrowserTest.NewPageAsync(browser);
        await using var owner = context;
        await page.GotoAsync(site.Url + "long-text/0");
        var written = new TaskCompletionSource<IConsoleMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
        page.Console += (_, message) => written.TrySetResult(message);
        var thrown = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        page.PageError += (_, error) => thrown.TrySetResult(error);
        Func<Task> failing = () => page.EvaluateAsync("() => { throw new Error('refused \\ud808'); }");

        //Act
        var text = await page.EvaluateAsync<string>("() => 'a\\ud808'");
        var named = await page.EvaluateAsync<JsonElement>("() => ({ ['k\\udc00']: ['\\ud808', '\\ud808\\udc00'] })");
        await page.EvaluateAsync("""
            () => {
                const sign = document.querySelector('[data-testid=sign]');
                sign.title = 't\ud808';
                sign.textContent = 'x\udc00';
                console.log('written \ud808');
                setTimeout(() => { throw new Error('thrown \ud808'); }, 0);
            }
            """);

        //Assert
        text.Should().Be("a\ufffd");
        named.GetRawText().Should().NotContain("\\ud808\"");
        named.GetProperty("k\ufffd").EnumerateArray().Select(e => e.GetString()).Should().Equal("\ufffd", "\U00012000");
        (await page.GetByTestId("sign").GetAttributeAsync("title")).Should().Be("t\ufffd");
        (await page.GetByTestId("sign").TextContentAsync()).Should().Be("x\ufffd");
        (await written.Task.WaitAsync(BrowserTest.RenderTimeout, TestContext.Current.CancellationToken)).Text.Should().Be("written \ufffd");
        (await thrown.Task.WaitAsync(BrowserTest.RenderTimeout, TestContext.Current.CancellationToken)).Should().Contain("thrown \ufffd");
        (await failing.Should().ThrowAsync<PlayTestException>()).Which.Message.Should().Contain("refused \ufffd");
    }
}
