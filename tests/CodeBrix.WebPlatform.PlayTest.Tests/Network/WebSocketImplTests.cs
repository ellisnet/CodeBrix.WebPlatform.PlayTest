using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Protocols;
using CodeBrix.WebPlatform.PlayTest.Tests.Support;
using SilverAssertions;
using Xunit;
using static CodeBrix.WebPlatform.PlayTest.Assertions;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Network;

/// <summary>
/// WebSockets: the page's WebSocket event on every browser; frames and closing on Chrome and Edge, the declared gaps on
/// Firefox; and two signed-in users in two contexts talking through the fixture's SignalR hub.
/// </summary>
[Trait("Category", "Integration")]
public class WebSocketImplTests
{
    /// <summary>Chrome and Edge, as far as the run covers them (frames and closing are not reported by Firefox).</summary>
    public static TheoryData<Browser> Chromium
    {
        get
        {
            var data = new TheoryData<Browser>();
            foreach (var browser in AllBrowsers.Selected().Where(b => b != Browser.Firefox))
            {
                data.Add(browser);
            }
            return data;
        }
    }

    private static string Message(Capability capability) => CapabilityTable.NotSupportedMessage(capability, Browser.Firefox);

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task WebSocket_event_reports_the_socket_and_its_address(Browser browser)
    {
        //Arrange
        var (context, page) = await RequestImplTests.NetworkAsync(browser);
        await using var owner = context;
        var requests = new ConcurrentQueue<IRequest>();
        page.Request += (_, r) => requests.Enqueue(r);

        //Act
        var socket = await page.RunAndWaitForWebSocketAsync(() => page.GetByTestId("ws-connect").ClickAsync(), new() { Predicate = s => s.Url.EndsWith("/api/ws/echo", StringComparison.Ordinal) });
        await BrowserTest.WaitForTextAsync(page, "ws-state", "WebSocket: open");
        await context.BrowserImpl.Dispatcher.DrainAsync();

        //Assert
        socket.Url.Should().Be("ws://" + new Uri(await BrowserTest.SiteUrlAsync("/")).Authority + "/api/ws/echo");
        requests.Should().NotContain(r => r.Url.Contains("/api/ws/echo", StringComparison.Ordinal));
    }

