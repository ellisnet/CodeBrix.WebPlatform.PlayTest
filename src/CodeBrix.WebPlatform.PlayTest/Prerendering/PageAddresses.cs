using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using System.Xml;

namespace CodeBrix.WebPlatform.PlayTest.Prerendering;

/// <summary>Where the addresses of a check come from: the text file of one address per line, and a site's own sitemap.</summary>
internal static class PageAddresses
{
    /// <summary>The form every address must have, for messages.</summary>
    public const string Form = "an address from the site's root, starting with one '/' and percent-encoded, such as /sources/7";

    private const string SitemapNamespace = "http://www.sitemaps.org/schemas/sitemap/0.9";

    /// <summary>True for an address from the site's root: "/" or "/something", with no white space in it.</summary>
    /// <param name="address">The address.</param>
    /// <returns>True when it has the form.</returns>
    public static bool IsAddress(string address)
        => !string.IsNullOrEmpty(address) && address[0] == '/' && !address.StartsWith("//", StringComparison.Ordinal)
           && !address.Contains('\\') && !address.Any(c => char.IsWhiteSpace(c) || char.IsControl(c));

    /// <summary>Reads a file with one address per line; blank lines are skipped.</summary>
    /// <param name="path">The file.</param>
    /// <returns>The addresses, in the file's order.</returns>
    /// <exception cref="PlayTestException">The file is not there or cannot be read, or a line is no address.</exception>
    public static IReadOnlyList<string> ReadFile(string path)
    {
        string[] lines;
        try
        {
            lines = File.ReadAllLines(path, Encoding.UTF8);
        }
        catch (Exception ex) when (ex is FileNotFoundException || ex is DirectoryNotFoundException)
        {
            throw new PlayTestException("There is no list of page addresses at " + Path.GetFullPath(path)
                                        + ". The frontend build writes one when it prerenders pages: build the frontend in Release with prerendering on, and check the path.", ex);
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
        {
            throw new PlayTestException("The list of page addresses at " + Path.GetFullPath(path) + " could not be read: " + ex.Message, ex);
        }
        var addresses = new List<string>();
        for (int i = 0; i < lines.Length; i++)
        {
            var line = lines[i].Trim();
            if (line.Length == 0)
            {
                continue;
            }
            if (!IsAddress(line))
            {
                throw new PlayTestException("Line " + (i + 1).ToString(CultureInfo.InvariantCulture) + " of " + Path.GetFullPath(path) + " is no page address: '" + line
                                            + "'. Each line holds " + Form + ".");
            }
            addresses.Add(line);
        }
        return addresses;
    }

    /// <summary>Reads the addresses a site lists in its sitemap: /sitemap.xml and, when that is an index, the files it names.</summary>
    /// <param name="site">The site under test, without a slash at the end.</param>
    /// <returns>The addresses, each once, in the sitemap's order.</returns>
    /// <exception cref="PlayTestException">The site has no sitemap, or a file of it is not one.</exception>
    public static async Task<IReadOnlyList<string>> ReadSitemapAsync(string site)
    {
        using var client = new HttpClient(new SocketsHttpHandler { UseCookies = false, UseProxy = !new Uri(site).IsLoopback });
        var addresses = new List<string>();
        var (locations, isIndex) = await ReadSitemapFileAsync(client, site, "/sitemap.xml").ConfigureAwait(false);
        if (!isIndex)
        {
            addresses.AddRange(locations);
        }
        else
        {
            foreach (var file in locations)
            {
                var (pages, nested) = await ReadSitemapFileAsync(client, site, file).ConfigureAwait(false);
                if (nested)
                {
                    throw new PlayTestException("The sitemap file " + site + file + " is a sitemap index inside another one, which the sitemap format does not allow.");
                }
                addresses.AddRange(pages);
            }
        }
        return addresses.Distinct(StringComparer.Ordinal).ToArray();
    }

    private static async Task<(List<string> Locations, bool IsIndex)> ReadSitemapFileAsync(HttpClient client, string site, string address)
    {
        var url = site + address;
        try
        {
            using var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                throw new PlayTestException("The sitemap file " + url + " was answered with status " + ((int)response.StatusCode).ToString(CultureInfo.InvariantCulture)
                                            + ". A site has a sitemap when its frontend was built in Release with the sitemap on; else give the page addresses yourself.");
            }
            using var content = await response.Content.ReadAsStreamAsync().ConfigureAwait(false);
            using var reader = XmlReader.Create(content, new XmlReaderSettings { Async = true, IgnoreComments = true, IgnoreWhitespace = true });
            return await ReadLocationsAsync(reader, url).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is HttpRequestException || ex is TaskCanceledException || ex is IOException)
        {
            throw new PlayTestException("The sitemap file " + url + " could not be fetched: " + ex.Message, ex);
        }
        catch (XmlException ex)
        {
            throw NoSitemap(url, ex.Message, ex);
        }
    }

    private static async Task<(List<string> Locations, bool IsIndex)> ReadLocationsAsync(XmlReader reader, string url)
    {
        await reader.MoveToContentAsync().ConfigureAwait(false);
        bool isIndex = reader.LocalName == "sitemapindex";
        if (reader.NamespaceURI != SitemapNamespace || (!isIndex && reader.LocalName != "urlset"))
        {
            throw NoSitemap(url, "its root element is <" + reader.Name + ">", null);
        }
        var locations = new List<string>();
        while (!reader.EOF)
        {
            // Extensions (pictures, videos) have <loc> elements too, in namespaces of their own.
            if (reader.NodeType == XmlNodeType.Element && reader.LocalName == "loc" && reader.NamespaceURI == SitemapNamespace)
            {
                // Moves on to the node after the element: no Read of ours, or the next element would be skipped.
                var location = (await reader.ReadElementContentAsStringAsync().ConfigureAwait(false)).Trim();
                locations.Add(FromRoot(location) ?? throw NoSitemap(url, "'" + location + "' is no address of a page", null));
            }
            else
            {
                await reader.ReadAsync().ConfigureAwait(false);
            }
        }
        return (locations, isIndex);
    }

    /// <summary>
    /// A sitemap's address without its scheme and host, which are those of the published site and not of the site under
    /// test. The text is cut, not parsed: its percent-encoding stays as it is written.
    /// </summary>
    private static string FromRoot(string location)
    {
        if (!Uri.TryCreate(location, UriKind.Absolute, out var parsed) || (parsed.Scheme != Uri.UriSchemeHttp && parsed.Scheme != Uri.UriSchemeHttps))
        {
            return null;
        }
        int host = location.IndexOf("://", StringComparison.Ordinal) + 3;
        int path = location.IndexOf('/', host);
        var address = path < 0 ? "/" : location.Substring(path);
        return IsAddress(address) ? address : null;
    }

    private static PlayTestException NoSitemap(string url, string why, Exception cause)
        => new PlayTestException("The answer for " + url + " is no sitemap: " + why + ". A site has a sitemap when its frontend was built in Release with the sitemap on.", cause);
}
