using System;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace CodeBrix.WebPlatform.PlayTest.Engine;

/// <summary><see cref="IPageAssertions"/>: the page's title and address, retried by <see cref="Expectation"/>.</summary>
internal sealed class PageAssertionsImpl : IPageAssertions
{
    private readonly PageImpl page;
    private readonly bool isNot;
    private readonly string message;

    /// <summary>Creates the assertions.</summary>
    /// <param name="page">The page.</param>
    /// <param name="isNot">True for the Not form.</param>
    /// <param name="message">The author's message, or null.</param>
    public PageAssertionsImpl(PageImpl page, bool isNot, string message)
    {
        this.page = page;
        this.isNot = isNot;
        this.message = message;
    }

    /// <inheritdoc/>
    public IPageAssertions Not => new PageAssertionsImpl(page, !isNot, message);

    /// <inheritdoc/>
    public Task ToHaveTitleAsync(string titleOrRegExp, PageAssertionsToHaveTitleOptions options = default)
        => Title(ExpectedText.Of(titleOrRegExp, normalize: true), options?.Timeout);

    /// <inheritdoc/>
    public Task ToHaveTitleAsync(Regex titleOrRegExp, PageAssertionsToHaveTitleOptions options = default)
        => Title(ExpectedText.Of(titleOrRegExp, normalize: true), options?.Timeout);

    /// <inheritdoc/>
    public Task ToHaveURLAsync(string urlOrRegExp, PageAssertionsToHaveURLOptions options = default)
    {
        ArgumentNullException.ThrowIfNull(urlOrRegExp);
        // A relative address is taken against the context's base URL, as GotoAsync does.
        var expected = UrlMatcher.Resolve(page.ContextImpl.BaseUrl, urlOrRegExp);
        return Url(ExpectedText.Of(expected, ignoreCase: options?.IgnoreCase == true), options?.Timeout);
    }

    /// <inheritdoc/>
    public Task ToHaveURLAsync(Regex urlOrRegExp, PageAssertionsToHaveURLOptions options = default)
        => Url(ExpectedText.Of(urlOrRegExp, ignoreCase: options?.IgnoreCase == true), options?.Timeout);

    private Task Title(ExpectedText expected, float? timeout)
        => Expectation.RunAsync(page, "ToHaveTitleAsync", "Page", "the page", "to have title", expected.Describe(), isNot, message, timeout, async token =>
        {
            var title = await page.Backend.GetTitleAsync(page.BackendPage, token).ConfigureAwait(false);
            return new ExpectCheck(expected.Matches(title), title);
        });

    private Task Url(ExpectedText expected, float? timeout)
        => Expectation.RunAsync(page, "ToHaveURLAsync", "Page", "the page", "to have URL", expected.Describe(), isNot, message, timeout, token =>
        {
            var url = page.Url;
            return Task.FromResult(new ExpectCheck(expected.Matches(url), url));
        });
}