    [Theory]
    [MemberData(nameof(Chromium))]
    public async Task Frames_and_closing_are_reported_on_chrome_and_edge(Browser browser)
    {
        //Arrange
        var (context, page) = await RequestImplTests.NetworkAsync(browser);
        await using var owner = context;
        var sent = new ConcurrentQueue<string>();
        var received = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var closed = new TaskCompletionSource<IWebSocket>(TaskCreationOptions.RunContinuationsAsynchronously);
        var socket = await page.RunAndWaitForWebSocketAsync(() => page.GetByTestId("ws-connect").ClickAsync(), new() { Predicate = s => s.Url.EndsWith("/api/ws/echo", StringComparison.Ordinal) });
        socket.FrameSent += (_, f) => sent.Enqueue(f.Text);
        socket.FrameReceived += (_, f) => received.TrySetResult(f.Text);
        socket.Close += (_, s) => closed.TrySetResult(s);
        await BrowserTest.WaitForTextAsync(page, "ws-state", "WebSocket: open");

        //Act
        await page.GetByTestId("ws-text").FillAsync("ping from the test");
        await page.GetByTestId("ws-send").ClickAsync();
        var echo = await received.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        socket.IsClosed.Should().BeFalse();
        await page.GetByTestId("ws-disconnect").ClickAsync();

        //Assert
        echo.Should().Be("echo: ping from the test");
        sent.Should().Contain("ping from the test");
        (await closed.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken)).Should().BeSameAs(socket);
        socket.IsClosed.Should().BeTrue();
    }

    [Fact]
    public async Task Firefox_reports_the_socket_but_fails_its_frames_and_closing_with_the_capability_messages()
    {
        //Arrange
        var (context, page) = await RequestImplTests.NetworkAsync(Browser.Firefox);
        await using var owner = context;
        var socket = await page.RunAndWaitForWebSocketAsync(() => page.GetByTestId("ws-connect").ClickAsync(), new() { Predicate = s => s.Url.EndsWith("/api/ws/echo", StringComparison.Ordinal) });

        //Act
        Action frameSent = () => socket.FrameSent += (_, _) => { };
        Action frameReceived = () => socket.FrameReceived += (_, _) => { };
        Action close = () => socket.Close += (_, _) => { };
        Action error = () => socket.SocketError += (_, _) => { };
        Func<bool> isClosed = () => socket.IsClosed;

        //Assert
        frameSent.Should().Throw<PlayTestNotSupportedException>().WithMessage(Message(Capability.WebSocketFrames));
        frameReceived.Should().Throw<PlayTestNotSupportedException>().WithMessage(Message(Capability.WebSocketFrames));
        close.Should().Throw<PlayTestNotSupportedException>().WithMessage(Message(Capability.WebSocketClose));
        error.Should().Throw<PlayTestNotSupportedException>().WithMessage(Message(Capability.WebSocketClose));
        isClosed.Should().Throw<PlayTestNotSupportedException>().WithMessage(Message(Capability.WebSocketClose));
        await BrowserTest.WaitForTextAsync(page, "ws-state", "WebSocket: open");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task Two_signed_in_users_in_two_contexts_talk_through_the_hub(Browser browser)
    {
        //Arrange
        var alice = await SignedInOnNetworkAsync(browser, "alice");
        await using var aliceOwner = alice.Context;
        var bob = await SignedInOnNetworkAsync(browser, "bob");
        await using var bobOwner = bob.Context;
        var aliceSent = new ConcurrentQueue<string>();
        var bobReceived = new ConcurrentQueue<string>();
        if (browser != Browser.Firefox)
        {
            alice.Hub.FrameSent += (_, f) => aliceSent.Enqueue(f.Text);
            bob.Hub.FrameReceived += (_, f) => bobReceived.Enqueue(f.Text);
        }
        var text = "Hello Bob, from Alice " + Guid.NewGuid().ToString("N").Substring(0, 8);

        //Act
        await alice.Page.GetByTestId("chat-author").FillAsync("alice");
        await alice.Page.GetByTestId("chat-text").FillAsync(text);
        await alice.Page.GetByTestId("chat-send").ClickAsync();

        //Assert
        await Expect(bob.Page.GetByTestId("chat-message").Filter(new() { HasText = text })).ToHaveTextAsync(new System.Text.RegularExpressions.Regex("^#\\d+ alice: " + text + "$"));
        await Expect(alice.Page.GetByTestId("chat-message").Filter(new() { HasText = text })).ToHaveCountAsync(1);
        var aliceSession = (await alice.Context.CookiesAsync()).Single(c => c.Name == "playtest_session").Value;
        var bobSession = (await bob.Context.CookiesAsync()).Single(c => c.Name == "playtest_session").Value;
        aliceSession.Should().NotBe(bobSession);
        alice.Hub.Url.Should().Contain("/api/hubs/chat");
        if (browser != Browser.Firefox)
        {
            await WaitUntilAsync(() => aliceSent.Any(f => f.Contains(text, StringComparison.Ordinal)) && bobReceived.Any(f => f.Contains(text, StringComparison.Ordinal)));
            aliceSent.Should().Contain(f => f.Contains("\"Send\"", StringComparison.Ordinal) && f.Contains(text, StringComparison.Ordinal));
            bobReceived.Should().Contain(f => f.Contains("\"Message\"", StringComparison.Ordinal) && f.Contains(text, StringComparison.Ordinal));
        }
        else
        {
            Action frames = () => bob.Hub.FrameReceived += (_, _) => { };
            frames.Should().Throw<PlayTestNotSupportedException>().WithMessage(Message(Capability.WebSocketFrames));
        }
    }

    private static async Task<(CodeBrix.WebPlatform.PlayTest.Engine.BrowserContextImpl Context, IPage Page, IWebSocket Hub)> SignedInOnNetworkAsync(Browser browser, string user)
    {
        var (context, page) = await BrowserTest.OpenAsync(browser, "/state", "State");
        try
        {
            await page.GetByTestId("user-name").FillAsync(user);
            await page.GetByTestId("password").FillAsync(user + "-password");
            await page.GetByTestId("sign-in").ClickAsync();
            await Expect(page.GetByTestId("signed-in-as")).ToHaveTextAsync("Signed in as " + user);
            var url = await BrowserTest.SiteUrlAsync("/network");
            var hub = await page.RunAndWaitForWebSocketAsync(() => page.GotoAsync(url), new() { Predicate = s => s.Url.Contains("/api/hubs/chat", StringComparison.Ordinal) });
            await BrowserTest.WaitForTitleAsync(page, "Network - PlayTest Site");
            await BrowserTest.WaitForTextAsync(page, "hub-state", "Hub: Connected");
            return (context, page, hub);
        }
        catch
        {
            await context.CloseAsync();
            throw;
        }
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        var limit = DateTime.UtcNow + TimeSpan.FromSeconds(10);
        while (!condition() && DateTime.UtcNow < limit)
        {
            await Task.Delay(50, TestContext.Current.CancellationToken);
        }
    }
}
