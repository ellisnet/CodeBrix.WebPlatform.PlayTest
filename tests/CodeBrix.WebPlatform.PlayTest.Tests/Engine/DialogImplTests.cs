using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Engine;
using CodeBrix.WebPlatform.PlayTest.Tests.Support;
using SilverAssertions;
using Xunit;
using static CodeBrix.WebPlatform.PlayTest.Assertions;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Engine;

/// <summary>JavaScript dialogs on the fixture's Dialogs page: every type accepted and dismissed, prompt text, the default answer, beforeunload.</summary>
[Trait("Category", "Integration")]
public class DialogImplTests
{
    private static Task<(BrowserContextImpl Context, PageImpl Page)> DialogsAsync(Browser browser)
        => BrowserTest.OpenAsync(browser, "/dialogs", "Dialogs");

    private static ILocator Status(IPage page) => page.GetByTestId("dialogs-status");

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task AcceptAsync_closes_an_alert_handed_to_the_page_Dialog_handler(Browser browser)
    {
        //Arrange
        var (context, page) = await DialogsAsync(browser);
        await using var owner = context;
        IDialog seen = null;
        page.Dialog += async (_, dialog) =>
        {
            seen = dialog;
            await dialog.AcceptAsync();
        };

        //Act
        await page.GetByRole(AriaRole.Button, new() { Name = "Show alert" }).ClickAsync();

        //Assert
        await Expect(Status(page)).ToHaveTextAsync("Alert closed");
        seen.Type.Should().Be("alert");
        seen.Message.Should().Be("Hello from the PlayTest Site");
        seen.DefaultValue.Should().Be("");
        seen.Page.Should().BeSameAs(page);
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task A_confirm_is_accepted_or_dismissed_by_the_handler(Browser browser)
    {
        //Arrange
        var (context, page) = await DialogsAsync(browser);
        await using var owner = context;
        var accept = true;
        string type = null;
        string message = null;
        page.Dialog += async (_, dialog) =>
        {
            type = dialog.Type;
            message = dialog.Message;
            if (accept)
            {
                await dialog.AcceptAsync();
            }
            else
            {
                await dialog.DismissAsync();
            }
        };
        var confirm = page.GetByRole(AriaRole.Button, new() { Name = "Show confirm" });

        //Act
        await confirm.ClickAsync();
        await Expect(Status(page)).ToHaveTextAsync("Confirm result: true");
        accept = false;
        await confirm.ClickAsync();

        //Assert
        await Expect(Status(page)).ToHaveTextAsync("Confirm result: false");
        type.Should().Be("confirm");
        message.Should().Be("Do you agree?");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task A_prompt_is_answered_with_text_or_dismissed(Browser browser)
    {
        //Arrange
        var (context, page) = await DialogsAsync(browser);
        await using var owner = context;
        string answer = "Ada";
        string defaultValue = null;
        page.Dialog += async (_, dialog) =>
        {
            defaultValue = dialog.DefaultValue;
            if (answer == null)
            {
                await dialog.DismissAsync();
            }
            else
            {
                await dialog.AcceptAsync(answer);
            }
        };
        var prompt = page.GetByRole(AriaRole.Button, new() { Name = "Show prompt" });

        //Act
        await prompt.ClickAsync();
        await Expect(Status(page)).ToHaveTextAsync("Prompt result: Ada");
        answer = null;
        await prompt.ClickAsync();

        //Assert
        await Expect(Status(page)).ToHaveTextAsync("Prompt result: (cancelled)");
        defaultValue.Should().Be("Guest");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task Without_a_handler_every_dialog_is_dismissed(Browser browser)
    {
        //Arrange
        var (context, page) = await DialogsAsync(browser);
        await using var owner = context;

        //Act
        await page.GetByRole(AriaRole.Button, new() { Name = "Show alert" }).ClickAsync();
        await Expect(Status(page)).ToHaveTextAsync("Alert closed");
        await page.GetByRole(AriaRole.Button, new() { Name = "Show confirm" }).ClickAsync();
        await Expect(Status(page)).ToHaveTextAsync("Confirm result: false");
        await page.GetByRole(AriaRole.Button, new() { Name = "Show prompt" }).ClickAsync();

        //Assert
        await Expect(Status(page)).ToHaveTextAsync("Prompt result: (cancelled)");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task The_context_Dialog_handler_comes_first_and_DialogClosed_follows(Browser browser)
    {
        //Arrange
        var (context, page) = await DialogsAsync(browser);
        await using var owner = context;
        var order = new ConcurrentQueue<string>();
        var closed = new TaskCompletionSource<IDialog>(TaskCreationOptions.RunContinuationsAsynchronously);
        context.Dialog += (_, dialog) => order.Enqueue("context " + dialog.Type);
        page.Dialog += async (_, dialog) =>
        {
            order.Enqueue("page " + dialog.Type);
            await dialog.AcceptAsync();
        };
        context.DialogClosed += (_, dialog) => order.Enqueue("context closed");
        page.DialogClosed += (_, dialog) => closed.TrySetResult(dialog);

        //Act
        await page.GetByRole(AriaRole.Button, new() { Name = "Show confirm" }).ClickAsync();
        var dialogClosed = await closed.Task.WaitAsync(TimeSpan.FromSeconds(20), TestContext.Current.CancellationToken);

        //Assert
        await Expect(Status(page)).ToHaveTextAsync("Confirm result: true");
        order.Should().Equal("context confirm", "page confirm", "context closed");
        dialogClosed.Type.Should().Be("confirm");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task A_dialog_is_answered_once(Browser browser)
    {
        //Arrange
        var (context, page) = await DialogsAsync(browser);
        await using var owner = context;
        var second = new TaskCompletionSource<Exception>(TaskCreationOptions.RunContinuationsAsynchronously);
        page.Dialog += async (_, dialog) =>
        {
            await dialog.DismissAsync();
            try
            {
                await dialog.AcceptAsync();
                second.TrySetResult(null);
            }
            catch (Exception ex)
            {
                second.TrySetResult(ex);
            }
        };

        //Act
        await page.GetByRole(AriaRole.Button, new() { Name = "Show confirm" }).ClickAsync();
        var error = await second.Task.WaitAsync(TimeSpan.FromSeconds(20), TestContext.Current.CancellationToken);

        //Assert
        error.Should().BeOfType<PlayTestException>().Which.Message.Should().Be("Cannot accept dialog which is already handled!");
        await Expect(Status(page)).ToHaveTextAsync("Confirm result: false");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task An_action_that_opens_a_dialog_ends_once_the_handler_answers_and_its_call_log_says_why_it_waited(Browser browser)
    {
        //Arrange
        var (context, page) = await DialogsAsync(browser);
        await using var owner = context;
        page.Dialog += async (_, dialog) =>
        {
            // Answered late, from the handler: the click that opened the dialog waits for it.
            await Task.Delay(300);
            await dialog.AcceptAsync("late");
        };

        //Act
        await page.GetByRole(AriaRole.Button, new() { Name = "Show prompt" }).ClickAsync();

        //Assert
        await Expect(Status(page)).ToHaveTextAsync("Prompt result: late");
        context.Events.Snapshot().Should().Contain(e => e.Kind == EventKind.Lifecycle && e.Name == "dialog opened" && e.Target == "prompt: What is your name?");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task CloseAsync_with_RunBeforeUnload_raises_beforeunload_and_a_dismissal_keeps_the_page(Browser browser)
    {
        //Arrange
        var (context, page) = await DialogsAsync(browser);
        await using var owner = context;
        await page.GetByLabel("Warn before leaving the page").CheckAsync();
        await Expect(Status(page)).ToHaveTextAsync("Warn before leaving: true");
        var raised = new TaskCompletionSource<IDialog>(TaskCreationOptions.RunContinuationsAsynchronously);
        page.Dialog += (_, dialog) => raised.TrySetResult(dialog);

        //Act
        await page.CloseAsync(new() { RunBeforeUnload = true });
        var dialog = await raised.Task.WaitAsync(TimeSpan.FromSeconds(20), TestContext.Current.CancellationToken);
        await dialog.DismissAsync();

        //Assert
        dialog.Type.Should().Be("beforeunload");
        page.IsClosed.Should().BeFalse();
        await Expect(page.GetByTestId("page-heading")).ToHaveTextAsync("Dialogs");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task CloseAsync_with_RunBeforeUnload_closes_the_page_once_beforeunload_is_accepted(Browser browser)
    {
        //Arrange
        var (context, page) = await DialogsAsync(browser);
        await using var owner = context;
        await page.GetByLabel("Warn before leaving the page").CheckAsync();
        await Expect(Status(page)).ToHaveTextAsync("Warn before leaving: true");
        var closed = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        page.Close += (_, _) => closed.TrySetResult(true);
        page.Dialog += async (_, dialog) => await dialog.AcceptAsync();

        //Act
        await page.CloseAsync(new() { RunBeforeUnload = true });
        await closed.Task.WaitAsync(TimeSpan.FromSeconds(20), TestContext.Current.CancellationToken);

        //Assert
        page.IsClosed.Should().BeTrue();
        context.Pages.Should().BeEmpty();
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task Without_a_handler_beforeunload_is_accepted_and_the_page_closes(Browser browser)
    {
        //Arrange
        var (context, page) = await DialogsAsync(browser);
        await using var owner = context;
        await page.GetByLabel("Warn before leaving the page").CheckAsync();
        await Expect(Status(page)).ToHaveTextAsync("Warn before leaving: true");
        var closed = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        page.Close += (_, _) => closed.TrySetResult(true);

        //Act
        await page.CloseAsync(new() { RunBeforeUnload = true });
        await closed.Task.WaitAsync(TimeSpan.FromSeconds(20), TestContext.Current.CancellationToken);

        //Assert
        page.IsClosed.Should().BeTrue();
        context.Events.Snapshot().Where(e => e.Name == "dialog accepted").Should().ContainSingle().Which.Target.Should().StartWith("beforeunload");
    }
}
