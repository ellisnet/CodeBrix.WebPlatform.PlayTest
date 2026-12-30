using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Tests.Support;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Prerendering;

/// <summary>Where the addresses come from: the text file and the sitemap.</summary>
public partial class PrerenderCheckTests
{
    private static string WriteList(byte[] content)
    {
        var path = Path.Combine(Path.GetTempPath(), "playtest-addresses-" + Guid.NewGuid().ToString("N") + ".txt");
        File.WriteAllBytes(path, content);
        return path;
    }

    [Theory]
    [InlineData("/\n/sources/7\n/a%20b/%C3%98?x=1\n")]
    [InlineData("/\r\n/sources/7\r\n/a%20b/%C3%98?x=1\r\n")]
    [InlineData("\uFEFF/\n\n  \n/sources/7  \r\n\r\n/a%20b/%C3%98?x=1")]
    public void ReadAddressFile_reads_one_address_per_line_and_skips_blank_lines(string content)
    {
        //Arrange
        var path = WriteList(Encoding.UTF8.GetBytes(content));
        try
        {
            //Act
            var addresses = PrerenderCheck.ReadAddressFile(path);

            //Assert
            addresses.Should().Equal("/", "/sources/7", "/a%20b/%C3%98?x=1");
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void ReadAddressFile_of_an_empty_file_gives_no_address()
    {
        //Arrange
        var path = WriteList(Array.Empty<byte>());
        try
        {
            //Act
            var addresses = PrerenderCheck.ReadAddressFile(path);

            //Assert
            addresses.Should().BeEmpty();
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Theory]
    [InlineData("sources/7")]
    [InlineData("https://app.example.com/sources/7")]
    [InlineData("//app.example.com/")]
    [InlineData("/sources/7 /sources/8")]
    public void ReadAddressFile_names_the_line_that_is_no_address(string line)
    {
        //Arrange
        var path = WriteList(Encoding.UTF8.GetBytes("/\n\n" + line + "\n"));
        try
        {
            //Act
            Action act = () => PrerenderCheck.ReadAddressFile(path);

            //Assert
            act.Should().Throw<PlayTestException>().WithMessage("Line 3 of " + path + " is no page address: '" + line + "'*such as /sources/7*");
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void ReadAddressFile_says_what_writes_a_list_that_is_missing()
    {
        //Act
        Action act = () => PrerenderCheck.ReadAddressFile(Path.Combine(AppContext.BaseDirectory, "no-such-folder", "pages.txt"));

        //Assert
        act.Should().Throw<PlayTestException>().WithMessage("There is no list of page addresses at *pages.txt*in Release with prerendering on*");
    }

    [Fact]
    public async Task ReadSitemapAsync_reads_the_index_and_its_files_from_the_site_under_test()
    {
        //Arrange
        await using var site = await PrerenderedSite.StartAsync();

        //Act
        var addresses = await PrerenderCheck.ReadSitemapAsync(site.Url);

        //Assert
        addresses.Should().Equal("/", "/attached/%C3%98asys%20home", "/application?a=1&b=2");
        site.RequestsFor("/sitemap-site.xml").Should().Be(1);
    }

    [Fact]
    public async Task ReadSitemapAsync_says_so_when_the_site_has_no_sitemap()
    {
        //Arrange
        var refused = SmokeSite.RefusedUrl();

        //Act
        Func<Task> nothing = () => PrerenderCheck.ReadSitemapAsync(refused);
        using var smoke = SmokeSite.Start();
        Func<Task> notFound = () => PrerenderCheck.ReadSitemapAsync(smoke.Url);

        //Assert
        (await nothing.Should().ThrowAsync<PlayTestException>()).WithMessage("The sitemap file " + refused + "sitemap.xml could not be fetched: *");
        (await notFound.Should().ThrowAsync<PlayTestException>()).WithMessage("The sitemap file " + smoke.Url + "sitemap.xml was answered with status 404*");
    }

    [Fact]
    public async Task ReadSitemapAsync_says_so_when_a_page_or_a_broken_file_is_answered()
    {
        //Arrange
        await using var page = await PrerenderedSite.StartAsync();
        await using var broken = await PrerenderedSite.StartAsync();
        page.Sitemap = PrerenderedSite.MentionsTheMark;
        broken.Sitemap = "<urlset xmlns=\"http://www.sitemaps.org/schemas/sitemap/0.9\"><url><loc>/sources/7</loc></url></urlset>";

        //Act
        Func<Task> applicationPage = () => PrerenderCheck.ReadSitemapAsync(page.Url);
        Func<Task> relative = () => PrerenderCheck.ReadSitemapAsync(broken.Url);

        //Assert
        (await applicationPage.Should().ThrowAsync<PlayTestException>()).WithMessage("The answer for " + page.Url + "sitemap.xml is no sitemap: *");
        (await relative.Should().ThrowAsync<PlayTestException>()).WithMessage("*is no sitemap: '/sources/7' is no address of a page*");
    }
}
