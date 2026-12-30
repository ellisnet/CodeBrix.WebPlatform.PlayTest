using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Hosting;
using CodeBrix.WebPlatform.PlayTest.Prerendering;

namespace CodeBrix.WebPlatform.PlayTest;

/// <summary>
/// Checks the PRERENDERED pages of a CodeBrix.WebPlatform site: opens every page in the browser and finds out whether the
/// application attached to the page as it arrived, or drew it afresh, stopped, or never attached. A page drawn afresh
/// looks right to a person, so only a check like this one finds it.
/// <code>
/// var addresses = PrerenderCheck.ReadAddressFile(listOfPrerenderedPages);
/// await PrerenderCheck.ExpectAttachedAsync(app, addresses);          // fails the test, naming every page that is not attached
/// </code>
/// </summary>
/// <remarks>
/// Each address is opened in a new page (tab), which is closed again. Only what a browser shows of itself is read - the
/// document the server sent, the page's elements and its console - and nothing is added to the page. It works on Chrome,
/// Edge and Firefox alike.
/// </remarks>
public static class PrerenderCheck
{
    /// <summary>
    /// Opens the pages of an application under test and fails unless every one is attached to as it arrived. The pages
    /// share one fresh context of the application's current browser, which is closed at the end.
    /// </summary>
    /// <param name="application">The application under test.</param>
    /// <param name="addresses">The pages' addresses from the site's root, percent-encoded, such as <c>/sources/7</c>.</param>
    /// <param name="options">The options, or null for the defaults.</param>
    /// <returns>The report of a check that passed.</returns>
    /// <exception cref="PlayTestAssertionException">A page is not attached, no page is, or the list is empty; the message
    /// lists the pages with their outcomes and reasons.</exception>
    /// <exception cref="ArgumentException">An address is not one from the site's root, or an option is out of range.</exception>
    public static async Task<PrerenderCheckReport> ExpectAttachedAsync(PlayTestApplication application, IEnumerable<string> addresses, PrerenderCheckOptions options = null)
        => Passed(await RunAsync(application, addresses, options).ConfigureAwait(false));

    /// <summary>
    /// Opens the pages of a site in a context of the caller's own - with its cookies, saved state, routes and viewport - and
    /// fails unless every one is attached to as it arrived.
    /// </summary>
    /// <param name="context">The context to open the pages in; it stays open.</param>
    /// <param name="baseUrl">The site's address, such as <c>http://127.0.0.1:5251/</c>.</param>
    /// <param name="addresses">The pages' addresses from the site's root, percent-encoded, such as <c>/sources/7</c>.</param>
    /// <param name="options">The options, or null for the defaults.</param>
    /// <returns>The report of a check that passed.</returns>
    /// <exception cref="PlayTestAssertionException">A page is not attached, no page is, or the list is empty; the message
    /// lists the pages with their outcomes and reasons.</exception>
    /// <exception cref="ArgumentException">The site's address is not an absolute http or https URL, an address is not one from
    /// the site's root, or an option is out of range.</exception>
    public static async Task<PrerenderCheckReport> ExpectAttachedAsync(IBrowserContext context, string baseUrl, IEnumerable<string> addresses, PrerenderCheckOptions options = null)
        => Passed(await RunAsync(context, baseUrl, addresses, options).ConfigureAwait(false));

