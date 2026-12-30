using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Engine;
using CodeBrix.WebPlatform.PlayTest.Internal;
using CodeBrix.WebPlatform.PlayTest.Tests.Support;
using SilverAssertions;
using Xunit;
using static CodeBrix.WebPlatform.PlayTest.Assertions;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Internal;

/// <summary>
/// The injected-function catalogue and its guard (plan 5.4): a broad slice of the library's operations runs on each
/// browser with every protocol message recorded, and the test fails if any script text was sent that is neither a
/// catalogue entry nor the test author's own EvaluateAsync text.
/// </summary>
[Trait("Category", "Integration")]
public class InjectedFunctionsTests
{
    private static readonly string[] ScriptCommands =
    {
        "Runtime.evaluate", "Runtime.callFunctionOn", "Runtime.compileScript", "Page.addScriptToEvaluateOnNewDocument",
        "script.evaluate", "script.callFunction", "script.addPreloadScript",
    };

    [Fact]
    public void Every_entry_has_a_unique_name_its_reasons_and_small_code()
    {
        //Act
        var entries = InjectedFunctions.All.ToList();

        //Assert
        entries.Select(e => e.Name).Should().OnlyHaveUniqueItems();
        entries.Should().OnlyContain(e => !string.IsNullOrWhiteSpace(e.Name) && !string.IsNullOrWhiteSpace(e.Returns) && !string.IsNullOrWhiteSpace(e.Why));
        entries.Should().OnlyContain(e => e.Code.Length <= 320);
        entries.Count.Should().Be(Enum.GetValues<CatalogueFunction>().Length);
        entries.Where(e => e.World == CatalogueWorld.Main).Select(e => e.Name).Should().Equal("elementArray");
    }

    [Theory]
    [MemberData(nameof(AllBrowsers.Each), MemberType = typeof(AllBrowsers))]
    public async Task Only_catalogue_functions_and_the_authors_own_script_reach_the_page(Browser browser)
    {
        //Arrange
        var sink = new RecordingSink();
        using var playTest = await PlayTest.CreateAsync();
        ((PlayTestImpl)playTest).ProtocolLog = sink;
        await using var launched = await SharedBrowsers.TypeOf(playTest, browser).LaunchAsync(SharedBrowsers.LaunchOptions(browser));
        var developer = new List<string>();
        string Author(string expression)
        {
            developer.Add(expression);
            return expression;
        }

        //Act
        await RunBroadSliceAsync(launched, browser, Author);
        var context = await launched.NewContextAsync();
        var page = await context.NewPageAsync();
        await page.GotoAsync(await BrowserTest.SiteUrlAsync("/input"));
        await BrowserTest.WaitForTitleAsync(page, "Keyboard and pointer - PlayTest Site");
        await page.GetByTestId("key-area").FocusAsync();
        await page.Keyboard.DownAsync("Shift");
        await context.CloseAsync();
        await using var prerendered = await PrerenderedSite.StartAsync();
        await using var visitor = await launched.NewContextAsync();
        var report = await PrerenderCheck.RunAsync(visitor, prerendered.Url, new[] { "/never", "/application", "/missing" }, new PrerenderCheckOptions { Timeout = 1000 });

        //Assert
        report.Count(PrerenderOutcome.NotAttachedInTime).Should().Be(1, "the check watched a page, and so read its elements and console");
        var allowed = InjectedFunctions.All.Select(e => e.Code).Concat(developer).Concat(developer.Select(Evaluation.Normalize)).Select(t => t.Trim()).ToHashSet(StringComparer.Ordinal);
        var sent = Scripts(sink).ToList();
        sent.Should().NotBeEmpty();
        sent.Where(s => !allowed.Contains(s.Text.Trim())).Select(s => s.Method + ": " + s.Text).Should().BeEmpty();
        var catalogueCodes = InjectedFunctions.All.Where(e => e.World == CatalogueWorld.Isolated).Select(e => e.Code).ToHashSet(StringComparer.Ordinal);
        if (browser == Browser.Firefox)
        {
            sent.Where(s => catalogueCodes.Contains(s.Text)).Should().OnlyContain(s => s.Sandboxed);
            sink.Entries.Should().Contain(e => e.Direction == ProtocolLogDirection.Sent && e.Method == "input.releaseActions");
        }
        else
        {
            sent.Where(s => catalogueCodes.Contains(s.Text)).Should().OnlyContain(s => s.IsolatedOrElement);
            sink.Entries.Should().Contain(e => e.Direction == ProtocolLogDirection.Sent && e.Method == "Input.dispatchKeyEvent" && e.Text.Contains("\"keyUp\"") && e.Text.Contains("\"Shift\""));
        }
    }

