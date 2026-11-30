using System;
using System.IO;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Engine;
using CodeBrix.WebPlatform.PlayTest.Protocols;
using CodeBrix.WebPlatform.PlayTest.Tests.Support;
using SilverAssertions;
using Xunit;
using static CodeBrix.WebPlatform.PlayTest.Assertions;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Engine;

/// <summary>Downloads on the fixture's Files page: an attachment, a link with a download name, one that starts after a delay, refused downloads, the context's folder.</summary>
[Trait("Category", "Integration")]
public class DownloadImplTests
{
    private const string AttachmentText = "PlayTest Site attachment\nline 2\n";
    private const string ReportText = "name,value\nalpha,1\nbeta,2\n";
    private const string DelayedText = "PlayTest Site delayed download\n";

    private static Task<(BrowserContextImpl Context, PageImpl Page)> FilesAsync(Browser browser, BrowserNewContextOptions options = null)
        => BrowserTest.OpenAsync(browser, "/files", "Files", options);

    private static Task ClickAttachmentAsync(IPage page) => page.GetByRole(AriaRole.Link, new() { Name = "Download the attachment" }).ClickAsync();

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task An_attachment_has_its_suggested_name_address_and_content(Browser browser)
    {
        //Arrange
        var (context, page) = await FilesAsync(browser);
        await using var owner = context;

        //Act
        var download = await page.RunAndWaitForDownloadAsync(() => ClickAttachmentAsync(page));
        await using var stream = await download.CreateReadStreamAsync();
        using var reader = new StreamReader(stream);
        var text = await reader.ReadToEndAsync(TestContext.Current.CancellationToken);

        //Assert
        download.SuggestedFilename.Should().Be("playtest-attachment.txt");
        download.Url.Should().Be(await BrowserTest.SiteUrlAsync("/api/files/attachment.txt"));
        download.Page.Should().BeSameAs(page);
        (await download.FailureAsync()).Should().BeNull();
        text.Should().Be(AttachmentText);
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task A_link_with_a_download_name_is_saved_under_that_name(Browser browser)
    {
        //Arrange
        var folder = Directory.CreateTempSubdirectory("codebrix-playtest-download-tests-");
        try
        {
            var (context, page) = await FilesAsync(browser);
            await using var owner = context;

            //Act
            var download = await page.RunAndWaitForDownloadAsync(() => page.GetByRole(AriaRole.Link, new() { Name = "Download the report" }).ClickAsync());
            var target = Path.Combine(folder.FullName, "saved", download.SuggestedFilename);
            await download.SaveAsAsync(target);

            //Assert
            download.SuggestedFilename.Should().Be("playtest-report.csv");
            (await File.ReadAllTextAsync(target, TestContext.Current.CancellationToken)).Should().Be(ReportText);
            var path = await download.PathAsync();
            path.Should().StartWith(context.Folders.Downloads);
            (await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken)).Should().Be(ReportText);
        }
        finally
        {
            folder.Delete(true);
        }
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task CloseAsync_right_after_a_download_began_leaves_the_browser_working(Browser browser)
    {
        // The ControlGallery comparison found it: a test that ends as soon as its download began closed the context
        // while the browser was still writing the file, and Edge 158 on Linux then crashed (exit code 139) when the next
        // context was made. Running downloads are now cancelled before the context goes (where the browser can).
        //Arrange
        var (context, page) = await FilesAsync(browser);
        var waiting = page.WaitForDownloadAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Download after a delay" }).ClickAsync();
        var download = await waiting;

        //Act
        await context.CloseAsync();
        var (next, nextPage) = await FilesAsync(browser);
        await using var owner = next;

        //Assert
        download.SuggestedFilename.Should().Be("playtest-delayed.txt");
        await Expect(nextPage.GetByTestId("files-status")).ToBeVisibleAsync();
        (await nextPage.EvaluateAsync<int>("() => 6 * 7")).Should().Be(42);
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task WaitForDownloadAsync_waits_for_a_download_that_starts_after_a_delay(Browser browser)
    {
        //Arrange
        var (context, page) = await FilesAsync(browser);
        await using var owner = context;
        var fromContext = new TaskCompletionSource<IDownload>(TaskCreationOptions.RunContinuationsAsynchronously);
        context.Download += (_, d) => fromContext.TrySetResult(d);
        var waiting = page.WaitForDownloadAsync();

        //Act
        await page.GetByRole(AriaRole.Button, new() { Name = "Download after a delay" }).ClickAsync();
        await Expect(page.GetByTestId("files-status")).ToHaveTextAsync("Delayed download requested");
        var download = await waiting;

        //Assert
        download.SuggestedFilename.Should().Be("playtest-delayed.txt");
        download.Page.Should().BeSameAs(page);
        (await File.ReadAllTextAsync(await download.PathAsync(), TestContext.Current.CancellationToken)).Should().Be(DelayedText);
        (await fromContext.Task.WaitAsync(TimeSpan.FromSeconds(20), TestContext.Current.CancellationToken)).Should().BeSameAs(download);
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task DeleteAsync_removes_the_file_and_a_later_save_fails(Browser browser)
    {
        //Arrange
        var (context, page) = await FilesAsync(browser);
        await using var owner = context;
        var download = await page.RunAndWaitForDownloadAsync(() => ClickAttachmentAsync(page));
        var path = await download.PathAsync();

        //Act
        await download.DeleteAsync();
        Func<Task> save = () => download.SaveAsAsync(Path.Combine(Path.GetTempPath(), "never-" + Guid.NewGuid().ToString("N") + ".txt"));

        //Assert
        File.Exists(path).Should().BeFalse();
        (await save.Should().ThrowAsync<PlayTestException>()).Which.Message.Should().Be("File already deleted. Save before deleting.");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task CancelAsync_does_nothing_to_a_download_that_has_ended(Browser browser)
    {
        //Arrange
        var (context, page) = await FilesAsync(browser);
        await using var owner = context;
        var download = await page.RunAndWaitForDownloadAsync(() => ClickAttachmentAsync(page));
        await download.PathAsync();

        //Act
        await download.CancelAsync();

        //Assert
        (await download.FailureAsync()).Should().BeNull();
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task With_AcceptDownloads_false_the_download_is_reported_and_refused(Browser browser)
    {
        //Arrange
        var (context, page) = await FilesAsync(browser, new BrowserNewContextOptions { AcceptDownloads = false });
        await using var owner = context;

        //Act
        var download = await page.RunAndWaitForDownloadAsync(() => ClickAttachmentAsync(page));
        Func<Task> path = () => download.PathAsync();

        //Assert
        download.SuggestedFilename.Should().Be("playtest-attachment.txt");
        (await download.FailureAsync()).Should().Be("Pass { acceptDownloads: true } when you are creating your browser context.");
        (await path.Should().ThrowAsync<PlayTestException>()).Which.Message.Should().Contain("acceptDownloads: true");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task The_downloads_folder_goes_with_its_context(Browser browser)
    {
        //Arrange
        var (context, page) = await FilesAsync(browser);
        var download = await page.RunAndWaitForDownloadAsync(() => ClickAttachmentAsync(page));
        var path = await download.PathAsync();
        var folder = context.Folders.FullPath;

        //Act
        await context.CloseAsync();

        //Assert
        path.Should().StartWith(folder);
        Directory.Exists(folder).Should().BeFalse();
    }

    [Fact]
    public async Task Cancelling_a_download_in_progress_fails_on_Firefox_with_the_capability_message()
    {
        //Arrange
        var shared = (BrowserImpl)await SharedBrowsers.GetAsync(Browser.Firefox);
        var context = (BrowserContextImpl)await shared.NewContextAsync();
        await using var owner = context;

        //Act
        Func<Task> act = () => shared.Backend.CancelDownloadAsync(context.BackendContext, "any", TestContext.Current.CancellationToken);

        //Assert
        (await act.Should().ThrowAsync<PlayTestNotSupportedException>()).Which.Message
            .Should().Be("Cancelling a download is not supported on Firefox; this test cannot pass on Firefox.");
        CapabilityTable.IsSupported(Capability.CancelDownload, Browser.Chrome).Should().BeTrue();
    }
}
