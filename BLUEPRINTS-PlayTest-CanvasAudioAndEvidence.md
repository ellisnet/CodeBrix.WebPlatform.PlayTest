# CodeBrix.WebPlatform.PlayTest Blueprints: PlayTest canvases, sound, screenshots and evidence

These recipes cover what a test can learn from pages that draw and play rather
than show text, and the pictures a test takes and leaves behind. A canvas page
is tested through the state it publishes on its element, and its picture is
measured statistically with PixelStats - colours, coverage, regions, halves,
always with a tolerance and never against a stored picture. A WebGPU page is
tested where the browser has an adapter and its fallback where it does not. A
page that plays sound is checked through the state it shows and through the
audio context PlayTest observes. Screenshots of the viewport, the whole page,
one element or a clipped area are checked by size, a whole page by statistics,
and a failing test leaves screenshots of its pages and a failure.txt of what
happened just before.

Reach for this file when the thing under test is pixels or sound, when a
picture must be checked on machines with different GPUs and fonts, or when a
test failed somewhere you cannot watch it.

This file is one of the CodeBrix.WebPlatform.PlayTest blueprints. The [index](BLUEPRINTS-Index.md)
lists every recipe across all of the blueprint files and explains the
conventions the code blocks follow.

## Recipes in this file

- [Test a canvas page through the state it publishes](#test-a-canvas-page-through-the-state-it-publishes)
- [Measure a canvas picture with PixelStats](#measure-a-canvas-picture-with-pixelstats)
- [Require a WebGPU adapter, or test the fallback](#require-a-webgpu-adapter-or-test-the-fallback)
- [Test a page that plays sound](#test-a-page-that-plays-sound)
- [Observe a page's audio context](#observe-a-pages-audio-context)
- [Take screenshots of the page, the whole page, an element or an area](#take-screenshots-of-the-page-the-whole-page-an-element-or-an-area)
- [Measure a whole page screenshot statistically](#measure-a-whole-page-screenshot-statistically)
- [Read the evidence a failing test leaves](#read-the-evidence-a-failing-test-leaves)

## Related blueprints

- [BLUEPRINTS-PlayTest-MakingPagesTestable.md](BLUEPRINTS-PlayTest-MakingPagesTestable.md) - the canvas attributes, the WebGPU fallback and the audio read-outs these tests wait for
- [BLUEPRINTS-PlayTest-SetupAndFixtures.md](BLUEPRINTS-PlayTest-SetupAndFixtures.md) - choosing browsers per test, recording a run and running headed
- [BLUEPRINTS-ControlsAndBrowserBehaviours.md](BLUEPRINTS-ControlsAndBrowserBehaviours.md) - how the gallery draws its 2D and WebGPU pictures and plays its tone
- [BLUEPRINTS-NotYetCovered.md](BLUEPRINTS-NotYetCovered.md) - the PixelStats comparisons, screenshot options and recording settings no test here uses

---

## Canvases and WebGPU

### Test a canvas page through the state it publishes

**Also seen in.** AGENT-README.txt, READING APPLICATION STATE (the canvas advice).

**When you want this.** A page draws on a canvas (WebGPU, 2D, a game, a plot).
There are no elements inside a canvas to find, and the WebAssembly's state is
not reachable from the test.

**The shape.** The PAGE publishes its key state as attributes on the canvas
element: `data-state="ready"` after the first frame, a frame count, the surface
size, the adapter name, and role `img` with a label. The test waits for the
attributes with retrying assertions. Where WebGPU may be missing, the page
shows a fallback element instead, and the test accepts either with `Or`.

**Code.**

The canvas layer writes its state on the element after each frame:

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/canvas.rs
        self.frames += 1;
        // The state a test reads: on the canvas element itself (the application's attributes; the host sets none of
        // these). Every frame for the count; the rest does not change.
        if let Some(canvas) = web::element::<web_sys::Element>(WEBGPU_CANVAS_ID) {
            let _ = canvas.set_attribute("data-frame-count", &self.frames.to_string());
            if self.frames == 1 {
                // The canvas shows a picture: role img, so that its label is its accessible name (the canvas host
                // gives a decorative canvas its aria-label but no role, and a label on an element without a role is
                // not announced).
                let _ = canvas.set_attribute("role", "img");
                let _ = canvas.set_attribute("data-state", "ready");
                let _ = canvas.set_attribute("data-adapter", &self.adapter);
                let _ = canvas.set_attribute("data-testid", "webgpu-canvas");
            }
            let _ = canvas.set_attribute("data-surface", &format!("{width}x{height}"));
        }
```

The test waits for one of the two outcomes, then checks the one it got:

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/MediaTests.cs
/// <summary>
/// The Canvas and Audio pages: the WebGPU canvas publishes its state on its element (drawn where the browser offers
/// WebGPU, otherwise a message says it is unavailable; which of the two depends on how the browser was started), the
/// 2D canvas is drawn, and the plain-browser-audio tone runs, also started without a click.
/// </summary>
[Collection(GalleryCollection.Name)]
public sealed class MediaTests(GalleryFixture fixture) : ApplicationTests(fixture)
{
    [Fact]
    public async Task The_WebGPU_canvas_is_drawn_or_says_WebGPU_is_unavailable()
    {
        await Page.GotoAsync("/canvas");
        var outcome = Page.Locator("#webgpu-canvas[data-state='ready']").Or(Page.GetByTestId("webgpu-fallback"));

        await Expect(outcome).ToBeVisibleAsync(new() { Timeout = 15000 });

        (await outcome.GetAttributeAsync("data-state")).Should().BeOneOf("ready", "unavailable");
        if (await Page.Locator("#webgpu-canvas[data-state='ready']").CountAsync() == 1)
        {
            await Expect(Page.GetByTestId("webgpu-canvas")).ToHaveAttributeAsync("data-surface", "320x180");
            await Expect(Page.GetByRole(AriaRole.Img, new() { Name = "The gallery picture drawn with WebGPU", Exact = false })).ToBeVisibleAsync();
        }
        else
        {
            await Expect(Page.GetByTestId("webgpu-fallback")).ToContainTextAsync("WebGPU is not available in this browser");
        }
    }

    [Fact]
    public async Task The_2D_canvas_is_drawn_at_its_size()
    {
        await Page.GotoAsync("/canvas");
        var canvas = Page.GetByRole(AriaRole.Img, new() { Name = "The gallery picture drawn on a 2D canvas" });

        await Expect(canvas).ToHaveAttributeAsync("data-state", "ready");

        var box = await canvas.BoundingBoxAsync();
        box.Width.Should().Be(320);
        box.Height.Should().Be(180);
    }
```

**Watch for.**
- Give the canvas wait a longer time limit (15 s here): the GPU device and the
  first frame take time.
- Whether a browser has a WebGPU adapter depends on the machine, the browser and
  how it was started; a shared test that must pass everywhere accepts both
  outcomes. The PlayTest-only tests check each outcome on the browsers where it
  is known (see "Require a WebGPU adapter, or test the fallback").
- Check the PICTURE statistically with `PixelStats` (see "Measure a canvas
  picture with PixelStats"), never pixel by pixel.

**See also.** "Publish a canvas's state as attributes on the canvas element" and
"Give a feature's fallback a test id and a data-state too" in
BLUEPRINTS-PlayTest-MakingPagesTestable.md (the page's side).

### Measure a canvas picture with PixelStats

**Also seen in.** AGENT-README.txt, PIXEL STATISTICS: PixelStats.

**When you want this.** The test must check what was DRAWN - that a picture has
the right colours in the right places - without stored reference images, which
differ between GPUs, drivers, fonts and browsers.

**The shape.** Take a Stable screenshot of the canvas (captured again until two
captures in a row are identical), turn the PNG into `PixelStats.FromPng(bytes)`,
and assert STATISTICS with tolerances: the size, the share of each colour
(`Coverage`), regions (`Region(x, y, w, h)`), halves (`Half(PixelHalf.Left)`).
Measure inside each shape, leaving out its anti-aliased edges.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/ControlGallery.PlayTests/PlayTestOnly/EvidenceTests.cs
/// <summary>
/// PLAYTEST ONLY: what a test can learn from pictures and sound. A Stable screenshot is captured again until two
/// captures in a row are identical; PixelStats measures a capture STATISTICALLY (colours, coverage, regions - never a
/// pixel-exact comparison with a stored picture, since GPUs, drivers and fonts differ between machines). The
/// application tells the test whether the browser has a WebGPU adapter (app.WebGpu) and which audio contexts a page
/// runs (app.Audio, Chrome and Edge).
/// THE PICTURE on both canvases (320x180 CSS pixels): dark blue (#1E3A8A), a red square (#EF4444) at 20,20 of 80x80, a
/// green circle (#22C55E) at 200,90 of radius 50 and a yellow bar (#FACC15) at 20,140 of 280x20.
/// </summary>
[Collection(GalleryCollection.Name)]
public sealed class EvidenceTests(GalleryFixture fixture) : ApplicationTests(fixture)
{
    private static readonly PixelColor Blue = PixelColor.Parse("#1E3A8A");
    private static readonly PixelColor Red = PixelColor.Parse("#EF4444");
    private static readonly PixelColor Green = PixelColor.Parse("#22C55E");
    private static readonly PixelColor Yellow = PixelColor.Parse("#FACC15");

    [PlayTestFact]
    [PlayTestBrowser(Browser.Chrome, Browser.Edge, Browser.Firefox)]
    public async Task The_2D_canvas_shows_the_gallery_picture()
    {
        await Page.GotoAsync("/canvas");
        var canvas = Id("canvas-2d");
        await Expect(canvas).ToHaveAttributeAsync("data-state", "ready");

        var picture = PixelStats.FromPng(await canvas.ScreenshotAsync(new() { Stable = true }));

        ShouldBeTheGalleryPicture(picture, tolerance: 8);
    }
```

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/ControlGallery.PlayTests/PlayTestOnly/EvidenceTests.cs
    private static void ShouldBeTheGalleryPicture(PixelStats picture, int tolerance)
    {
        picture.Width.Should().Be(320);
        picture.Height.Should().Be(180);
        picture.DominantColor(tolerance).Should().NotBeNull(picture.ToString());
        // Most of it is the background; each shape fills the inside of its place (edges are anti-aliased: left out).
        picture.Coverage(Blue, tolerance).Should().BeInRange(0.6, 0.8, picture.ToString());
        picture.Region(24, 24, 72, 72).Coverage(Red, tolerance).Should().BeGreaterThan(0.95);
        picture.Region(180, 70, 40, 40).Coverage(Green, tolerance).Should().BeGreaterThan(0.95);
        picture.Region(24, 143, 272, 14).Coverage(Yellow, tolerance).Should().BeGreaterThan(0.95);
        // The left half holds the square, the right half the circle: different colours dominate besides the blue.
        picture.Half(PixelHalf.Left).Coverage(Red, tolerance).Should().BeGreaterThan(picture.Half(PixelHalf.Right).Coverage(Red, tolerance));
        picture.Half(PixelHalf.Right).Coverage(Green, tolerance).Should().BeGreaterThan(picture.Half(PixelHalf.Left).Coverage(Green, tolerance));
    }
```

**Watch for.**
- THE RULE: measure the bytes a screenshot returned IN THE RUNNING TEST. No
  stored pictures, no baselines. The only exact comparisons are between two
  captures of the same run (`Difference`, `DiffersFrom`).
- A tolerance is the largest allowed difference of any one channel (0-255);
  give GPU output a looser one (16) than the 2D canvas (8).
- `ToString()` of a `PixelStats` describes the capture (size, colours, dominant
  colour, luminance): pass it as the assertion's reason.
- Keep `Stable` and `PixelStats` out of files shared with another test library.
- An endless animation inside the area never settles: capture an area without it,
  or use `Animations = ScreenshotAnimations.Disabled` (Chrome, Edge).

### Require a WebGPU adapter, or test the fallback

**Also seen in.** AGENT-README.txt, WEBGPU.

**When you want this.** A WebGPU page must be tested where WebGPU really works,
and its fallback where it does not.

**The shape.** `app.WebGpu` describes the current case's browser:
`RequireAdapter()` fails the test with the reason when there is no adapter;
`IsAvailable`, the adapter's vendor and description, and `ToString()` describe
it. Chrome and Edge are started with what the platform needs for a real adapter;
Firefox is never given WebGPU, so the page's fallback is what it shows.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/ControlGallery.PlayTests/PlayTestOnly/EvidenceTests.cs
    [PlayTestFact]
    [PlayTestBrowser(Browser.Chrome, Browser.Edge)]
    public async Task The_WebGPU_canvas_draws_the_same_picture_where_the_browser_has_an_adapter()
    {
        var gpu = Fixture.Application.WebGpu;
        gpu.RequireAdapter();
        gpu.IsAvailable.Should().BeTrue(gpu.ToString());
        await Page.GotoAsync("/canvas");
        var canvas = Page.Locator("#webgpu-canvas[data-state='ready']");
        await Expect(canvas).ToBeVisibleAsync(new() { Timeout = 15000 });

        var picture = PixelStats.FromPng(await canvas.ScreenshotAsync(new() { Stable = true }));

        // GPU output: a looser tolerance than the 2D canvas's.
        ShouldBeTheGalleryPicture(picture, tolerance: 16);
    }

    [PlayTestFact]
    [PlayTestBrowser(Browser.Firefox)]
    public async Task Firefox_has_no_WebGPU_here_and_the_page_shows_its_fallback()
    {
        var gpu = Fixture.Application.WebGpu;
        await Page.GotoAsync("/canvas");

        gpu.IsAvailable.Should().BeFalse();
        Action require = () => gpu.RequireAdapter();
        require.Should().Throw<PlayTestNotSupportedException>().WithMessage("Using WebGPU is not supported on Firefox; this test cannot pass on Firefox.");
        await Expect(Id("webgpu-fallback")).ToContainTextAsync("WebGPU is not available in this browser");
    }
```

**Watch for.**
- `app.WebGpu` is found when that browser launches: read it after
  `NewPageAsync` (the base class has opened the page) or await
  `app.GetWebGpuAsync(browser)`.
- To test the fallback on Chrome or Edge, launch an application of its own with
  `new PlayTestOptions { WebGpu = PlayTestWebGpu.Unavailable }`; the option holds
  for the application's whole life.
- A non-secure origin (plain http on a non-loopback host) has no WebGPU; the
  loopback address PlayTest uses is fine.

## Sound

### Test a page that plays sound

**When you want this.** A page plays audio (Web Audio here); the test checks
that it starts, runs and stops - without anyone listening.

**The shape.** The page publishes its audio context's state and whether the
tone plays as text; the test clicks Play and Stop and asserts those. Opened
with `?autostart`, the page starts the tone without a click - PlayTest's browsers
allow sound to start without a user gesture.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/MediaTests.cs
    [Fact]
    public async Task The_tone_runs_when_played_and_stops()
    {
        await Page.GotoAsync("/audio");

        await Page.GetByRole(AriaRole.Button, new() { Name = "Play tone" }).ClickAsync();

        await Expect(Id("audio-state")).ToHaveTextAsync("Audio context: running");
        await Expect(Id("tone-playing")).ToHaveTextAsync("Tone playing: true");

        await Page.GetByRole(AriaRole.Button, new() { Name = "Stop" }).ClickAsync();
        await Expect(Id("tone-playing")).ToHaveTextAsync("Tone playing: false");
        await Expect(Id("audio-status")).ToHaveTextAsync("Tone stopped");
    }

    [Fact]
    public async Task The_tone_starts_without_a_click_when_the_page_is_opened_to_start_it()
    {
        await Page.GotoAsync("/audio?autostart");

        await Expect(Id("audio-state")).ToHaveTextAsync("Audio context: running");
        await Expect(Id("tone-playing")).ToHaveTextAsync("Tone playing: true");
        await Expect(Id("audio-log")).ToContainTextAsync("Autostart requested");
    }
```

The page reads the switch from the address it was opened with:

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/audio.rs
    let autostart = use_hook(|| codebrix_webplatform::browser::opened_query_value("autostart").is_some());
    use_hook({
        let (tone, app) = (tone.clone(), app.clone());
        move || {
            if autostart {
                note(log, "Autostart requested");
                play(&tone, &app, log, state, playing);
            }
        }
    });
```

**Watch for.**
- The browser is MUTED unless the run says `--audible`; a muted browser still
  runs its audio, so the observations are the same.
- Assert existence, state and an advancing clock - never an exact sample rate or
  buffer size (they depend on the sound device). Whether it SOUNDS right is for a
  person listening (`--audible --headed`).
- For the audio context itself, see "Observe a page's audio context"; for the
  page's side, see "Show the state of a browser audio context as text" in
  BLUEPRINTS-PlayTest-MakingPagesTestable.md.

### Observe a page's audio context

**Also seen in.** AGENT-README.txt, SOUND.

**When you want this.** Proof that the page's audio really runs - a running
audio context whose clock advances - not just that the page says so.

**The shape.** `app.Audio.WaitForRunningAsync(page)` waits (10 s by default) for
a running context whose clock advances and returns it (`Type`, `State`,
`IsRunning`, `CurrentTime`, `SampleRate`, ...); `app.Audio.ContextsAsync(page)`
lists every context of the document.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/ControlGallery.PlayTests/PlayTestOnly/EvidenceTests.cs
    [PlayTestFact]
    [PlayTestBrowser(Browser.Chrome, Browser.Edge)]
    public async Task The_tone_runs_an_audio_context_whose_clock_advances()
    {
        // Sound may start without a click under test, and the browser is muted unless the run says --audible.
        await Page.GotoAsync("/audio?autostart");

        var context = await Fixture.Application.Audio.WaitForRunningAsync(Page);

        context.IsRunning.Should().BeTrue(context.ToString());
        context.Type.Should().Be("realtime");
        context.CurrentTime.Should().BeGreaterThan(0);
        await Expect(Id("tone-playing")).ToHaveTextAsync("Tone playing: true");
    }
```

**Watch for.** Chrome and Edge only: on Firefox the calls fail with "Observing
audio contexts is not supported on Firefox; this test cannot pass on Firefox."

## Screenshots and what a failure leaves

### Take screenshots of the page, the whole page, an element or an area

**When you want this.** A picture for a report, a check that a capture has the
expected size, or the bytes to measure with `PixelStats`.

**The shape.** `Page.ScreenshotAsync()` captures the viewport as PNG bytes;
options `FullPage`, `Clip`, `Path` (also writes the file; folders are made),
`Type` (`Png`, `Jpeg`, `Webp`) and `Quality`. `locator.ScreenshotAsync()`
captures one element's box. Captures are at scale 1: one pixel is one CSS
pixel.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/Shared/ScreenshotTests.cs
/// <summary>
/// Screenshots of the page and of one element, checked as pictures of the expected size (never compared pixel by
/// pixel: fonts and rendering differ between machines).
/// </summary>
[Collection(GalleryCollection.Name)]
public sealed class ScreenshotTests(GalleryFixture fixture) : ApplicationTests(fixture)
{
    private static readonly byte[] PngSignature = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };

    /// <summary>The width and height a PNG's header gives.</summary>
    private static (int Width, int Height) PngSize(byte[] png)
    {
        png.Length.Should().BeGreaterThan(24);
        png.AsSpan(0, 8).ToArray().Should().Equal(PngSignature);
        return (BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(16, 4)), BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(20, 4)));
    }

    [Fact]
    public async Task A_page_screenshot_is_a_PNG_of_the_viewport()
    {
        await Page.GotoAsync("/locators");
        await Expect(Id("gallery-picture")).ToBeVisibleAsync();

        var png = await Page.ScreenshotAsync();

        PngSize(png).Should().Be((1920, 1080));
    }

    [Fact]
    public async Task A_full_page_screenshot_is_as_tall_as_the_page()
    {
        await Page.GotoAsync("/actions");
        await Expect(Id("far-button")).ToBeAttachedAsync();

        var png = await Page.ScreenshotAsync(new() { FullPage = true });

        var (width, height) = PngSize(png);
        width.Should().Be(1920);
        height.Should().BeGreaterThan(2400);
    }

    [Fact]
    public async Task An_element_screenshot_is_the_size_of_the_element()
    {
        await Page.GotoAsync("/canvas");
        var canvas = Page.GetByTestId("canvas-2d");
        await Expect(canvas).ToHaveAttributeAsync("data-state", "ready");

        var png = await canvas.ScreenshotAsync();

        PngSize(png).Should().Be((320, 180));
    }

    [Fact]
    public async Task A_clipped_screenshot_is_saved_to_a_file_as_well()
    {
        var folder = Directory.CreateTempSubdirectory("control-gallery-");
        try
        {
            var path = Path.Combine(folder.FullName, "clip.png");
            await Page.GotoAsync("/");
            await Expect(Id("site-name")).ToBeVisibleAsync();

            var png = await Page.ScreenshotAsync(new() { Clip = new Clip { X = 0, Y = 0, Width = 200, Height = 100 }, Path = path });

            PngSize(png).Should().Be((200, 100));
            (await File.ReadAllBytesAsync(path, TestContext.Current.CancellationToken)).Should().Equal(png);
        }
        finally
        {
            folder.Delete(true);
        }
    }

    [Fact]
    public async Task A_screenshot_can_be_a_JPEG()
    {
        await Page.GotoAsync("/");
        await Expect(Id("site-name")).ToBeVisibleAsync();

        var jpeg = await Page.ScreenshotAsync(new() { Type = ScreenshotType.Jpeg, Quality = 80 });

        jpeg[0].Should().Be(0xFF);
        jpeg[1].Should().Be(0xD8);
    }
}
```

**Watch for.**
- The shared tests check SIZES, never pixels: text uses the browser's own font,
  so captures of text differ between machines.
- Element screenshots wait until the element is visible, scroll it into view and
  capture its box (on Chrome and Edge rounded out to whole pixels).
- Captures do not wait for web fonts by themselves; use `Stable = true` (PlayTest
  only) when the picture may still be settling.

### Measure a whole page screenshot statistically

**When you want this.** A smoke check that a page rendered - not blank, the
expected background, real content on it - on every browser.

**The shape.** A Stable page screenshot, measured: size equals the viewport, the
background colour covers most of it (with a tolerance), and it is not one flat
colour.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/ControlGallery.PlayTests/PlayTestOnly/EvidenceTests.cs
    [PlayTestFact]
    [PlayTestBrowser(Browser.Chrome, Browser.Edge, Browser.Firefox)]
    public async Task A_stable_screenshot_of_the_home_page_is_the_settled_viewport()
    {
        await Page.GotoAsync("/");
        await Expect(Id("home-intro")).ToBeVisibleAsync();

        var page = PixelStats.FromPng(await Page.ScreenshotAsync(new() { Stable = true }));

        page.Width.Should().Be(1920);
        page.Height.Should().Be(1080);
        // A white page with text on it: mostly (near) white - Firefox here paints this white as #FEFEFE, which is why
        // colours are compared with a tolerance - but not one flat colour.
        page.Coverage(PixelColor.White, tolerance: 8).Should().BeGreaterThan(0.5, page.ToString());
        page.IsUniform.Should().BeFalse();
        page.DistinctColorCount.Should().BeGreaterThan(16);
    }
```

**Watch for.** Firefox may paint white as `#FEFEFE`: always compare colours with
a tolerance. Never assert text pixels.

### Read the evidence a failing test leaves

**Also seen in.** AGENT-README.txt, EVIDENCE: SCREENSHOTS, FAILURE ARTIFACTS, RECORDING.

**When you want this.** A test failed (on a build machine, say) and you want to
see what the page looked like and what happened just before.

**The shape.** Nothing to write: when a test BODY fails in an xUnit v3 project,
PlayTest writes `page-1.png`, `page-2.png`, ... (each open page of the test) and
`failure.txt` (the test, browser, errors, each page's address, and the recent
actions with their steps and timing, navigation, console, requests and
responses) under `TestResults/PlayTest/<namespace>/<Class>/<method>[/<Browser>]/`
in the test program's output folder. The test's output names the folder. For a
picture of every step of a passing run, record with `--screenshotfolder`.

**Code.**

```text
# From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/MAINTAINER-README.txt
WATCHING A RUN (a desktop session is needed; never in an unattended run):
  CODEBRIX_PLAYTEST_SLOWMO=400 dotnet test --project tests/ControlGallery.PlayTests --headed --filter-class ControlGallery.Tests.FormTests
      the real browser window, every operation slowed down (SlowMo is 250 ms
      when headed unless the variable says otherwise)
  mkdir -p ~/Temp/gallery-shots && dotnet test --project tests/ControlGallery.PlayTests --screenshotfolder ~/Temp/gallery-shots
      a screenshot after every page operation of every test, with
      screenshot-index.json (the folder must exist and be empty)
```

**Watch for.**
- Nothing is written for passed or skipped tests, or for a test that failed
  before its body.
- The recording folder must exist and be EMPTY. It holds
  `screenshot-index.json` and, per test, `screenshot-start.png`,
  `screenshot-1.png`, ... (after every outermost page operation) and
  `screenshot-final.png`.
- There is no trace or video recording in PlayTest; screenshots, `failure.txt`
  and the recording are its evidence.
