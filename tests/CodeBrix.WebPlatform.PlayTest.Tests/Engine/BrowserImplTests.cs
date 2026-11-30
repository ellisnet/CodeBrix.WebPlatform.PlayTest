using System;
using System.Linq;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Engine;
using CodeBrix.WebPlatform.PlayTest.Tests.Support;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Engine;

[Trait("Category", "Integration")]
public class BrowserImplTests
{
    private static async Task<(IPlayTest PlayTest, IBrowser Browser)> LaunchOwnAsync(Browser browser)
    {
        var playTest = await PlayTest.CreateAsync();
        var launched = await SharedBrowsers.TypeOf(playTest, browser).LaunchAsync(SharedBrowsers.LaunchOptions(browser));
        return (playTest, launched);
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task BrowserType_and_Version_describe_the_launched_browser(Browser browser)
    {
        //Act
        var shared = await SharedBrowsers.GetAsync(browser);

        //Assert
        shared.BrowserType.Name.Should().Be(browser == Browser.Firefox ? "firefox" : "chromium");
        shared.Version.Should().MatchRegex(@"^\d+\.\d+");
        shared.IsConnected.Should().BeTrue();
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task NewContextAsync_lists_the_context_and_raises_the_Context_event(Browser browser)
    {
        //Arrange
        var shared = await SharedBrowsers.GetAsync(browser);
        var seen = new System.Collections.Concurrent.ConcurrentBag<IBrowserContext>();
        void OnContext(object sender, IBrowserContext context) => seen.Add(context);
        shared.Context += OnContext;
        try
        {
            //Act
            await using var context = await shared.NewContextAsync();
            await ((BrowserImpl)shared).Dispatcher.DrainAsync();

            //Assert
            seen.Should().Contain(context);
            shared.Contexts.Should().Contain(context);
            context.Browser.Should().BeSameAs(shared);
        }
        finally
        {
            shared.Context -= OnContext;
        }
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task NewPageAsync_page_owns_its_context_and_closing_the_page_closes_it(Browser browser)
    {
        //Arrange
        var shared = await SharedBrowsers.GetAsync(browser);

        //Act
        var page = await shared.NewPageAsync();
        var context = page.Context;
        var listed = shared.Contexts.Contains(context);
        await page.CloseAsync();

        //Assert
        listed.Should().BeTrue();
        context.IsClosed.Should().BeTrue();
        shared.Contexts.Should().NotContain(context);
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task NewPageAsync_context_refuses_a_second_page(Browser browser)
    {
        //Arrange
        var shared = await SharedBrowsers.GetAsync(browser);
        await using var page = await shared.NewPageAsync();

        //Act
        Func<Task> act = () => page.Context.NewPageAsync();

        //Assert
        (await act.Should().ThrowAsync<PlayTestException>()).Which.Message.Should().Contain("NewContextAsync");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task CloseAsync_twice_is_harmless_and_raises_Disconnected_once(Browser browser)
    {
        //Arrange
        var (playTest, launched) = await LaunchOwnAsync(browser);
        using var owner = playTest;
        int disconnected = 0;
        var raised = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        launched.Disconnected += (_, _) =>
        {
            System.Threading.Interlocked.Increment(ref disconnected);
            raised.TrySetResult(true);
        };

        //Act
        await launched.CloseAsync();
        await launched.CloseAsync();
        await raised.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        await ((BrowserImpl)launched).Dispatcher.DrainAsync();

        //Assert
        disconnected.Should().Be(1);
        launched.IsConnected.Should().BeFalse();
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task Operations_after_close_fail_with_the_target_closed_message(Browser browser)
    {
        //Arrange
        var (playTest, launched) = await LaunchOwnAsync(browser);
        using var owner = playTest;
        var context = await launched.NewContextAsync();
        var page = await context.NewPageAsync();
        await launched.CloseAsync();

        //Act
        Func<Task> newContext = () => launched.NewContextAsync();
        Func<Task> newPage = () => context.NewPageAsync();
        Func<Task> title = () => page.TitleAsync();

        //Assert
        (await newContext.Should().ThrowAsync<PlayTestException>()).Which.Message.Should().Be("Target page, context or browser has been closed");
        (await newPage.Should().ThrowAsync<PlayTestException>()).Which.Message.Should().Be("Target page, context or browser has been closed");
        (await title.Should().ThrowAsync<PlayTestException>()).Which.Message.Should().Be("Target page, context or browser has been closed");
        page.IsClosed.Should().BeTrue();
        context.IsClosed.Should().BeTrue();
    }

    [Fact]
    public async Task CloseAsync_reason_becomes_the_message_of_later_operations()
    {
        //Arrange
        var (playTest, launched) = await LaunchOwnAsync(Browser.Chrome);
        using var owner = playTest;
        var page = await launched.NewPageAsync();
        await launched.CloseAsync(new BrowserCloseOptions { Reason = "The test is over." });

        //Act
        Func<Task> act = () => page.GotoAsync("about:blank");

        //Assert
        (await act.Should().ThrowAsync<PlayTestException>()).Which.Message.Should().Be("The test is over.");
    }
}
