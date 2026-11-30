using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Tests.Support;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Network;

/// <summary>Console messages and uncaught page errors: the events of the page and the context, the waits, what the page keeps.</summary>
[Trait("Category", "Integration")]
public class ConsoleMessageImplTests
{
    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task Console_event_reports_each_level_with_its_text_and_location(Browser browser)
    {
        //Arrange
        var (context, page) = await RequestImplTests.NetworkAsync(browser);
        await using var owner = context;
        var messages = new ConcurrentQueue<IConsoleMessage>();
        page.Console += (_, m) => { if (m.Text.StartsWith("PlayTest ", StringComparison.Ordinal)) { messages.Enqueue(m); } };

        //Act
        foreach (var level in new[] { "log", "info", "warn", "error" })
        {
            await page.RunAndWaitForConsoleMessageAsync(() => page.GetByTestId("console-" + level).ClickAsync(), new() { Predicate = m => m.Text.StartsWith("PlayTest ", StringComparison.Ordinal) });
        }
        await context.BrowserImpl.Dispatcher.DrainAsync();

        //Assert
        messages.Select(m => m.Type).Should().Equal("log", "info", "warning", "error");
        messages.Select(m => m.Text).Should().Equal("PlayTest log line", "PlayTest info line", "PlayTest warning line", "PlayTest error line");
        messages.Should().OnlyContain(m => m.Page == page && m.Timestamp > 0 && Regex.IsMatch(m.Location, ":\\d+:\\d+$"));
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task The_text_joins_the_previews_of_the_arguments(Browser browser)
    {
        //Arrange
        var (context, page) = await RequestImplTests.NetworkAsync(browser);
        await using var owner = context;

        //Act
        var message = await context.RunAndWaitForConsoleMessageAsync(
            () => page.EvaluateAsync("() => console.log('values', 5, true, null, {a: 1, b: 'x'}, [1, 2])"),
            new() { Predicate = m => m.Text.StartsWith("values", StringComparison.Ordinal) });

        //Assert
        message.Type.Should().Be("log");
        message.Text.Should().Be("values 5 true null {a: 1, b: x} [1, 2]");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task Context_Console_event_and_WaitForConsoleMessageAsync_with_a_predicate(Browser browser)
    {
        //Arrange
        var (context, page) = await RequestImplTests.NetworkAsync(browser);
        await using var owner = context;
        var fromContext = new TaskCompletionSource<IConsoleMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
        context.Console += (_, m) => { if (m.Type == "warning") { fromContext.TrySetResult(m); } };
        var waiting = page.WaitForConsoleMessageAsync(new() { Predicate = m => m.Type == "warning" });

        //Act
        await page.GetByTestId("console-warn").ClickAsync();
        var waited = await waiting;

        //Assert
        waited.Text.Should().Be("PlayTest warning line");
        (await fromContext.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken)).Should().BeSameAs(waited);
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task PageError_reports_an_uncaught_error_and_PageErrorsAsync_keeps_it(Browser browser)
    {
        //Arrange
        var (context, page) = await RequestImplTests.NetworkAsync(browser);
        await using var owner = context;
        var error = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        page.PageError += (_, e) => error.TrySetResult(e);

        //Act
        await page.GetByTestId("throw-error").ClickAsync();
        var text = await error.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        var kept = await page.PageErrorsAsync();

        //Assert
        text.Should().StartWith("Error: PlayTest Site deliberate uncaught error");
        text.Should().Contain("\n    at ");
        kept.Should().Contain(text);
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task ConsoleMessagesAsync_and_PageErrorsAsync_keep_what_came_since_the_last_navigation(Browser browser)
    {
        //Arrange
        var (context, page) = await RequestImplTests.NetworkAsync(browser);
        await using var owner = context;
        await page.RunAndWaitForConsoleMessageAsync(() => page.GetByTestId("console-log").ClickAsync(), new() { Predicate = m => m.Text == "PlayTest log line" });
        var before = await page.ConsoleMessagesAsync();

        //Act
        await page.ReloadAsync();
        await BrowserTest.WaitForTitleAsync(page, "Network - PlayTest Site");
        await page.RunAndWaitForConsoleMessageAsync(() => page.GetByTestId("console-info").ClickAsync(), new() { Predicate = m => m.Text == "PlayTest info line" });
        var after = await page.ConsoleMessagesAsync();

        //Assert
        before.Should().Contain(m => m.Text == "PlayTest log line");
        after.Should().Contain(m => m.Text == "PlayTest info line");
        after.Should().NotContain(m => m.Text == "PlayTest log line");
        (await page.PageErrorsAsync()).Should().BeEmpty();
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task WaitForConsoleMessageAsync_times_out_with_the_familiar_message(Browser browser)
    {
        //Arrange
        var (context, page) = await BrowserTest.NewPageAsync(browser);
        await using var owner = context;

        //Act
        Func<Task> act = () => page.WaitForConsoleMessageAsync(new() { Timeout = 300 });

        //Assert
        (await act.Should().ThrowAsync<TimeoutException>()).Which.Message.Should().Contain("Timeout 300ms exceeded").And.Contain("\"console\"");
    }
}
