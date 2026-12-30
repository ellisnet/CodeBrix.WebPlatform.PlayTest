using System;
using System.Collections.Concurrent;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Support;

/// <summary>
/// A site of plain documents WITHOUT any script, shaped like the pages a frontend build prerenders, on a dynamic loopback
/// port: one document per outcome of <see cref="PrerenderCheck"/>. The application's part - removing the mark, writing to
/// the console - is played by the test through the library's own API (<see cref="PlayApplicationIn"/>), because the pages
/// of the suite carry no script of their own. It is NOT the fixture application (Support/PlayTestSite.cs), whose pages are
/// not prerendered.
/// </summary>
internal sealed class PrerenderedSite : IAsyncDisposable
{
    /// <summary>The reason the application of <c>/drawn-afresh</c> gives.</summary>
    public const string RedrawnReason = "the page holds 145 nodes and the application drew 146.\nLook for what differs.";

    /// <summary>The error the application of <c>/stopped</c> writes.</summary>
    public const string StoppedText = "The application could not be attached to this page, and it has stopped: a part of the page is not there.";

    /// <summary>The reason the application of <c>/waiting</c> gives, in the platform's words.</summary>
    public const string WaitingReason = "it is still waiting for an answer or for a piece of its code. The page stays as it arrived until that is there.";

    /// <summary>Everything a prerendered page may say about the mark without being marked: in a text, a comment, a data block and an attribute's value.</summary>
    public const string MentionsTheMark =
        "<!DOCTYPE html>\n<html lang=\"en\">\n<head>\n<meta charset=\"utf-8\">\n<title><div data-attach></title>\n</head>\n<body>\n<!-- <div data-attach=\"1:2\"> -->\n"
        + "<div id=\"main\" title='a > b <p data-attach>' class=data-attach data-attached=\"x\"><p>The attribute data-attach, as in &lt;div data-attach&gt;.</p></div>\n"
        + "<script type=\"application/json\">{\"text\":\"<div data-attach=1>\"}</script>\n</body>\n</html>\n";

    private const string Attached = "() => document.querySelector('[data-attach]').removeAttribute('data-attach')";
    private const string AttachedAfter = "delay => { setTimeout(() => document.querySelector('[data-attach]').removeAttribute('data-attach'), delay); }";
    private const string DrawnAfresh = "reason => { console.warn('The page was drawn afresh in place, not attached to as it arrived: ' + reason); document.querySelector('[data-attach]').removeAttribute('data-attach'); }";
    private const string Talkative = "reason => { console.warn('The page was drawn afresh in place, not attached to as it arrived: ' + reason); for (let i = 0; i < 300; i++) { console.log('line ' + i); } document.querySelector('[data-attach]').removeAttribute('data-attach'); }";
    private const string Waiting = "reason => { console.warn('The application is not attached to this page yet: ' + reason); }";
    private const string WaitingLongAgo = "reason => { console.warn('The application is not attached to this page yet: ' + reason); for (let i = 0; i < 300; i++) { console.log('line ' + i); } }";
    private const string WaitingForAFile = "reason => { document.head.appendChild(Object.assign(document.createElement('link'), { rel: 'stylesheet', href: '/missing/piece.css' })); console.warn('The application is not attached to this page yet: ' + reason); }";
    private const string AttachedAtLast = "reason => { console.warn('The application is not attached to this page yet: ' + reason); setTimeout(() => document.querySelector('[data-attach]').removeAttribute('data-attach'), 500); }";
    private const string Stopped = "text => { console.error(text); }";
    private const string Broken = "() => { setTimeout(() => { throw new Error('the application is broken'); }, 0); }";
    private const string Quiet = "() => { console.warn('An ordinary warning.'); console.error('An ordinary error.'); document.querySelector('[data-attach]').removeAttribute('data-attach'); }";

