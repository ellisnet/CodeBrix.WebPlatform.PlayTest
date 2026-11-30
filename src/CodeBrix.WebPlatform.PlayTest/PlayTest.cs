using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Engine;

namespace CodeBrix.WebPlatform.PlayTest;

/// <summary>
/// The entry point of the browser-driving API: <see cref="CreateAsync"/> returns the object that launches
/// installed browsers.
/// <code>
/// using var playTest = await PlayTest.CreateAsync();
/// await using var browser = await playTest.Chromium.LaunchAsync(new() { Channel = "chrome" });
/// var page = await browser.NewPageAsync();
/// await page.GotoAsync("http://127.0.0.1:5000/");
/// </code>
/// Nothing is downloaded or installed: the browsers are the ones installed on the host, driven directly
/// over their own automation protocols.
/// </summary>
public static class PlayTest
{
    /// <summary>
    /// Creates the object that launches browsers. Dispose it at the end to close every browser it launched
    /// that is still open.
    /// </summary>
    /// <returns>The browser launcher, with <see cref="IPlayTest.Chromium"/> (Chrome and Edge) and <see cref="IPlayTest.Firefox"/>.</returns>
    public static Task<IPlayTest> CreateAsync() => Task.FromResult<IPlayTest>(new PlayTestImpl());
}
