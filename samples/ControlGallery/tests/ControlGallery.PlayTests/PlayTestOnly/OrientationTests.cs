using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest;
using SilverAssertions;
using Xunit;

namespace ControlGallery.Tests;

/// <summary>
/// PLAYTEST ONLY: the fixed viewport and its orientation. Every page is 1920x1080 (landscape) at scale 1 unless the
/// test, its class or the assembly asks for portrait (1080x1920) with [PlayTestOrientation]; a whole run can be turned
/// with --orientation portrait. The gallery lays its navigation out beside the page in landscape and above it in
/// portrait.
/// </summary>
[Collection(GalleryCollection.Name)]
public sealed class OrientationTests(GalleryFixture fixture) : ApplicationTests(fixture)
{
    [PlayTestFact]
    [PlayTestOrientation(ScreenOrientation.Portrait)]
    [PlayTestBrowser(Browser.Chrome, Browser.Edge, Browser.Firefox)]
    public async Task A_portrait_test_gets_a_1080x1920_page_with_the_navigation_above_it()
    {
        await Page.GotoAsync("/environment");

        await Expect(Id("viewport-size")).ToHaveTextAsync("Viewport: 1080x1920");
        await Expect(Id("orientation")).ToHaveTextAsync("Orientation: portrait");
        var navigation = await Id("main-nav").BoundingBoxAsync();
        var content = await Id("page-content").BoundingBoxAsync();
        (navigation.Y + navigation.Height).Should().BeLessThanOrEqualTo(content.Y);
    }

    // Named explicitly, so the test stays landscape even in a run started with --orientation portrait.
    [PlayTestFact]
    [PlayTestOrientation(ScreenOrientation.Landscape)]
    public async Task A_landscape_test_has_the_navigation_beside_the_page()
    {
        await Page.GotoAsync("/environment");

        await Expect(Id("viewport-size")).ToHaveTextAsync("Viewport: 1920x1080");
        await Expect(Id("orientation")).ToHaveTextAsync("Orientation: landscape");
        var navigation = await Id("main-nav").BoundingBoxAsync();
        var content = await Id("page-content").BoundingBoxAsync();
        (navigation.X + navigation.Width).Should().BeLessThanOrEqualTo(content.X);
    }
}