    private readonly WebApplication application;
    private readonly ConcurrentDictionary<string, int> requests = new ConcurrentDictionary<string, int>(StringComparer.Ordinal);
    private readonly object gate = new object();
    private int open;

    private PrerenderedSite(WebApplication application)
    {
        this.application = application;
    }

    /// <summary>The site's address, ending in '/'.</summary>
    public string Url => application.Urls.Single() + "/";

    /// <summary>The largest number of pages that were being answered or waiting for their application at one time.</summary>
    public int MostOpenAtOnce { get; private set; }

    /// <summary>What <c>/sitemap.xml</c> answers, or null for a good sitemap index.</summary>
    public string Sitemap { get; set; }

    /// <summary>Starts the site.</summary>
    /// <returns>The running site.</returns>
    public static async Task<PrerenderedSite> StartAsync()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        var application = builder.Build();
        var site = new PrerenderedSite(application);
        application.Run(site.AnswerAsync);
        await application.StartAsync();
        return site;
    }

    /// <summary>
    /// Plays the application on every page the context opens from now on: what the page's address says happens once the
    /// page's document is there.
    /// </summary>
    /// <param name="context">The context.</param>
    public void PlayApplicationIn(IBrowserContext context)
        => context.Page += (_, page) => page.DOMContentLoaded += (_, _) => _ = PlayAsync(page);

    /// <summary>How often the site was asked for a path.</summary>
    /// <param name="path">The path.</param>
    /// <returns>The number of requests.</returns>
    public int RequestsFor(string path) => requests.TryGetValue(path, out var count) ? count : 0;

    /// <inheritdoc/>
    public async ValueTask DisposeAsync() => await application.DisposeAsync();

    /// <summary>A prerendered page's document: the root element carries the mark.</summary>
    /// <param name="path">The page's path, shown as its text.</param>
    /// <returns>The markup.</returns>
    private static string Prerendered(string path)
        => "<!DOCTYPE html>\n<html lang=\"en\">\n<head>\n<meta charset=\"utf-8\">\n<title>Prerendered</title>\n</head>\n<body>\n<div id=\"main\" data-attach=\"2:0011223344556677\"><p>" + path
           + "</p></div>\n<script type=\"application/json\" id=\"codebrix-prerender\">{}</script>\n</body>\n</html>\n";

    /// <summary>A text of cuneiform signs, each of them two UTF-16 units, longer than Chrome and Edge send whole.</summary>
    /// <param name="letters">How many letters stand before the signs.</param>
    /// <returns>The text.</returns>
    public static string LongText(int letters) => new string('x', letters) + string.Concat(Enumerable.Repeat("\U00012000", 12000));

    private static string WithLongText(int letters)
        => Prerendered("signs").Replace("<p>signs</p>", "<p data-testid=\"long\">" + LongText(letters) + "</p><p data-testid=\"sign\" title=\"\U0001202D\">\U00012000 \U0001F600</p>", StringComparison.Ordinal);

    private async Task PlayAsync(IPage page)
    {
        var uri = new Uri(page.Url);
        try
        {
            switch (uri.AbsolutePath.Split('/')[1])
            {
                case "attached":
                case "long-text":
                    await page.EvaluateAsync(Attached);
                    break;
                case "counted":
                    await Task.Delay(300);
                    lock (gate)
                    {
                        open--;
                    }
                    await page.EvaluateAsync(Attached);
                    break;
                case "attached-after":
                    await page.EvaluateAsync(AttachedAfter, int.Parse(uri.AbsolutePath.Split('/')[2], CultureInfo.InvariantCulture));
                    break;
                case "drawn-afresh":
                    await page.EvaluateAsync(DrawnAfresh, RedrawnReason);
                    break;
                case "talkative":
                    await page.EvaluateAsync(Talkative, RedrawnReason);
                    break;
                case "waiting":
                    await page.EvaluateAsync(Waiting, WaitingReason);
                    break;
                case "waiting-long-ago":
                    await page.EvaluateAsync(WaitingLongAgo, WaitingReason);
                    break;
                case "waiting-for-a-file":
                    await page.EvaluateAsync(WaitingForAFile, WaitingReason);
                    break;
                case "attached-at-last":
                    await page.EvaluateAsync(AttachedAtLast, WaitingReason);
                    break;
                case "stopped":
                    await page.EvaluateAsync(Stopped, StoppedText);
                    break;
                case "broken":
                    await page.EvaluateAsync(Broken);
                    break;
                case "quiet":
                    await page.EvaluateAsync(Quiet);
                    break;
            }
        }
        catch (PlayTestException)
        {
            // The check closed the page first.
        }
    }

    private async Task AnswerAsync(HttpContext context)
    {
        var path = context.Request.Path.Value;
        requests.AddOrUpdate(path, 1, (_, n) => n + 1);
        var first = path.Split('/')[1];
        switch (first)
        {
            case "counted":
                lock (gate)
                {
                    MostOpenAtOnce = Math.Max(MostOpenAtOnce, ++open);
                }
                break;
            case "missing":
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                break;
            case "elsewhere":
                context.Response.Redirect("/attached");
                return;
            case "silent":
                await Task.Delay(TimeSpan.FromSeconds(60), context.RequestAborted).ContinueWith(_ => { }, TaskScheduler.Default);
                return;
            case "cut-off":
                context.Abort();
                return;
            case "sitemap.xml":
            case "sitemap-site.xml":
            case "sitemap-parts.xml":
                await AnswerSitemapAsync(context, first);
                return;
        }
        if (first == "attached")
        {
            // As a backend serves a page: kept by the browser, asked for again with its tag.
            context.Response.Headers.CacheControl = "no-cache";
            context.Response.Headers.ETag = "\"page\"";
            if (context.Request.Headers.IfNoneMatch == "\"page\"")
            {
                context.Response.StatusCode = StatusCodes.Status304NotModified;
                return;
            }
        }
        context.Response.ContentType = "text/html; charset=utf-8";
        await context.Response.WriteAsync(first switch
        {
            "application" or "missing" => MentionsTheMark,
            "long-text" => WithLongText(int.Parse(path.Split('/')[2], CultureInfo.InvariantCulture)),
            _ => Prerendered(path),
        }, context.RequestAborted);
    }

    // The addresses name the published site, as a real sitemap does.
    private Task AnswerSitemapAsync(HttpContext context, string file)
    {
        const string Head = "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n";
        context.Response.ContentType = "text/xml; charset=utf-8";
        return context.Response.WriteAsync(file switch
        {
            "sitemap.xml" when Sitemap != null => Sitemap,
            "sitemap.xml" => Head + "<sitemapindex xmlns=\"http://www.sitemaps.org/schemas/sitemap/0.9\"><sitemap><loc>https://app.example.com/sitemap-site.xml</loc></sitemap>"
                             + "<sitemap>\n<loc>\nhttps://app.example.com/sitemap-parts.xml\n</loc><lastmod>2026-01-01</lastmod></sitemap></sitemapindex>",
            "sitemap-site.xml" => Head + "<urlset xmlns=\"http://www.sitemaps.org/schemas/sitemap/0.9\" xmlns:image=\"http://www.google.com/schemas/sitemap-image/1.1\">"
                                  + "<url><loc>https://app.example.com</loc></url><url><loc>https://app.example.com/attached/%C3%98asys%20home</loc><lastmod>2026-01-01</lastmod>"
                                  + "<image:image><image:loc>https://app.example.com/picture.png</image:loc></image:image></url></urlset>",
            _ => Head + "<urlset xmlns=\"http://www.sitemaps.org/schemas/sitemap/0.9\"><url><loc>https://app.example.com/application?a=1&amp;b=2</loc></url>"
                 + "<url><loc>https://app.example.com/</loc></url></urlset>",
        });
    }
}
