# CodeBrix.WebPlatform.PlayTest Blueprints: PlayTest dialogs, files, the clipboard and popups

These recipes cover the moments a page reaches outside itself: the browser's
own alert, confirm and prompt dialogs answered by a handler or by PlayTest's
default answer, the warning before leaving a page, and the dialogs, menus and
tabs a page draws for itself with their keyboard behaviour. They cover files in
both directions - uploads set from memory or from disk, a file chooser the page
opens from code, and downloads checked by name, address and content - the
clipboard, written and read once the context grants it, and a link or
`window.open` that opens a new tab the test then works in.

Reach for this file when an action opens something the page does not own: a
dialog, a file picker, a download, the clipboard or another page.

This file is one of the CodeBrix.WebPlatform.PlayTest blueprints. The [index](BLUEPRINTS-Index.md)
lists every recipe across all of the blueprint files and explains the
conventions the code blocks follow.

## Recipes in this file

- [Answer alert, confirm and prompt dialogs](#answer-alert-confirm-and-prompt-dialogs)
- [Rely on the default answer when no handler is attached](#rely-on-the-default-answer-when-no-handler-is-attached)
- [Test a warning before leaving the page](#test-a-warning-before-leaving-the-page)
- [Test the page's own modal dialog, menu and tabs](#test-the-pages-own-modal-dialog-menu-and-tabs)
- [Upload files from memory or from disk](#upload-files-from-memory-or-from-disk)
- [Answer a file chooser the page opens](#answer-a-file-chooser-the-page-opens)
- [Check a download's name and content](#check-a-downloads-name-and-content)
- [Use the clipboard from a test](#use-the-clipboard-from-a-test)
- [Follow a popup or a new tab](#follow-a-popup-or-a-new-tab)

## Related blueprints

- [BLUEPRINTS-PlayTest-LocatorsAndActions.md](BLUEPRINTS-PlayTest-LocatorsAndActions.md) - the locators, assertions and actions these recipes build on
- [BLUEPRINTS-PlayTest-NetworkAndRealTime.md](BLUEPRINTS-PlayTest-NetworkAndRealTime.md) - the same start-waiting-before-the-action rule for requests, responses and sockets
- [BLUEPRINTS-PlayTest-MakingPagesTestable.md](BLUEPRINTS-PlayTest-MakingPagesTestable.md) - the target page that says who opened it, and the backend that echoes what it received
- [BLUEPRINTS-ControlsAndBrowserBehaviours.md](BLUEPRINTS-ControlsAndBrowserBehaviours.md) - how the gallery's dialogs, menus, file inputs and clipboard calls are built
- [BLUEPRINTS-NotYetCovered.md](BLUEPRINTS-NotYetCovered.md) - refused and cancelled downloads, which no test here shows

---

## The browser's dialogs

### Answer alert, confirm and prompt dialogs

**When you want this.** The page calls the browser's `alert`, `confirm` or
`prompt` and the test must answer it - accept, dismiss, or type an answer - and
check what the page did with the answer.

**The shape.** Attach a handler to `Page.Dialog` BEFORE the action that opens
the dialog. The handler gets an `IDialog` (`Type`, `Message`, `DefaultValue`)
and must answer it exactly once with `AcceptAsync(promptText)` or
`DismissAsync()`. A variable the test changes between actions lets one handler
answer differently each time.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/DialogTests.cs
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
```

**Watch for.**
- WITH a handler attached, the handler MUST answer: until it does the page is
  frozen and the action that opened the dialog does not finish (it times out,
  and its call log says a dialog was waiting).
- Answer each dialog once ("Cannot accept dialog which is already handled!").
- `context.Dialog` sees the dialogs of every page of a context; context
  handlers run first.
- Handlers run on PlayTest's own event queue; never block in one.

### Rely on the default answer when no handler is attached

**When you want this.** A test that does not care about a dialog must not hang
on one.

**The shape.** With no handler at all, PlayTest answers at once: alert, confirm
and prompt are DISMISSED (confirm gives false, prompt gives null);
`beforeunload` is ACCEPTED, so a page can always be left or closed.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/DialogTests.cs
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
```

**Watch for.** The behaviour is the same on every browser.

### Test a warning before leaving the page

**When you want this.** The page warns about unsaved work through
`beforeunload`, and the test must see the warning and keep the page open.

**The shape.** Close the page as a user would with
`CloseAsync(new() { RunBeforeUnload = true })`: the page's handler runs and the
call returns without waiting. A `TaskCompletionSource` captures the dialog from
the `Dialog` event; dismissing it keeps the page open.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/DialogTests.cs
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
```

**Watch for.**
- Bound every wait on a `TaskCompletionSource` with `WaitAsync(timeout,
  TestContext.Current.CancellationToken)`, so a missing event fails the test
  instead of hanging it.
- Without a handler, `beforeunload` is accepted and the page closes.

## Dialogs and widgets the page draws

### Test the page's own modal dialog, menu and tabs

**When you want this.** Dialogs and widgets the PAGE draws (not the browser's):
a modal dialog, a menu button, a tab list - including their keyboard behaviour.

**The shape.** Find them by their ARIA roles (`dialog`, `menu`, `menuitem`,
`tablist`, `tab`, `tabpanel`) and state options (`Expanded`, `Selected`); drive
them with clicks and `Page.Keyboard` (Escape, arrow keys); assert visibility,
focus and ARIA attributes.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/DialogTests.cs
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
```

**Watch for.**
- Focus management is part of the widget: the first menu item is focused when
  the menu opens, Escape gives the focus back to the menu button, an arrow key
  moves to the next tab AND selects it. `ToBeFocusedAsync` checks each.
- A closed menu that is removed from the page has count 0; one that is only
  hidden is `ToBeHiddenAsync`. Both pass `ToBeHiddenAsync`.

## Files and the clipboard

### Upload files from memory or from disk

**When you want this.** A page with a file input that uploads what the user
picks.

**The shape.** `SetInputFilesAsync` on the input (found by its label) takes a
path, several paths, a `FilePayload` (name, MIME type, bytes held in memory) or
several payloads; an empty list clears the input. The browser fires `input`
and `change`, so the page uploads as it would for a real choice.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/FileTests.cs
[Collection(GalleryCollection.Name)]
public sealed class FileTests(GalleryFixture fixture) : ApplicationTests(fixture)
{
    private static FilePayload TextFile(string name, string text)
        => new FilePayload { Name = name, MimeType = "text/plain", Buffer = Encoding.UTF8.GetBytes(text) };

    private static string Sha256(string text) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

    [Fact]
    public async Task SetInputFilesAsync_sets_one_file_from_memory_and_the_page_uploads_it()
    {
        await Page.GotoAsync("/files");

        await Page.GetByLabel("Single file").SetInputFilesAsync(TextFile("notes.txt", "hello files"));

        await Expect(Id("chosen-single")).ToHaveTextAsync("Chosen (single): notes.txt (11 bytes)");
        await Expect(Id("uploaded-single")).ToHaveTextAsync("Uploaded (single): notes.txt 11 " + Sha256("hello files"));
        var uploads = (await BackendStateAsync()).GetProperty("uploads");
        uploads.GetArrayLength().Should().Be(1);
        uploads[0].GetProperty("name").GetString().Should().Be("notes.txt");
    }

    [Fact]
    public async Task SetInputFilesAsync_sets_a_file_from_disk()
    {
        var folder = Directory.CreateTempSubdirectory("control-gallery-");
        try
        {
            var path = Path.Combine(folder.FullName, "from-disk.txt");
            await File.WriteAllTextAsync(path, "read from disk", TestContext.Current.CancellationToken);
            await Page.GotoAsync("/files");

            await Id("single-file").SetInputFilesAsync(path);

            await Expect(Id("chosen-single")).ToHaveTextAsync("Chosen (single): from-disk.txt (14 bytes)");
            await Expect(Id("uploaded-single")).ToContainTextAsync(Sha256("read from disk"));
        }
        finally
        {
            folder.Delete(true);
        }
    }

    [Fact]
    public async Task SetInputFilesAsync_sets_several_files_and_clears_them()
    {
        await Page.GotoAsync("/files");
        var several = Page.GetByLabel("Several files");

        await several.SetInputFilesAsync(new[] { TextFile("one.txt", "1"), TextFile("two.txt", "22") });

        await Expect(Id("chosen-multiple")).ToHaveTextAsync("Chosen (several): one.txt (1 bytes), two.txt (2 bytes)");
        await Expect(Id("uploaded-multiple")).ToContainTextAsync("two.txt 2 " + Sha256("22"));

        await several.SetInputFilesAsync(Array.Empty<FilePayload>());
        await Expect(Id("chosen-multiple")).ToHaveTextAsync("Chosen (several):");
        await Expect(several).ToHaveValueAsync("");
    }
```

**Watch for.**
- The element (or a label's control) must be an `input type="file"`; it may be
  hidden. A single input refuses several files ("Non-multiple file input can
  only accept single file").
- A `FilePayload` is written to a temporary folder of the context and set from
  there: the page sees its name and bytes; its `File.type` follows the name's
  EXTENSION.
- Clean up your own temporary files (`Directory.CreateTempSubdirectory` with a
  `finally`), and pass `TestContext.Current.CancellationToken` to file calls.

### Answer a file chooser the page opens

**When you want this.** The page opens the file dialog from code (a styled
"Choose a file" button over a hidden input), or a test wants to act through the
chooser rather than on the input.

**The shape.** `Page.RunAndWaitForFileChooserAsync(action)` (or
`WaitForFileChooserAsync()` started BEFORE the click) returns an
`IFileChooser`; `SetFilesAsync` answers it. While a chooser waiter or handler
exists, the browser's own file dialog is replaced by the event.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/FileTests.cs
    [Fact]
    public async Task A_file_chooser_opened_from_code_takes_the_files()
    {
        await Page.GotoAsync("/files");

        var chooser = await Page.RunAndWaitForFileChooserAsync(() => Page.GetByRole(AriaRole.Button, new() { Name = "Choose a file" }).ClickAsync());
        chooser.IsMultiple.Should().BeFalse();
        await chooser.SetFilesAsync(TextFile("chosen.txt", "chosen by the chooser"));

        await Expect(Id("chosen-button")).ToHaveTextAsync("Chosen (button): chosen.txt (21 bytes)");
        await Expect(Id("uploaded-button")).ToContainTextAsync(Sha256("chosen by the chooser"));
    }
```

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/FileTests.cs
    [Fact]
    public async Task WaitForFileChooserAsync_returns_the_chooser_of_a_file_input_clicked_after_it()
    {
        await Page.GotoAsync("/files");
        var waiting = Page.WaitForFileChooserAsync();

        await Page.GetByLabel("Several files").ClickAsync();

        var chooser = await waiting;
        chooser.IsMultiple.Should().BeTrue();
        chooser.Page.Should().BeSameAs(Page);
        await chooser.SetFilesAsync(new[] { TextFile("a.txt", "a"), TextFile("b.txt", "bb") });
        await Expect(Id("chosen-multiple")).ToHaveTextAsync("Chosen (several): a.txt (1 bytes), b.txt (2 bytes)");
    }
```

**Watch for.** `IsMultiple` says whether the input accepts several files.

### Check a download's name and content

**When you want this.** A link or button makes the browser download a file:
the test checks its suggested name, its address and its content, and keeps a
copy if needed.

**The shape.** `Page.RunAndWaitForDownloadAsync(action)` (or
`WaitForDownloadAsync()` started before the action) returns an `IDownload`:
`SuggestedFilename`, `Url`, `Page`, `FailureAsync()` (null when complete),
`CreateReadStreamAsync()`, `SaveAsAsync(path)`, `PathAsync()`, `DeleteAsync()`.
Each file member waits until the download has ended.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/FileTests.cs
    [Fact]
    public async Task An_attachment_download_has_its_suggested_name_and_content()
    {
        await Page.GotoAsync("/files");

        var download = await Page.RunAndWaitForDownloadAsync(() => Page.GetByRole(AriaRole.Link, new() { Name = "Download the attachment" }).ClickAsync());

        download.SuggestedFilename.Should().Be("gallery-attachment.txt");
        download.Url.Should().Be(BaseUrl + "/api/files/attachment.txt");
        (await download.FailureAsync()).Should().BeNull();
        await using var stream = await download.CreateReadStreamAsync();
        using var reader = new StreamReader(stream);
        (await reader.ReadToEndAsync(TestContext.Current.CancellationToken)).Should().Be("Control Gallery attachment\nline 2\n");
    }

    [Fact]
    public async Task A_link_with_a_download_name_is_saved_under_that_name()
    {
        var folder = Directory.CreateTempSubdirectory("control-gallery-");
        try
        {
            await Page.GotoAsync("/files");

            var download = await Page.RunAndWaitForDownloadAsync(() => Page.GetByRole(AriaRole.Link, new() { Name = "Download the report" }).ClickAsync());
            var path = Path.Combine(folder.FullName, download.SuggestedFilename);
            await download.SaveAsAsync(path);

            download.SuggestedFilename.Should().Be("gallery-report.csv");
            (await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken)).Should().Be("name,value\nalpha,1\nbeta,2\n");
            (await download.PathAsync()).Should().NotBeNullOrEmpty();
        }
        finally
        {
            folder.Delete(true);
        }
    }

    [Fact]
    public async Task A_download_that_starts_after_a_delay_is_waited_for()
    {
        await Page.GotoAsync("/files");
        var waiting = Page.WaitForDownloadAsync();

        await Page.GetByRole(AriaRole.Button, new() { Name = "Download after a delay" }).ClickAsync();
        await Expect(Id("files-status")).ToHaveTextAsync("Delayed download requested");
        var download = await waiting;

        download.SuggestedFilename.Should().Be("gallery-delayed.txt");
        await Expect(Id("files-status")).ToHaveTextAsync("Delayed download started");
        download.Page.Should().BeSameAs(Page);
    }

    [Fact]
    public async Task WaitForFileChooserAsync_returns_the_chooser_of_a_file_input_clicked_after_it()
    {
        await Page.GotoAsync("/files");
        var waiting = Page.WaitForFileChooserAsync();

        await Page.GetByLabel("Several files").ClickAsync();

        var chooser = await waiting;
        chooser.IsMultiple.Should().BeTrue();
        chooser.Page.Should().BeSameAs(Page);
        await chooser.SetFilesAsync(new[] { TextFile("a.txt", "a"), TextFile("b.txt", "bb") });
        await Expect(Id("chosen-multiple")).ToHaveTextAsync("Chosen (several): a.txt (1 bytes), b.txt (2 bytes)");
    }

    [Fact]
    public async Task A_saved_download_can_be_deleted()
    {
        await Page.GotoAsync("/files");

        var download = await Page.RunAndWaitForDownloadAsync(() => Page.GetByRole(AriaRole.Link, new() { Name = "Download the attachment" }).ClickAsync());
        var path = await download.PathAsync();
        File.Exists(path).Should().BeTrue();

        await download.DeleteAsync();

        File.Exists(path).Should().BeFalse();
    }
```

**Watch for.**
- Downloads are accepted by default; the context's downloads folder and its
  files are REMOVED when the context closes: `SaveAsAsync` what you keep.
- Start the wait before the action. The `RunAndWait...` form does that for you;
  with `WaitFor...` keep the task and await it after the action, as the delayed
  download does.
- `CancelAsync` of a running download fails on Firefox with the capability
  message.

### Use the clipboard from a test

**When you want this.** Copy and paste: a Copy button that writes the
clipboard, a Paste button that reads it, or keyboard copy and paste between
fields.

**The shape.** Grant `clipboard-read` and `clipboard-write` to the context
first. Then drive the page, read the clipboard with
`EvaluateAsync<string>("navigator.clipboard.readText()")`, or use the keyboard
(`ControlOrMeta+c`, `ControlOrMeta+v`).

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/ClipboardTests.cs
/// <summary>
/// The Clipboard page: writing and reading the clipboard from the page once the context grants the clipboard
/// permissions, and copy and paste with the keyboard.
/// </summary>
[Collection(GalleryCollection.Name)]
public sealed class ClipboardTests(GalleryFixture fixture) : ApplicationTests(fixture)
{
    private ILocator Status => Id("clipboard-status");

    [Fact]
    public async Task Copy_and_Paste_go_through_the_clipboard_once_permitted()
    {
        await Context.GrantPermissionsAsync(new[] { "clipboard-read", "clipboard-write" });
        await Page.GotoAsync("/clipboard");

        await Page.GetByRole(AriaRole.Button, new() { Name = "Copy" }).ClickAsync();
        await Expect(Status).ToHaveTextAsync("Copied: Gallery clipboard text");
        (await Page.EvaluateAsync<string>("navigator.clipboard.readText()")).Should().Be("Gallery clipboard text");

        await Page.GetByLabel("Text to copy").FillAsync("Something else");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Copy" }).ClickAsync();
        await Page.GetByRole(AriaRole.Button, new() { Name = "Paste" }).ClickAsync();
        await Expect(Id("pasted-text")).ToHaveTextAsync("Pasted: Something else");
    }

    [Fact]
    public async Task The_keyboard_copies_from_one_field_and_pastes_into_another()
    {
        await Context.GrantPermissionsAsync(new[] { "clipboard-read", "clipboard-write" });
        await Page.GotoAsync("/clipboard");
        var source = Page.GetByLabel("Source field");
        var scratch = Page.GetByLabel("Scratch field");

        await source.FocusAsync();
        await Page.Keyboard.PressAsync("ControlOrMeta+a");
        await Page.Keyboard.PressAsync("ControlOrMeta+c");
        await Expect(Status).ToHaveTextAsync("copy event");

        await scratch.FocusAsync();
        await Page.Keyboard.PressAsync("ControlOrMeta+v");

        await Expect(scratch).ToHaveValueAsync("Copy me with the keyboard");
        await Expect(Id("clipboard-log")).ToContainTextAsync("paste event");
        await Expect(Status).ToHaveTextAsync("input scratch=Copy me with the keyboard");
    }
```

**Watch for.**
- The clipboard has no API of its own; the grants are needed on Chrome and Edge
  and harmless on Firefox.
- A browser has ONE clipboard for all its contexts: do not run clipboard tests in
  parallel on one browser (the gallery's tests run one at a time in one
  collection).

## New pages

### Follow a popup or a new tab

**When you want this.** A link with `target="_blank"`, `window.open` or a
modifier click opens a new page, and the test continues in it.

**The shape.** `Page.RunAndWaitForPopupAsync(action)` returns the new page as an
`IPage` (also reported to the context as one of its pages:
`Context.RunAndWaitForPageAsync`, `Context.Pages`). Assert on it like any page;
`OpenerAsync()` returns the opening page; `CloseAsync()` closes it.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/PopupTests.cs
/// <summary>
/// The Popups page: a link with target="_blank" and window.open each open a new tab, which the test receives as a
/// page of its own, from the page and from the context.
/// </summary>
[Collection(GalleryCollection.Name)]
public sealed class PopupTests(GalleryFixture fixture) : ApplicationTests(fixture)
{
    [Fact]
    public async Task A_link_to_a_new_tab_opens_a_popup_page()
    {
        await Page.GotoAsync("/popups");

        var popup = await Page.RunAndWaitForPopupAsync(() => Page.GetByRole(AriaRole.Link, new() { Name = "Open the target in a new tab" }).ClickAsync());

        await Expect(popup.GetByTestId("popup-target-marker")).ToHaveTextAsync("This is the popup target page.");
        await Expect(popup.GetByTestId("popup-opened-by")).ToHaveTextAsync("Opened by: link");
        await Expect(popup.GetByTestId("popup-has-opener")).ToHaveTextAsync("Has opener: false");
        await Expect(popup).ToHaveTitleAsync("Popup target - Control Gallery");
        // The application's router keeps the query string it was opened with and drops it from the address.
        popup.Url.Should().Be(BaseUrl + "/popup-target");
        Context.Pages.Should().HaveCount(2);
    }

    [Fact]
    public async Task Window_open_opens_a_page_that_knows_its_opener()
    {
        await Page.GotoAsync("/popups");

        var popup = await Context.RunAndWaitForPageAsync(() => Page.GetByRole(AriaRole.Button, new() { Name = "Open with window.open" }).ClickAsync());

        await Expect(popup.GetByTestId("popup-opened-by")).ToHaveTextAsync("Opened by: window-open");
        await Expect(popup.GetByTestId("popup-has-opener")).ToHaveTextAsync("Has opener: true");
        (await popup.OpenerAsync()).Should().BeSameAs(Page);
        await Expect(Id("popups-status")).ToHaveTextAsync("window.open: opened");

        await popup.CloseAsync();
        popup.IsClosed.Should().BeTrue();
        Context.Pages.Should().HaveCount(1);
    }

    [Fact]
    public async Task WaitForPopupAsync_returns_a_popup_an_action_opens_after_it()
    {
        await Page.GotoAsync("/popups");
        var waiting = Page.WaitForPopupAsync();

        await Page.GetByRole(AriaRole.Link, new() { Name = "Open the target in a new tab" }).ClickAsync();

        var popup = await waiting;
        await popup.BringToFrontAsync();
        await Expect(popup.GetByTestId("popup-opened-by")).ToHaveTextAsync("Opened by: link");
        Context.Pages.Should().Contain(popup);
    }
```

**Watch for.**
- Start the wait BEFORE the action; the `RunAndWait...` form does that.
- A popup starts with its context's settings (viewport, colour scheme, locale,
  time zone) and time limits.
- `OpenerAsync()` returns the opening page also for a `noopener` link, though
  the page itself sees no opener ("Has opener: false").
- The gallery's router drops the query string from the address after reading it,
  so `popup.Url` has no `?from=link`.

**See also.** "Say on a page opened in a new tab who opened it" in
BLUEPRINTS-PlayTest-MakingPagesTestable.md (the target page).
