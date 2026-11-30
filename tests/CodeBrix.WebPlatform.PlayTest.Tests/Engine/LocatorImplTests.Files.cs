extern alias PlayTestSiteBackend;

using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Engine;
using CodeBrix.WebPlatform.PlayTest.Tests.Support;
using Microsoft.Extensions.DependencyInjection;
using SilverAssertions;
using Xunit;
using static CodeBrix.WebPlatform.PlayTest.Assertions;
using SiteState = PlayTestSiteBackend::PlayTestSite.Api.State.SiteState;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Engine;

/// <summary>Setting the files of file inputs on the fixture's Files page; each upload is checked against the backend's echo (name, size, SHA-256).</summary>
public partial class LocatorImplTests
{
    private static Task<(BrowserContextImpl Context, PageImpl Page)> FilesAsync(Browser browser, BrowserNewContextOptions options = null)
        => BrowserTest.OpenAsync(browser, "/files", "Files", options);

    private static FilePayload TextFile(string name, string text)
        => new FilePayload { Name = name, MimeType = "text/plain", Buffer = Encoding.UTF8.GetBytes(text) };

    private static string Sha256(string text) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task SetInputFilesAsync_sets_one_file_from_memory_and_the_backend_receives_it(Browser browser)
    {
        //Arrange
        var (context, page) = await FilesAsync(browser);
        await using var owner = context;
        var name = "notes-" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".txt";

        //Act
        await page.GetByLabel("Single file").SetInputFilesAsync(TextFile(name, "hello files"));

        //Assert
        await Expect(page.GetByTestId("chosen-single")).ToHaveTextAsync("Chosen (single): " + name + " (11 bytes)");
        await Expect(page.GetByTestId("uploaded-single")).ToHaveTextAsync("Uploaded (single): " + name + " 11 " + Sha256("hello files"));
        var state = (await PlayTestSite.GetAsync()).Services.GetRequiredService<SiteState>();
        state.Uploads.Should().ContainSingle(f => f.Name == name).Which.Sha256.Should().Be(Sha256("hello files"));
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task SetInputFilesAsync_sets_a_file_from_disk(Browser browser)
    {
        //Arrange
        var folder = Directory.CreateTempSubdirectory("codebrix-playtest-files-tests-");
        try
        {
            var path = Path.Combine(folder.FullName, "from-disk.txt");
            await File.WriteAllTextAsync(path, "read from disk", TestContext.Current.CancellationToken);
            var (context, page) = await FilesAsync(browser);
            await using var owner = context;

            //Act
            await page.GetByTestId("single-file").SetInputFilesAsync(path);

            //Assert
            await Expect(page.GetByTestId("chosen-single")).ToHaveTextAsync("Chosen (single): from-disk.txt (14 bytes)");
            await Expect(page.GetByTestId("uploaded-single")).ToHaveTextAsync("Uploaded (single): from-disk.txt 14 " + Sha256("read from disk"));
        }
        finally
        {
            folder.Delete(true);
        }
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task SetInputFilesAsync_sets_several_paths_and_an_empty_list_clears_them(Browser browser)
    {
        //Arrange
        var folder = Directory.CreateTempSubdirectory("codebrix-playtest-files-tests-");
        try
        {
            var one = Path.Combine(folder.FullName, "one.txt");
            var two = Path.Combine(folder.FullName, "two.txt");
            await File.WriteAllTextAsync(one, "1", TestContext.Current.CancellationToken);
            await File.WriteAllTextAsync(two, "22", TestContext.Current.CancellationToken);
            var (context, page) = await FilesAsync(browser);
            await using var owner = context;
            var several = page.GetByLabel("Several files");

            //Act
            await several.SetInputFilesAsync(new[] { one, two });
            await Expect(page.GetByTestId("chosen-multiple")).ToHaveTextAsync("Chosen (several): one.txt (1 bytes), two.txt (2 bytes)");
            await Expect(page.GetByTestId("uploaded-multiple")).ToHaveTextAsync("Uploaded (several): one.txt 1 " + Sha256("1") + ", two.txt 2 " + Sha256("22"));
            await several.SetInputFilesAsync(Array.Empty<string>());

            //Assert
            await Expect(page.GetByTestId("chosen-multiple")).ToHaveTextAsync("Chosen (several):");
            await Expect(several).ToHaveValueAsync("");
        }
        finally
        {
            folder.Delete(true);
        }
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task SetInputFilesAsync_sets_several_payloads_with_their_own_names(Browser browser)
    {
        //Arrange
        var (context, page) = await FilesAsync(browser);
        await using var owner = context;

        //Act
        await page.GetByLabel("Several files").SetInputFilesAsync(new[] { TextFile("a.txt", "a"), TextFile("a.csv", "b,c"), TextFile("ünïcode name.txt", "ü") });

        //Assert
        await Expect(page.GetByTestId("chosen-multiple")).ToHaveTextAsync("Chosen (several): a.txt (1 bytes), a.csv (3 bytes), ünïcode name.txt (2 bytes)");
        await Expect(page.GetByTestId("uploaded-multiple")).ToHaveTextAsync(
            "Uploaded (several): a.txt 1 " + Sha256("a") + ", a.csv 3 " + Sha256("b,c") + ", ünïcode name.txt 2 " + Sha256("ü"));
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task SetInputFilesAsync_reaches_a_hidden_input_and_the_page_shortcut_works(Browser browser)
    {
        //Arrange
        var (context, page) = await FilesAsync(browser);
        await using var owner = context;

        //Act
        await page.SetInputFilesAsync("[data-testid='hidden-file-input']", TextFile("hidden.txt", "into the hidden input"));

        //Assert
        await Expect(page.GetByTestId("chosen-button")).ToHaveTextAsync("Chosen (button): hidden.txt (21 bytes)");
        await Expect(page.GetByTestId("uploaded-button")).ToHaveTextAsync("Uploaded (button): hidden.txt 21 " + Sha256("into the hidden input"));
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task SetInputFilesAsync_refuses_an_element_that_is_not_a_file_input_and_two_files_for_a_single_input(Browser browser)
    {
        //Arrange
        var (context, page) = await FilesAsync(browser);
        await using var owner = context;

        //Act
        Func<Task> notAnInput = () => page.GetByTestId("open-file-chooser").SetInputFilesAsync(TextFile("x.txt", "x"));
        Func<Task> twoFiles = () => page.GetByLabel("Single file").SetInputFilesAsync(new[] { TextFile("x.txt", "x"), TextFile("y.txt", "y") });
        Func<Task> missing = () => page.GetByLabel("Single file").SetInputFilesAsync("/no/such/file-" + Guid.NewGuid().ToString("N") + ".txt");

        //Assert
        (await notAnInput.Should().ThrowAsync<PlayTestException>()).Which.Message.Should().StartWith("Node is not an HTMLInputElement");
        (await twoFiles.Should().ThrowAsync<PlayTestException>()).Which.Message.Should().Be("Non-multiple file input can only accept single file");
        (await missing.Should().ThrowAsync<PlayTestException>()).Which.Message.Should().StartWith("The file to set does not exist: ");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task The_payload_files_go_with_their_context(Browser browser)
    {
        //Arrange
        var (context, page) = await FilesAsync(browser);
        await page.GetByLabel("Single file").SetInputFilesAsync(TextFile("temporary.txt", "goes with the context"));
        await Expect(page.GetByTestId("chosen-single")).ToHaveTextAsync("Chosen (single): temporary.txt (21 bytes)");
        var folder = context.Folders.FullPath;
        var written = Directory.GetFiles(folder, "temporary.txt", SearchOption.AllDirectories);

        //Act
        await context.CloseAsync();

        //Assert
        written.Should().ContainSingle();
        Directory.Exists(folder).Should().BeFalse();
    }
}
