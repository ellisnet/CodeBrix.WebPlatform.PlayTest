using System;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Engine;
using CodeBrix.WebPlatform.PlayTest.Tests.Support;
using SilverAssertions;
using Xunit;
using static CodeBrix.WebPlatform.PlayTest.Assertions;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Engine;

/// <summary>File choosers on the fixture's Files page: one a button opens from code, one a click on a file input opens, and the FileChooser event.</summary>
[Trait("Category", "Integration")]
public class FileChooserImplTests
{
    private static Task<(BrowserContextImpl Context, PageImpl Page)> FilesAsync(Browser browser)
        => BrowserTest.OpenAsync(browser, "/files", "Files");

    private static FilePayload TextFile(string name, string text)
        => new FilePayload { Name = name, MimeType = "text/plain", Buffer = Encoding.UTF8.GetBytes(text) };

    private static string Sha256(string text) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task RunAndWaitForFileChooserAsync_returns_the_chooser_a_button_opens_from_code(Browser browser)
    {
        //Arrange
        var (context, page) = await FilesAsync(browser);
        await using var owner = context;

        //Act
        var chooser = await page.RunAndWaitForFileChooserAsync(() => page.GetByRole(AriaRole.Button, new() { Name = "Choose a file" }).ClickAsync());
        await chooser.SetFilesAsync(TextFile("chosen.txt", "chosen by the chooser"));

        //Assert
        chooser.IsMultiple.Should().BeFalse();
        chooser.Page.Should().BeSameAs(page);
        await Expect(page.GetByTestId("chosen-button")).ToHaveTextAsync("Chosen (button): chosen.txt (21 bytes)");
        await Expect(page.GetByTestId("uploaded-button")).ToHaveTextAsync("Uploaded (button): chosen.txt 21 " + Sha256("chosen by the chooser"));
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task WaitForFileChooserAsync_returns_the_chooser_of_a_multiple_input_clicked_after_it(Browser browser)
    {
        //Arrange
        var (context, page) = await FilesAsync(browser);
        await using var owner = context;
        var waiting = page.WaitForFileChooserAsync();

        //Act
        await page.GetByLabel("Several files").ClickAsync();
        var chooser = await waiting;
        await chooser.SetFilesAsync(new[] { TextFile("a.txt", "a"), TextFile("b.txt", "bb") });

        //Assert
        chooser.IsMultiple.Should().BeTrue();
        chooser.Page.Should().BeSameAs(page);
        await Expect(page.GetByTestId("chosen-multiple")).ToHaveTextAsync("Chosen (several): a.txt (1 bytes), b.txt (2 bytes)");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task The_FileChooser_event_hands_the_chooser_to_its_handler(Browser browser)
    {
        //Arrange
        var (context, page) = await FilesAsync(browser);
        await using var owner = context;
        var seen = new TaskCompletionSource<IFileChooser>(TaskCreationOptions.RunContinuationsAsynchronously);
        EventHandler<IFileChooser> handler = (_, chooser) => seen.TrySetResult(chooser);
        page.FileChooser += handler;

        //Act
        await page.GetByLabel("Single file").ClickAsync();
        var chooser = await seen.Task.WaitAsync(TimeSpan.FromSeconds(20), TestContext.Current.CancellationToken);
        page.FileChooser -= handler;
        await chooser.SetFilesAsync(TextFile("from-event.txt", "event"));

        //Assert
        chooser.IsMultiple.Should().BeFalse();
        await Expect(page.GetByTestId("chosen-single")).ToHaveTextAsync("Chosen (single): from-event.txt (5 bytes)");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task SetFilesAsync_refuses_two_files_for_a_single_chooser(Browser browser)
    {
        //Arrange
        var (context, page) = await FilesAsync(browser);
        await using var owner = context;
        var chooser = await page.RunAndWaitForFileChooserAsync(() => page.GetByLabel("Single file").ClickAsync());

        //Act
        Func<Task> act = () => chooser.SetFilesAsync(new[] { TextFile("x.txt", "x"), TextFile("y.txt", "y") });

        //Assert
        (await act.Should().ThrowAsync<PlayTestException>()).Which.Message.Should().Be("Non-multiple file input can only accept single file");
    }
}
