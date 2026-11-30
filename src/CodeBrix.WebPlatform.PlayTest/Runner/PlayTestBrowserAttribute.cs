using System;

namespace CodeBrix.WebPlatform.PlayTest;

/// <summary>
/// Names the browsers a test runs on; each browser becomes its own test case, with the trait
/// <c>PlayTestBrowser=&lt;Name&gt;</c> and the browser at the end of the display name.
/// </summary>
/// <remarks>
/// <para>The attribute is plain metadata: the runner adapter compiled into the test project reads it, through
/// <see cref="PlayTestBrowsers.Resolve(System.Reflection.MethodInfo, Type)"/>. In an xUnit v3 project the test
/// uses <c>[PlayTestFact]</c> or <c>[PlayTestTheory]</c>; a plain <c>[Fact]</c> or <c>[Theory]</c> is not
/// multiplied, and one that carries this attribute fails with a message naming the attribute to use.</para>
/// <para>It can sit on a test method, a test class or the assembly. The nearest level that has any wins, for
/// the browser list and for <see cref="WhenMissing"/>. A test with no attribute at any level runs on the project
/// default browser only (Chrome unless the run says otherwise).</para>
/// <para>It can be applied more than once at one level, so different browsers can have different
/// <see cref="WhenMissing"/> modes: Chrome required, Firefox optional.</para>
/// <code>
/// [PlayTestFact]
/// [PlayTestBrowser(Browser.Chrome)]
/// [PlayTestBrowser(Browser.Firefox, WhenMissing = MissingBrowser.Skip)]
/// public async Task Signing_in_shows_the_dashboard() { ... }
/// </code>
/// </remarks>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class | AttributeTargets.Assembly, AllowMultiple = true, Inherited = true)]
public sealed class PlayTestBrowserAttribute : Attribute
{
    /// <summary>
    /// Names the browsers a test runs on, one test case each.
    /// </summary>
    /// <param name="browsers">The browsers. A browser may be named only once at one level.</param>
    public PlayTestBrowserAttribute(params Browser[] browsers)
    {
        Browsers = browsers ?? Array.Empty<Browser>();
    }

    /// <summary>
    /// Gets the browsers this attribute names, in the order given.
    /// </summary>
    public Browser[] Browsers { get; }

    /// <summary>
    /// Gets or sets what happens when one of these browsers is not installed: the case fails before any test
    /// code runs (<see cref="MissingBrowser.Fail"/>, the default) or is reported as skipped
    /// (<see cref="MissingBrowser.Skip"/>). A run-level setting (<c>--missing-browser</c>, the
    /// <c>CODEBRIX_PLAYTEST_MISSING_BROWSER</c> environment variable or the <c>CodeBrixPlayTestMissingBrowser</c>
    /// project property) overrides it for every case.
    /// </summary>
    public MissingBrowser WhenMissing { get; set; } = MissingBrowser.Fail;
}
