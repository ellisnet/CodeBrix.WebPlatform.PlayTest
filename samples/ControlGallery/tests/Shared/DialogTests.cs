using System;
using System.Threading.Tasks;
#if PLAYWRIGHT
using Microsoft.Playwright;
using PlayTestException = Microsoft.Playwright.PlaywrightException;
#else
using CodeBrix.WebPlatform.PlayTest;
#endif
using SilverAssertions;
using Xunit;

namespace ControlGallery.Tests;

/// <summary>
/// The Dialogs and menus page: the browser's alert, confirm and prompt answered by a handler (accepted, dismissed,
/// with prompt text) or by the default that dismisses them, the leave-the-page dialog, a modal dialog of the page, a
/// menu and tabs.
/// </summary>
[Collection(GalleryCollection.Name)]
public sealed class DialogTests(GalleryFixture fixture) : ApplicationTests(fixture)
{
    private ILocator Status => Id("dialogs-status");

    [Fact]
    public async Task An_alert_is_handed_to_the_Dialog_handler_and_accepted()
    {
        await Page.GotoAsync("/dialogs");
        IDialog seen = null;
        Page.Dialog += async (_, dialog) =>
        {
            seen = dialog;
            await dialog.AcceptAsync();
        };

        await Page.GetByRole(AriaRole.Button, new() { Name = "Show alert" }).ClickAsync();

        await Expect(Status).ToHaveTextAsync("Alert closed");
        seen.Should().NotBeNull();
        seen.Type.Should().Be("alert");
        seen.Message.Should().Be("Hello from the Control Gallery");
    }

    [Fact]
    public async Task A_confirm_is_accepted_or_dismissed_by_the_handler()
    {
        await Page.GotoAsync("/dialogs");
        var accept = true;
        Page.Dialog += async (_, dialog) =>
        {
            dialog.Type.Should().Be("confirm");
            dialog.Message.Should().Be("Do you agree?");
            if (accept)
            {
                await dialog.AcceptAsync();
            }
            else
            {
                await dialog.DismissAsync();
            }
        };
        var confirm = Page.GetByRole(AriaRole.Button, new() { Name = "Show confirm" });

        await confirm.ClickAsync();
        await Expect(Status).ToHaveTextAsync("Confirm result: true");

        accept = false;
        await confirm.ClickAsync();
        await Expect(Status).ToHaveTextAsync("Confirm result: false");
    }

    [Fact]
    public async Task A_prompt_is_answered_with_text_or_cancelled()
    {
        await Page.GotoAsync("/dialogs");
        string answer = "Ada";
        string defaultValue = null;
        Page.Dialog += async (_, dialog) =>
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
        var prompt = Page.GetByRole(AriaRole.Button, new() { Name = "Show prompt" });

        await prompt.ClickAsync();
        await Expect(Status).ToHaveTextAsync("Prompt result: Ada");
        defaultValue.Should().Be("Guest");

        answer = null;
        await prompt.ClickAsync();
        await Expect(Status).ToHaveTextAsync("Prompt result: (cancelled)");
    }

    [Fact]
    public async Task Without_a_handler_every_dialog_is_dismissed()
    {
        await Page.GotoAsync("/dialogs");

        await Page.GetByRole(AriaRole.Button, new() { Name = "Show alert" }).ClickAsync();
        await Expect(Status).ToHaveTextAsync("Alert closed");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Show confirm" }).ClickAsync();
        await Expect(Status).ToHaveTextAsync("Confirm result: false");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Show prompt" }).ClickAsync();
        await Expect(Status).ToHaveTextAsync("Prompt result: (cancelled)");
    }

    [Fact]
    public async Task Leaving_a_page_that_warns_raises_the_beforeunload_dialog()
    {
        await Page.GotoAsync("/dialogs");
        await Page.GetByLabel("Warn before leaving the page").CheckAsync();
        await Expect(Status).ToHaveTextAsync("Warn before leaving: true");
        var raised = new TaskCompletionSource<IDialog>();
        Page.Dialog += (_, dialog) => raised.TrySetResult(dialog);

        await Page.CloseAsync(new() { RunBeforeUnload = true });
        var dialog = await raised.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        dialog.Type.Should().Be("beforeunload");
        await dialog.DismissAsync();

        Page.IsClosed.Should().BeFalse();
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Dialogs and menus");
    }

