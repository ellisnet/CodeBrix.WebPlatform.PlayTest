using System;
using System.Diagnostics;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Engine;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Support;

/// <summary>Helpers for the browser tests: a fresh context and page on a shared browser, and reading the fixture's pages.</summary>
internal static class BrowserTest
{
    /// <summary>How long a test waits for the fixture's WebAssembly to render something.</summary>
    public static readonly TimeSpan RenderTimeout = TimeSpan.FromSeconds(20);

    /// <summary>The test's own expression that reads an element's text by test id (the developer pass-through of EvaluateAsync).</summary>
    public const string TextByTestId = "id => { const e = document.querySelector('[data-testid=\"' + id + '\"]'); return e ? e.textContent : null; }";

    /// <summary>A fresh context on the shared browser.</summary>
    /// <param name="browser">The browser kind.</param>
    /// <param name="options">The context options, or null.</param>
    /// <returns>The context.</returns>
    public static async Task<BrowserContextImpl> NewContextAsync(Browser browser, BrowserNewContextOptions options = null)
    {
        var shared = await SharedBrowsers.GetAsync(browser);
        return (BrowserContextImpl)await shared.NewContextAsync(options);
    }

    /// <summary>A fresh context with one page.</summary>
    /// <param name="browser">The browser kind.</param>
    /// <param name="options">The context options, or null.</param>
    /// <returns>The context and its page.</returns>
    public static async Task<(BrowserContextImpl Context, PageImpl Page)> NewPageAsync(Browser browser, BrowserNewContextOptions options = null)
    {
        var context = await NewContextAsync(browser, options);
        var page = (PageImpl)await context.NewPageAsync();
        return (context, page);
    }

    /// <summary>A fresh context with one page showing a fixture page (its title set, so the application has rendered it).</summary>
    /// <param name="browser">The browser kind.</param>
    /// <param name="path">The page's path, such as "/locators".</param>
    /// <param name="pageName">The page's name, such as "Locators" (the title is "&lt;name&gt; - PlayTest Site").</param>
    /// <param name="options">The context options, or null.</param>
    /// <returns>The context and its page.</returns>
    public static async Task<(BrowserContextImpl Context, PageImpl Page)> OpenAsync(Browser browser, string path, string pageName, BrowserNewContextOptions options = null)
    {
        var (context, page) = await NewPageAsync(browser, options);
        try
        {
            await page.GotoAsync(await SiteUrlAsync(path));
            await WaitForTitleAsync(page, pageName + " - PlayTest Site");
            await WaitForStylesheetAsync(page);
            return (context, page);
        }
        catch
        {
            await context.CloseAsync();
            throw;
        }
    }

    /// <summary>The fixture's address of a path.</summary>
    /// <param name="path">The path.</param>
    /// <returns>The URL.</returns>
    public static async Task<string> SiteUrlAsync(string path) => (await PlayTestSite.GetAsync()).Url(path);

    /// <summary>Waits until an element of the fixture shows a text that starts with <paramref name="prefix"/>; returns its text.</summary>
    /// <param name="page">The page.</param>
    /// <param name="testId">The element's test id.</param>
    /// <param name="prefix">The start of the text, or null for any text.</param>
    /// <returns>The text.</returns>
    public static async Task<string> WaitForTextAsync(IPage page, string testId, string prefix = null)
    {
        var clock = Stopwatch.StartNew();
        string last = null;
        while (clock.Elapsed < RenderTimeout)
        {
            last = await page.EvaluateAsync<string>(TextByTestId, testId);
            if (last != null && (prefix == null || last.StartsWith(prefix, StringComparison.Ordinal)))
            {
                return last;
            }
            await Task.Delay(50, TestContext.Current.CancellationToken);
        }
        throw new TimeoutException("The fixture's element '" + testId + "' did not show \"" + prefix + "...\" within " + RenderTimeout.TotalSeconds
                                   + " s; its text was: " + (last ?? "(no element)"));
    }

    /// <summary>
    /// Waits until the fixture's stylesheet has loaded. The application adds its stylesheet link from the WebAssembly
    /// while it renders (the platform's document stylesheet element), so the page can show its title, and its elements,
    /// before the stylesheet applies: an element sized only by the stylesheet (an empty area) has no box until then.
    /// </summary>
    /// <param name="page">The page.</param>
    /// <returns>The work.</returns>
    public static async Task WaitForStylesheetAsync(IPage page)
    {
        var clock = Stopwatch.StartNew();
        while (clock.Elapsed < RenderTimeout)
        {
            if (await page.EvaluateAsync<bool>(StylesheetsLoaded))
            {
                return;
            }
            await Task.Delay(20, TestContext.Current.CancellationToken);
        }
        throw new TimeoutException("The fixture's stylesheet did not load within " + RenderTimeout.TotalSeconds + " s.");
    }

    /// <summary>The test's own expression: true once the page has a stylesheet link and every such link has loaded.</summary>
    public const string StylesheetsLoaded = "() => { const links = Array.from(document.querySelectorAll('link[rel=stylesheet]')); return links.length > 0 && links.every(l => l.sheet !== null); }";

    /// <summary>Waits until the page's title is <paramref name="title"/> (the fixture's WebAssembly sets it).</summary>
    /// <param name="page">The page.</param>
    /// <param name="title">The title.</param>
    /// <returns>The work.</returns>
    public static async Task WaitForTitleAsync(IPage page, string title)
    {
        var clock = Stopwatch.StartNew();
        string last = null;
        while (clock.Elapsed < RenderTimeout)
        {
            last = await page.TitleAsync();
            if (last == title)
            {
                return;
            }
            await Task.Delay(50, TestContext.Current.CancellationToken);
        }
        throw new TimeoutException("The title did not become \"" + title + "\" within " + RenderTimeout.TotalSeconds + " s; it was \"" + last + "\".");
    }
}