    private static async Task RunBroadSliceAsync(IBrowser browser, Browser kind, Func<string, string> author)
    {
        var context = await browser.NewContextAsync();
        try
        {
            var page = await context.NewPageAsync();
            await page.GotoAsync(await BrowserTest.SiteUrlAsync("/locators"));
            await BrowserTest.WaitForTitleAsync(page, "Locators - PlayTest Site");
            await page.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).ClickAsync();
            await Expect(page.GetByTestId("save-exact")).ToBeInViewportAsync();
            await page.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("save", RegexOptions.IgnoreCase) }).First.HoverAsync();
            await page.GetByText("Hello").TextContentAsync();
            await page.GetByLabel("First name").FillAsync("Ada");
            await page.GetByPlaceholder("nickname").PressSequentiallyAsync("x");
            await page.GetByAltText("blue square").BoundingBoxAsync();
            await page.GetByTitle("A title attribute").InnerTextAsync();
            await page.GetByTestId("text-nested").InnerHTMLAsync();
            await page.Locator("button").Filter(new() { HasText = "Hidden by", Visible = true }).CountAsync();
            await page.GetByTestId("readonly-input").InputValueAsync();
            await page.GetByTestId("disabled-button").IsEnabledAsync();
            await page.GetByRole(AriaRole.Button, new() { Name = "Shadow button" }).ClickAsync();
            await page.GetByTestId("text-hello").EvaluateAsync<string>(author("element => element.textContent"));
            await page.GetByRole(AriaRole.Button, new() { Name = "Duplicate" }).EvaluateAllAsync<int>(author("elements => elements.length"));
            await page.EvaluateAsync<int>(author("1 + 2"));
            await page.ContentAsync();
            await Expect(page.GetByTestId("text-hello")).ToHaveTextAsync("Hello, PlayTest", new() { UseInnerText = true });
            await Expect(page.GetByTestId("save-exact")).ToHaveCSSAsync("cursor", new Regex("."));
            await Expect(page.GetByTestId("icon-button")).ToHaveAccessibleNameAsync("Close panel");
            await Expect(page.GetByTestId("icon-button")).ToHaveRoleAsync(AriaRole.Button);
            await Expect(page).ToHaveTitleAsync("Locators - PlayTest Site");

            await page.GotoAsync(await BrowserTest.SiteUrlAsync("/forms"));
            await BrowserTest.WaitForTitleAsync(page, "Forms - PlayTest Site");
            await page.GetByLabel("Full name").FillAsync("Grace");
            await page.GetByLabel("Full name").ClearAsync();
            await page.GetByLabel("Subscribe to the newsletter").CheckAsync();
            await page.GetByLabel("Country").SelectOptionAsync("se");
            await page.GetByLabel("Toppings").SelectOptionAsync(new[] { "ham", "olives" });
            await page.GetByLabel("Date").FillAsync("2026-03-15");
            await page.GetByLabel("Colour").FillAsync("#123456");
            await page.GetByRole(AriaRole.Textbox, new() { Name = "Editable notes" }).FillAsync("notes");
            await page.GetByLabel("Events field").PressAsync("ControlOrMeta+a");
            await page.Keyboard.TypeAsync("é!");
            await page.Keyboard.InsertTextAsync("inserted");
            await Expect(page.GetByLabel("Subscribe to the newsletter")).ToHaveJSPropertyAsync("checked", true);
            await Expect(page.GetByLabel("Toppings")).ToHaveValuesAsync(new[] { "ham", "olives" });
            await Expect(page.GetByLabel("Events field")).ToBeFocusedAsync();
            await page.GetByLabel("Events field").WaitForFunctionAsync(author("field => field.value.length > 0"));

            await page.GotoAsync(await BrowserTest.SiteUrlAsync("/actions"));
            await BrowserTest.WaitForTitleAsync(page, "Actions - PlayTest Site");
            await page.GetByRole(AriaRole.Button, new() { Name = "Covered button" }).ClickAsync();
            await page.GetByRole(AriaRole.Region, new() { Name = "Scrolling box" }).GetByRole(AriaRole.Button).ClickAsync();
            await page.GetByTestId("far-button").ScrollIntoViewIfNeededAsync();
            await page.GetByTestId("double-click-button").DblClickAsync();

            await page.GotoAsync(await BrowserTest.SiteUrlAsync("/input"));
            await BrowserTest.WaitForTitleAsync(page, "Keyboard and pointer - PlayTest Site");
            await page.Mouse.MoveAsync(100, 100, new() { Steps = 3 });
            await page.Mouse.WheelAsync(0, 50);
            var slider = page.GetByRole(AriaRole.Slider, new() { Name = "Pointer slider" });
            await slider.DragToAsync(slider, new() { SourcePosition = new() { X = 2, Y = 5 }, TargetPosition = new() { X = 50, Y = 5 } });
            if (kind != Browser.Firefox)
            {
                await page.GetByTestId("drag-item-A").DragToAsync(page.GetByTestId("drop-zone-1"));
            }

            // Phase 5: dialogs, files, downloads, saved state (localStorage read from a page and through a storage page,
            // written into a new context), cookies, permissions, popups.
            await page.GotoAsync(await BrowserTest.SiteUrlAsync("/dialogs"));
            await BrowserTest.WaitForTitleAsync(page, "Dialogs - PlayTest Site");
            page.Dialog += async (_, dialog) => await dialog.AcceptAsync("text");
            await page.GetByRole(AriaRole.Button, new() { Name = "Show prompt" }).ClickAsync();
            await Expect(page.GetByTestId("dialogs-status")).ToHaveTextAsync("Prompt result: text");
            await page.GotoAsync(await BrowserTest.SiteUrlAsync("/files"));
            await BrowserTest.WaitForTitleAsync(page, "Files - PlayTest Site");
            await page.GetByLabel("Several files").SetInputFilesAsync(new FilePayload { Name = "a.txt", Buffer = new byte[] { 65 } });
            await page.GetByLabel("Several files").SetInputFilesAsync(Array.Empty<FilePayload>());
            var chooser = await page.RunAndWaitForFileChooserAsync(() => page.GetByRole(AriaRole.Button, new() { Name = "Choose a file" }).ClickAsync());
            await chooser.SetFilesAsync(new FilePayload { Name = "b.txt", Buffer = new byte[] { 66 } });
            var download = await page.RunAndWaitForDownloadAsync(() => page.GetByRole(AriaRole.Link, new() { Name = "Download the attachment" }).ClickAsync());
            await download.PathAsync();
            await page.GotoAsync(await BrowserTest.SiteUrlAsync("/state"));
            await BrowserTest.WaitForTitleAsync(page, "State - PlayTest Site");
            await page.GetByTestId("preference-blue").CheckAsync();
            await Expect(page.GetByTestId("preference-value")).ToHaveTextAsync("Preference: blue");
            await context.AddCookiesAsync(new[] { new Cookie { Name = "slice", Value = "1", Url = await BrowserTest.SiteUrlAsync("/") } });
            await context.GrantPermissionsAsync(new[] { "geolocation" });
            var live = await context.StorageStateAsync();
            await page.GotoAsync(await BrowserTest.SiteUrlAsync("/popups"));
            await BrowserTest.WaitForTitleAsync(page, "Popups - PlayTest Site");
            var saved = await context.StorageStateAsync();
            var popup = await page.RunAndWaitForPopupAsync(() => page.GetByRole(AriaRole.Button, new() { Name = "Open with window.open" }).ClickAsync());
            await Expect(popup.GetByTestId("popup-target-marker")).ToBeVisibleAsync();
            await context.ClearCookiesAsync(new() { Name = "slice" });
            await context.ClearPermissionsAsync();
            var restored = await browser.NewContextAsync(new BrowserNewContextOptions { StorageState = saved, Locale = "de-DE", TimezoneId = "Europe/Berlin" });
            try
            {
                var restoredPage = await restored.NewPageAsync();
                await restoredPage.GotoAsync(await BrowserTest.SiteUrlAsync("/state"));
                await Expect(restoredPage.GetByTestId("preference-value")).ToHaveTextAsync("Preference: blue");
                live.Should().Contain("playtest.preference");
            }
            finally
            {
                await restored.CloseAsync();
            }
            // Phase 6: network observation, routes, extra headers, console and errors, WebSockets - all protocol.
            await context.SetExtraHTTPHeadersAsync(new Dictionary<string, string> { ["X-Slice"] = "network" });
            await page.RouteAsync("**/api/network/fast", route => route.FulfillAsync(new() { Json = new { message = "slice", count = 1 } }));
            await context.RouteAsync("**/api/network/echo", route => route.ContinueAsync());
            await page.GotoAsync(await BrowserTest.SiteUrlAsync("/network"), new() { Referer = "http://slice.example/" });
            await BrowserTest.WaitForTitleAsync(page, "Network - PlayTest Site");
            var fast = await page.RunAndWaitForResponseAsync(() => page.GetByTestId("call-fast").ClickAsync(), "**/api/network/fast");
            await fast.BodyAsync();
            var echo = await page.RunAndWaitForResponseAsync(() => page.GetByTestId("call-echo").ClickAsync(), "**/api/network/echo");
            await echo.Request.AllHeadersAsync();
            await echo.TextAsync();
            await page.RunAndWaitForConsoleMessageAsync(() => page.GetByTestId("console-log").ClickAsync());
            await page.GetByTestId("throw-error").ClickAsync();
            await page.RunAndWaitForWebSocketAsync(() => page.GetByTestId("ws-connect").ClickAsync(), new() { Predicate = w => w.Url.EndsWith("/api/ws/echo", StringComparison.Ordinal) });
            await context.SetOfflineAsync(true);
            await context.SetOfflineAsync(false);
            await page.UnrouteAllAsync();
            await context.UnrouteAllAsync();
            (await page.ConsoleMessagesAsync()).Should().NotBeEmpty();

            // Phase 7: screenshots with every option the browser offers (all protocol: the caret stylesheet and the
            // animation commands are CSS and Animation-domain commands, no script), and the WebGPU probe (webGpuInfo).
            await page.GotoAsync(await BrowserTest.SiteUrlAsync("/canvas"));
            await BrowserTest.WaitForTitleAsync(page, "Canvas - PlayTest Site");
            // The page is behind its popup here (still open): captures must not stall (Chrome and Edge did, phase 7).
            await page.ScreenshotAsync(new PageScreenshotOptions { FullPage = true, Caret = ScreenshotCaret.Hide, Timeout = 5000 });
            await page.ScreenshotAsync(new PageScreenshotOptions { Type = ScreenshotType.Jpeg, Clip = new Clip { X = 0, Y = 0, Width = 50, Height = 50 } });
            await page.GetByTestId("canvas-2d").ScreenshotAsync(new LocatorScreenshotOptions { Stable = true });
            if (kind != Browser.Firefox)
            {
                await page.ScreenshotAsync(new PageScreenshotOptions { OmitBackground = true, Animations = ScreenshotAnimations.Disabled });
            }
            var origin = new Uri(await BrowserTest.SiteUrlAsync("/")).GetLeftPart(UriPartial.Authority);
            await ((BrowserImpl)browser).Backend.ProbeWebGpuAsync(origin, TestContext.Current.CancellationToken);
        }
        finally
        {
            await context.CloseAsync();
        }
    }

    private static IEnumerable<(string Method, string Text, bool Sandboxed, bool IsolatedOrElement)> Scripts(RecordingSink sink)
    {
        foreach (var entry in sink.Entries.Where(e => e.Direction == ProtocolLogDirection.Sent && e.Kind == ProtocolLogKind.Command && ScriptCommands.Contains(e.Method)))
        {
            using var document = JsonDocument.Parse(entry.Text);
            var root = document.RootElement;
            var parameters = root.TryGetProperty("params", out var p) ? p : root;
            string text = null;
            foreach (var name in new[] { "expression", "functionDeclaration", "source" })
            {
                if (parameters.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String)
                {
                    text = value.GetString();
                }
            }
            bool sandboxed = parameters.TryGetProperty("target", out var target) && target.TryGetProperty("sandbox", out _);
            // A Chromium catalogue call runs on an element resolved in the isolated world (its object id) or in the world's context.
            bool isolated = parameters.TryGetProperty("objectId", out _) || parameters.TryGetProperty("executionContextId", out _);
            if (text != null)
            {
                yield return (entry.Method, text, sandboxed, isolated);
            }
        }
    }

    private sealed class RecordingSink : IProtocolLogSink
    {
        private readonly ConcurrentQueue<ProtocolLogEntry> entries = new ConcurrentQueue<ProtocolLogEntry>();

        public List<ProtocolLogEntry> Entries => entries.ToList();

        public void Write(ProtocolLogEntry entry) => entries.Enqueue(entry);
    }
}
