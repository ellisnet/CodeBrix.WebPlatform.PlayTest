using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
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
/// The Files page: files set on an input from memory and from disk, several at once, cleared again, each uploaded to
/// the backend; a file chooser a button opens from code; and downloads - an attachment, a link with a download name
/// and one that starts after a delay - with their names, saved copies and contents.
/// </summary>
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
}
