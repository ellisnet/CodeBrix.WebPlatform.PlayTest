using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Tests.Support;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Engine;

public partial class PageImplTests
{
    public sealed class Product
    {
        public string Name { get; set; }

        public int Price { get; set; }

        public List<string> Tags { get; set; }
    }

    private static async Task<(IAsyncDisposable Owner, IPage Page)> OpenHomeAsync(Browser browser)
    {
        var (context, page) = await BrowserTest.NewPageAsync(browser);
        await page.GotoAsync(await BrowserTest.SiteUrlAsync("/"));
        return (context, page);
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task EvaluateAsync_converts_primitives(Browser browser)
    {
        //Arrange
        var (owner, page) = await OpenHomeAsync(browser);
        await using var lease = owner;

        //Act
        var number = await page.EvaluateAsync<int>("6 * 7");
        var fraction = await page.EvaluateAsync<double>("1 / 4");
        var text = await page.EvaluateAsync<string>("'Play' + 'Test'");
        var truth = await page.EvaluateAsync<bool>("1 < 2");
        var nothing = await page.EvaluateAsync<string>("null");
        var notANumber = await page.EvaluateAsync<double>("NaN");
        var big = await page.EvaluateAsync<long>("2 ** 40");

        //Assert
        number.Should().Be(42);
        fraction.Should().Be(0.25);
        text.Should().Be("PlayTest");
        truth.Should().BeTrue();
        nothing.Should().BeNull();
        double.IsNaN(notANumber).Should().BeTrue();
        big.Should().Be(1099511627776L);
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task EvaluateAsync_converts_arrays_dictionaries_and_objects(Browser browser)
    {
        //Arrange
        var (owner, page) = await OpenHomeAsync(browser);
        await using var lease = owner;

        //Act
        var array = await page.EvaluateAsync<int[]>("[1, 2, 3]");
        var list = await page.EvaluateAsync<List<string>>("['a', 'b']");
        var dictionary = await page.EvaluateAsync<Dictionary<string, int>>("({ one: 1, two: 2 })");
        var product = await page.EvaluateAsync<Product>("({ name: 'Apple', price: 3, tags: ['fruit', 'red'] })");
        var nested = await page.EvaluateAsync<Dictionary<string, Dictionary<string, int[]>>>("({ outer: { inner: [4, 5] } })");

        //Assert
        array.Should().Equal(1, 2, 3);
        list.Should().Equal("a", "b");
        dictionary["one"].Should().Be(1);
        dictionary["two"].Should().Be(2);
        product.Name.Should().Be("Apple");
        product.Price.Should().Be(3);
        product.Tags.Should().Equal("fruit", "red");
        nested["outer"]["inner"].Should().Equal(4, 5);
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task EvaluateAsync_returns_json_and_null_for_undefined(Browser browser)
    {
        //Arrange
        var (owner, page) = await OpenHomeAsync(browser);
        await using var lease = owner;

        //Act
        var json = await page.EvaluateAsync("({ title: document.title, count: 2 })");
        var element = await page.EvaluateAsync<JsonElement>("[true, 'x']");
        var undefinedValue = await page.EvaluateAsync("undefined");

        //Assert
        json.Should().NotBeNull();
        json.Value.GetProperty("count").GetInt32().Should().Be(2);
        json.Value.TryGetProperty("title", out _).Should().BeTrue();
        element.ValueKind.Should().Be(JsonValueKind.Array);
        element[1].GetString().Should().Be("x");
        undefinedValue.Should().BeNull();
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task EvaluateAsync_calls_a_function_with_its_argument(Browser browser)
    {
        //Arrange
        var (owner, page) = await OpenHomeAsync(browser);
        await using var lease = owner;

        //Act
        var arrow = await page.EvaluateAsync<int>("x => x * 2", 21);
        var withObject = await page.EvaluateAsync<string>("({ name, count }) => name + ':' + count", new { name = "apples", count = 3 });
        var withArray = await page.EvaluateAsync<int>("values => values.reduce((a, b) => a + b, 0)", new[] { 1, 2, 3, 4 });
        var keyword = await page.EvaluateAsync<string>("function (text) { return text.toUpperCase(); }", "shout");
        var noArgument = await page.EvaluateAsync<int>("() => 7");
        var spaced = await page.EvaluateAsync<int>("   (a) => a + 1   ", 1);

        //Assert
        arrow.Should().Be(42);
        withObject.Should().Be("apples:3");
        withArray.Should().Be(10);
        keyword.Should().Be("SHOUT");
        noArgument.Should().Be(7);
        spaced.Should().Be(2);
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task EvaluateAsync_awaits_promises(Browser browser)
    {
        //Arrange
        var (owner, page) = await OpenHomeAsync(browser);
        await using var lease = owner;

        //Act
        var fromAsyncFunction = await page.EvaluateAsync<int>("async x => { await new Promise(r => setTimeout(r, 50)); return x + 1; }", 41);
        var fromPromise = await page.EvaluateAsync<string>("new Promise(r => setTimeout(() => r('later'), 50))");
        var fromFetch = await page.EvaluateAsync<string>("fetch('/api/network/fast').then(r => r.json()).then(j => j.message)");

        //Assert
        fromAsyncFunction.Should().Be(42);
        fromPromise.Should().Be("later");
        fromFetch.Should().Be("fast");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task EvaluateAsync_surfaces_a_thrown_error_with_the_page_message(Browser browser)
    {
        //Arrange
        var (owner, page) = await OpenHomeAsync(browser);
        await using var lease = owner;

        //Act
        Func<Task> thrown = () => page.EvaluateAsync("() => { throw new Error('PlayTest deliberate failure'); }");
        Func<Task> thrownByExpression = () => page.EvaluateAsync<int>("missingFunction()");

        //Assert
        (await thrown.Should().ThrowAsync<PlayTestException>()).Which.Message.Should().Contain("Error: PlayTest deliberate failure");
        (await thrownByExpression.Should().ThrowAsync<PlayTestException>()).Which.Message.Should().Contain("missingFunction");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task EvaluateAsync_surfaces_a_rejected_promise(Browser browser)
    {
        //Arrange
        var (owner, page) = await OpenHomeAsync(browser);
        await using var lease = owner;

        //Act
        Func<Task> rejected = () => page.EvaluateAsync("async () => { throw new Error('PlayTest rejected'); }");
        Func<Task> rejectedValue = () => page.EvaluateAsync("Promise.reject(new Error('PlayTest rejected value'))");

        //Assert
        (await rejected.Should().ThrowAsync<PlayTestException>()).Which.Message.Should().Contain("PlayTest rejected");
        (await rejectedValue.Should().ThrowAsync<PlayTestException>()).Which.Message.Should().Contain("PlayTest rejected value");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task EvaluateAsync_result_that_does_not_fit_the_type_fails_readably(Browser browser)
    {
        //Arrange
        var (owner, page) = await OpenHomeAsync(browser);
        await using var lease = owner;

        //Act
        Func<Task> act = () => page.EvaluateAsync<int>("'not a number'");

        //Assert
        (await act.Should().ThrowAsync<PlayTestException>()).Which.Message.Should().Contain("cannot be converted to Int32");
    }
}