    [Fact]
    public async Task The_modal_dialog_opens_and_closes_with_its_button_or_Escape()
    {
        await Page.GotoAsync("/dialogs");
        var dialog = Page.GetByRole(AriaRole.Dialog, new() { Name = "About the gallery" });
        await Expect(dialog).ToBeHiddenAsync();

        await Page.GetByRole(AriaRole.Button, new() { Name = "Open dialog" }).ClickAsync();
        await Expect(dialog).ToBeVisibleAsync();
        await Expect(Id("dialog-state")).ToHaveTextAsync("Dialog open: true");
        await Page.Keyboard.PressAsync("Escape");
        await Expect(dialog).ToBeHiddenAsync();
        await Expect(Status).ToHaveTextAsync("Dialog cancelled");

        await Page.GetByRole(AriaRole.Button, new() { Name = "Open dialog" }).ClickAsync();
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Close dialog" }).ClickAsync();
        await Expect(dialog).ToBeHiddenAsync();
        await Expect(Id("dialog-state")).ToHaveTextAsync("Dialog open: false");
    }

    [Fact]
    public async Task The_menu_opens_focused_moves_with_the_arrow_keys_and_runs_an_item()
    {
        await Page.GotoAsync("/dialogs");
        var button = Page.GetByRole(AriaRole.Button, new() { Name = "Actions" });
        await Expect(button).ToHaveAttributeAsync("aria-expanded", "false");

        await button.ClickAsync();

        await Expect(Page.GetByRole(AriaRole.Button, new() { Name = "Actions", Expanded = true })).ToBeVisibleAsync();
        var menu = Page.GetByRole(AriaRole.Menu, new() { Name = "Actions" });
        await Expect(menu.GetByRole(AriaRole.Menuitem)).ToHaveTextAsync(new[] { "Copy", "Paste", "Delete" });
        await Expect(menu.GetByRole(AriaRole.Menuitem, new() { Name = "Copy" })).ToBeFocusedAsync();
        await Page.Keyboard.PressAsync("ArrowDown");
        await Expect(menu.GetByRole(AriaRole.Menuitem, new() { Name = "Paste" })).ToBeFocusedAsync();

        await menu.GetByRole(AriaRole.Menuitem, new() { Name = "Delete" }).ClickAsync();
        await Expect(Status).ToHaveTextAsync("Menu: Delete");
        await Expect(menu).ToHaveCountAsync(0);
        await Expect(button).ToHaveAttributeAsync("aria-expanded", "false");
    }

    [Fact]
    public async Task Escape_closes_the_menu_and_gives_the_focus_back_to_its_button()
    {
        await Page.GotoAsync("/dialogs");
        var button = Page.GetByRole(AriaRole.Button, new() { Name = "Actions" });
        await button.ClickAsync();
        await Expect(Page.GetByRole(AriaRole.Menuitem, new() { Name = "Copy" })).ToBeFocusedAsync();

        await Page.Keyboard.PressAsync("Escape");

        await Expect(Page.GetByRole(AriaRole.Menu)).ToBeHiddenAsync();
        await Expect(button).ToBeFocusedAsync();
        await Expect(Status).ToHaveTextAsync("Menu closed by Escape");
    }

    [Fact]
    public async Task Tabs_select_by_click_and_by_the_arrow_keys()
    {
        await Page.GotoAsync("/dialogs");
        var tabs = Page.GetByRole(AriaRole.Tablist, new() { Name = "Gallery tabs" });
        await Expect(tabs.GetByRole(AriaRole.Tab, new() { Selected = true })).ToHaveTextAsync("First tab");
        await Expect(Page.GetByRole(AriaRole.Tabpanel)).ToHaveTextAsync("The first panel's content.");

        await tabs.GetByRole(AriaRole.Tab, new() { Name = "Second tab" }).ClickAsync();
        await Expect(tabs.GetByRole(AriaRole.Tab, new() { Name = "Second tab" })).ToHaveAttributeAsync("aria-selected", "true");
        await Expect(Page.GetByRole(AriaRole.Tabpanel)).ToHaveCountAsync(1);
        await Expect(Id("panel-1")).ToBeVisibleAsync();
        await Expect(Id("panel-0")).ToBeHiddenAsync();

        await Page.Keyboard.PressAsync("ArrowRight");
        var third = tabs.GetByRole(AriaRole.Tab, new() { Name = "Third tab", Selected = true });
        await Expect(third).ToBeFocusedAsync();
        await Expect(Page.GetByRole(AriaRole.Tabpanel)).ToHaveTextAsync("The third panel's content.");
        await Expect(Status).ToHaveTextAsync("Tab: Third tab");
    }
}