    /// <summary>
    /// Opens the pages of an application under test and reports what became of each, WITHOUT failing on a page that is not
    /// attached: for a caller who reports in a way of its own (<see cref="PrerenderCheckReport.Pages"/>) or fails later
    /// (<see cref="PrerenderCheckReport.ThrowIfFailed"/>). The pages share one fresh context of the application's current
    /// browser, which is closed at the end.
    /// </summary>
    /// <param name="application">The application under test.</param>
    /// <param name="addresses">The pages' addresses from the site's root, percent-encoded, such as <c>/sources/7</c>.</param>
    /// <param name="options">The options, or null for the defaults.</param>
    /// <returns>The report, passed or not.</returns>
    /// <exception cref="ArgumentException">An address is not one from the site's root, or an option is out of range.</exception>
    public static async Task<PrerenderCheckReport> RunAsync(PlayTestApplication application, IEnumerable<string> addresses, PrerenderCheckOptions options = null)
    {
        ArgumentNullException.ThrowIfNull(application);
        var list = Validate(addresses, options);
        var context = await application.NewContextAsync().ConfigureAwait(false);
        await using (context.ConfigureAwait(false))
        {
            return await RunAsync(context, application.BaseUrl, list, options).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Opens the pages of a site in a context of the caller's own and reports what became of each, WITHOUT failing on a page
    /// that is not attached.
    /// </summary>
    /// <param name="context">The context to open the pages in; it stays open.</param>
    /// <param name="baseUrl">The site's address, such as <c>http://127.0.0.1:5251/</c>.</param>
    /// <param name="addresses">The pages' addresses from the site's root, percent-encoded, such as <c>/sources/7</c>.</param>
    /// <param name="options">The options, or null for the defaults.</param>
    /// <returns>The report, passed or not.</returns>
    /// <exception cref="ArgumentException">The site's address is not an absolute http or https URL, an address is not one from
    /// the site's root, or an option is out of range.</exception>
    /// <exception cref="PlayTestException">The browser or the context was closed during the check.</exception>
    public static async Task<PrerenderCheckReport> RunAsync(IBrowserContext context, string baseUrl, IEnumerable<string> addresses, PrerenderCheckOptions options = null)
    {
        ArgumentNullException.ThrowIfNull(context);
        var site = SiteOf(baseUrl);
        var list = Validate(addresses, options);
        float timeout = options?.Timeout ?? PrerenderCheckOptions.DefaultTimeout;
        var results = new PrerenderedPageResult[list.Count];
        int next = -1;
        bool failed = false;
        async Task WorkAsync()
        {
            int i;
            while (!Volatile.Read(ref failed) && (i = Interlocked.Increment(ref next)) < list.Count)
            {
                try
                {
                    results[i] = await PrerenderedPageCheck.RunAsync(context, list[i], site + list[i], timeout).ConfigureAwait(false);
                }
                catch
                {
                    // The browser is gone, not a page: the other workers need not find that out one address at a time.
                    Volatile.Write(ref failed, true);
                    throw;
                }
            }
        }
        await Task.WhenAll(Enumerable.Range(0, Math.Min(options?.PagesAtOnce ?? PrerenderCheckOptions.DefaultPagesAtOnce, list.Count)).Select(_ => WorkAsync())).ConfigureAwait(false);
        return new PrerenderCheckReport(site, results, options?.AllowNotPrerendered == true);
    }

    /// <summary>
    /// Reads a text file with ONE PAGE ADDRESS PER LINE, such as the list of prerendered pages the frontend build writes:
    /// addresses from the site's root, percent-encoded (<c>/sources/7</c>), in UTF-8, with either kind of line end. Blank
    /// lines are skipped.
    /// </summary>
    /// <param name="path">The file.</param>
    /// <returns>The addresses, in the file's order (none for an empty file, which then fails the check).</returns>
    /// <exception cref="PlayTestException">The file is not there or cannot be read, or a line is no address; the message names
    /// the line.</exception>
    public static IReadOnlyList<string> ReadAddressFile(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        return PageAddresses.ReadFile(path);
    }

    /// <summary>
    /// Reads the page addresses a site lists in its own sitemap: <c>/sitemap.xml</c> and, when that is an index, the files it
    /// names, all fetched from the site under test whatever host the sitemap names. For a caller without access to the
    /// frontend build's own list.
    /// </summary>
    /// <remarks>
    /// A sitemap lists the site's PUBLIC pages, which are not exactly the prerendered ones: some of them are expected to be
    /// <see cref="PrerenderOutcome.NotPrerendered"/>, so check them with
    /// <see cref="PrerenderCheckOptions.AllowNotPrerendered"/>, and prerendered pages the sitemap leaves out are not checked.
    /// </remarks>
    /// <param name="baseUrl">The address of the site under test, such as <see cref="PlayTestApplication.BaseUrl"/>.</param>
    /// <returns>The addresses from the site's root, each once, in the sitemap's order.</returns>
    /// <exception cref="ArgumentException">Not an absolute http or https URL.</exception>
    /// <exception cref="PlayTestException">The site has no sitemap, or one that cannot be read.</exception>
    public static Task<IReadOnlyList<string>> ReadSitemapAsync(string baseUrl) => PageAddresses.ReadSitemapAsync(SiteOf(baseUrl));

    private static PrerenderCheckReport Passed(PrerenderCheckReport report)
    {
        report.ThrowIfFailed();
        return report;
    }

    /// <summary>The site's scheme, host and port: addresses start at its root, whatever path the caller's URL has.</summary>
    private static string SiteOf(string baseUrl) => HttpProbe.ToBaseAddress(baseUrl, nameof(baseUrl)).GetLeftPart(UriPartial.Authority);

    private static IReadOnlyList<string> Validate(IEnumerable<string> addresses, PrerenderCheckOptions options)
    {
        ArgumentNullException.ThrowIfNull(addresses);
        if (options?.PagesAtOnce < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(options), options.PagesAtOnce, "PrerenderCheckOptions.PagesAtOnce must be 1 or more.");
        }
        if (options?.Timeout is { } timeout && !(timeout >= 0 && float.IsFinite(timeout)))
        {
            throw new ArgumentOutOfRangeException(nameof(options), timeout, "PrerenderCheckOptions.Timeout is a number of milliseconds, 0 or more (0 means no limit).");
        }
        var list = addresses.ToArray();
        foreach (var address in list)
        {
            if (!PageAddresses.IsAddress(address))
            {
                throw new ArgumentException("'" + address + "' is no page address. Give " + PageAddresses.Form + "; the site's own address goes into the check separately.", nameof(addresses));
            }
        }
        return list;
    }
}
