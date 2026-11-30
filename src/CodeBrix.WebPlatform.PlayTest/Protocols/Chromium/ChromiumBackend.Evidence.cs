using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Internal;

namespace CodeBrix.WebPlatform.PlayTest.Protocols.Chromium;

/// <summary>
/// Phase 7 on Chrome and Edge: screenshots (Page.captureScreenshot, with the text caret hidden by a protocol-made
/// inspector stylesheet, animations stopped through the Animation domain, the default background made transparent
/// through Emulation), Web Audio observation (the WebAudio domain, enabled in every page's paused set-up) and the
/// WebGPU probe (SystemInfo.getInfo and the catalogue's webGpuInfo in a probe tab).
/// </summary>
internal sealed partial class ChromiumBackend
{
    /// <summary>The one rule of the caret stylesheet: no visible text caret anywhere in the document.</summary>
    internal const string HiddenCaretRule = "*, *::before, *::after { caret-color: transparent !important; }";

    /// <summary>How long a capture waits after stopping animations, so the stopped state is in the rendered frame (a few frames).</summary>
    private static readonly TimeSpan AnimationSettleDelay = TimeSpan.FromMilliseconds(60);

    // The emulation each page has now (its context's, or the page's own after SetViewportSizeAsync / EmulateMediaAsync).
    private readonly ConcurrentDictionary<string, Emulation.EmulationSettings> pageEmulation = new ConcurrentDictionary<string, Emulation.EmulationSettings>(StringComparer.Ordinal);

    private readonly ConcurrentDictionary<string, ChromiumPageAudio> audio = new ConcurrentDictionary<string, ChromiumPageAudio>(StringComparer.Ordinal);

    /// <inheritdoc/>
    public async Task<byte[]> CaptureScreenshotAsync(BackendPage page, ScreenshotRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var session = SessionOf(page);
        string caretSheet = null;
        AnimationPause animations = null;
        bool background = false;
        try
        {
            if (request.HideCaret)
            {
                caretSheet = await HideCaretAsync(session, page, cancellationToken).ConfigureAwait(false);
            }
            if (request.StopAnimations)
            {
                animations = await StopAnimationsAsync(session, cancellationToken).ConfigureAwait(false);
            }
            if (request.OmitBackground)
            {
                background = true;
                await session.SendAsync("Emulation.setDefaultBackgroundColorOverride", new { color = new { r = 0, g = 0, b = 0, a = 0 } }, null, cancellationToken).ConfigureAwait(false);
            }
            var metrics = await session.SendAsync("Page.getLayoutMetrics", null, null, cancellationToken).ConfigureAwait(false);
            var viewport = metrics.GetProperty("cssVisualViewport");
            double pageX = Number(viewport, "pageX"), pageY = Number(viewport, "pageY");
            double viewportWidth = Number(viewport, "clientWidth"), viewportHeight = Number(viewport, "clientHeight");
            var content = metrics.GetProperty("cssContentSize");
            double contentWidth = Number(content, "width"), contentHeight = Number(content, "height");

            ScreenshotRect documentRect;
            bool fitsViewport;
            switch (request.Area)
            {
                case ScreenshotArea.FullPage:
                {
                    var whole = new ScreenshotRect(0, 0, contentWidth, contentHeight);
                    documentRect = request.Clip == null ? whole : request.Clip.TrimTo(contentWidth, contentHeight)
                        ?? throw new PlayTestException("Clipped area is either empty or outside the resulting image");
                    fitsViewport = contentWidth <= viewportWidth && contentHeight <= viewportHeight;
                    break;
                }
                case ScreenshotArea.Element:
                {
                    var box = request.Clip;
                    documentRect = new ScreenshotRect(box.X + pageX, box.Y + pageY, box.Width, box.Height).EnclosingWholePixels();
                    fitsViewport = box.Width <= viewportWidth && box.Height <= viewportHeight;
                    break;
                }
                default:
                {
                    var clip = request.Clip ?? new ScreenshotRect(0, 0, viewportWidth, viewportHeight);
                    documentRect = new ScreenshotRect(pageX + clip.X, pageY + clip.Y, Math.Ceiling(clip.Width - 1e-3), Math.Ceiling(clip.Height - 1e-3));
                    fitsViewport = true;
                    break;
                }
            }

            var parameters = new JsonObject
            {
                ["format"] = request.Format,
                ["clip"] = new JsonObject
                {
                    ["x"] = documentRect.X,
                    ["y"] = documentRect.Y,
                    ["width"] = documentRect.Width,
                    ["height"] = documentRect.Height,
                    ["scale"] = 1,
                },
                ["captureBeyondViewport"] = !fitsViewport,
                ["fromSurface"] = true,
            };
            if (request.Quality != null && request.Format != "png")
            {
                parameters["quality"] = request.Quality.Value;
            }
            // Captures draw a new surface (launch feature CDPScreenshotNewSurface): without it, a page that is not its
            // window's front tab (an opener behind its popup) rendered no frame for a capture - captures took seconds,
            // and after a capture beyond the viewport they waited for ever (Chrome and Edge 158, phase 7).
            var result = await session.SendAsync("Page.captureScreenshot", parameters, null, cancellationToken).ConfigureAwait(false);
            if (!fitsViewport && (pageEmulation.TryGetValue(page.Id, out var settings) || contextEmulation.TryGetValue(page.Context.Id, out settings)) && settings.HasTouch)
            {
                // A capture beyond the viewport switches touch emulation off in Chromium (the familiar workaround).
                await session.SendAsync("Emulation.setTouchEmulationEnabled", new { enabled = true, maxTouchPoints = 1 }, null, cancellationToken).ConfigureAwait(false);
            }
            return Convert.FromBase64String(result.GetProperty("data").GetString() ?? "");
        }
        finally
        {
            // Put back what the capture changed, whatever happened (never with the caller's token: it may be cancelled).
            if (!session.IsDetached && !client.Connection.IsClosed)
            {
                if (background)
                {
                    await Quietly(session.SendAsync("Emulation.setDefaultBackgroundColorOverride", new JsonObject(), null, CancellationToken.None)).ConfigureAwait(false);
                }
                if (animations != null)
                {
                    await ResumeAnimationsAsync(session, animations).ConfigureAwait(false);
                }
                if (caretSheet != null)
                {
                    await Quietly(session.SendAsync("CSS.setStyleSheetText", new { styleSheetId = caretSheet, text = "" }, null, CancellationToken.None)).ConfigureAwait(false);
                }
            }
        }
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<BackendAudioContext>> GetAudioContextsAsync(BackendPage page, CancellationToken cancellationToken)
    {
        var session = SessionOf(page);
        if (!audio.TryGetValue(page.Id, out var tracked))
        {
            return Array.Empty<BackendAudioContext>();
        }
        var result = new List<BackendAudioContext>();
        foreach (var context in tracked.Snapshot())
        {
            double? currentTime = null, renderCapacity = null;
            if (context.Type == "realtime" && context.State != "closed")
            {
                try
                {
                    var data = await session.SendAsync("WebAudio.getRealtimeData", new { contextId = context.Id }, null, cancellationToken).ConfigureAwait(false);
                    var realtime = data.GetProperty("realtimeData");
                    currentTime = Number(realtime, "currentTime");
                    renderCapacity = Number(realtime, "renderCapacity");
                }
                catch (ProtocolErrorException)
                {
                    // The context went away between the event and the read: reported without a clock.
                }
            }
            result.Add(new BackendAudioContext
            {
                Id = context.Id,
                Type = context.Type,
                State = context.State,
                SampleRate = context.SampleRate,
                CallbackBufferSize = context.CallbackBufferSize,
                MaxOutputChannelCount = context.MaxOutputChannelCount,
                CurrentTime = currentTime,
                RenderCapacity = renderCapacity,
            });
        }
        return result;
    }

    /// <inheritdoc/>
    public async Task<BackendWebGpuStatus> ProbeWebGpuAsync(string origin, CancellationToken cancellationToken)
    {
        // The browser's own view first (browser level, no page): the feature status and the GPU's strings.
        string featureStatus = null, gpu = null;
        try
        {
            var info = await BrowserLevel().SendAsync("SystemInfo.getInfo", null, null, cancellationToken).ConfigureAwait(false);
            var gpuInfo = info.GetProperty("gpu");
            if (gpuInfo.TryGetProperty("featureStatus", out var status) && status.TryGetProperty("webgpu", out var webgpu))
            {
                featureStatus = webgpu.GetString();
            }
            if (gpuInfo.TryGetProperty("devices", out var devices) && devices.ValueKind == JsonValueKind.Array && devices.GetArrayLength() > 0)
            {
                var device = devices[0];
                gpu = string.Join(", ", new[] { Text(device, "vendorString"), Text(device, "deviceString"), Text(device, "driverVendor"), Text(device, "driverVersion") }
                    .Where(t => !string.IsNullOrWhiteSpace(t)));
                if (gpu.Length == 0)
                {
                    gpu = null;
                }
            }
        }
        catch (ProtocolErrorException)
        {
            // An older browser without the SystemInfo domain: the page's answer below still decides.
        }

        // Then what a page of the application's origin is given, in a probe tab of a context of its own.
        var answer = await WithProbePageAsync(origin, page => CallCatalogueAsync(page, CatalogueFunction.WebGpuInfo, null, Array.Empty<JsonNode>(), cancellationToken), cancellationToken).ConfigureAwait(false);
        return WebGpuStatus(answer.Value, answer.Error, featureStatus, gpu);
    }

    /// <summary>Reads the catalogue's webGpuInfo answer (a plain JSON value) into a status.</summary>
    /// <param name="value">The answer: null, "no-adapter" or [vendor, architecture, device, description].</param>
    /// <param name="error">Why the probe failed, or null.</param>
    /// <param name="featureStatus">The browser's own feature status, or null.</param>
    /// <param name="gpu">The browser's GPU description, or null.</param>
    /// <returns>The status.</returns>
    internal static BackendWebGpuStatus WebGpuStatus(JsonElement value, string error, string featureStatus, string gpu)
    {
        if (error != null)
        {
            return new BackendWebGpuStatus { FeatureStatus = featureStatus, GpuDescription = gpu, ProbeError = error };
        }
        if (value.ValueKind == JsonValueKind.Array)
        {
            var parts = value.EnumerateArray().Select(v => v.ValueKind == JsonValueKind.String ? v.GetString() : null).ToArray();
            string At(int i) => i < parts.Length && !string.IsNullOrEmpty(parts[i]) ? parts[i] : null;
            return new BackendWebGpuStatus
            {
                FeatureStatus = featureStatus, GpuDescription = gpu, ApiPresent = true, AdapterFound = true,
                Vendor = At(0), Architecture = At(1), Device = At(2), Description = At(3),
            };
        }
        bool present = value.ValueKind == JsonValueKind.String;
        return new BackendWebGpuStatus { FeatureStatus = featureStatus, GpuDescription = gpu, ApiPresent = present, AdapterFound = false };
    }

    /// <summary>Runs a call in a probe tab (a context of its own showing an empty document of the origin), then closes it.</summary>
    private async Task<(JsonElement Value, string Error)> WithProbePageAsync(string origin, Func<BackendPage, Task<JsonElement>> call, CancellationToken cancellationToken)
    {
        var context = await CreateContextAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var page = await CreatePageAsync(context, cancellationToken).ConfigureAwait(false);
            await ShowBlankDocumentOfOriginAsync(page, origin, cancellationToken).ConfigureAwait(false);
            return (await call(page).ConfigureAwait(false), null);
        }
        catch (PlayTestException ex)
        {
            return (default, ex.Message);
        }
        finally
        {
            await Quietly(CloseContextAsync(context, CancellationToken.None)).ConfigureAwait(false);
        }
    }

    /// <summary>The caret stylesheet: an inspector stylesheet (made through the protocol, invisible to the page's
    /// document.styleSheets and DOM, and not subject to its Content-Security-Policy) holding one rule.</summary>
    private async Task<string> HideCaretAsync(ChromiumSession session, BackendPage page, CancellationToken cancellationToken)
    {
        await cssEnabled.GetOrAdd(session.SessionId, _ => EnableCssAsync(session)).ConfigureAwait(false);
        // Without "force", the browser hands back the same inspector stylesheet of the document every time.
        var sheet = await session.SendAsync("CSS.createStyleSheet", new { frameId = page.MainFrameId }, null, cancellationToken).ConfigureAwait(false);
        var id = sheet.GetProperty("styleSheetId").GetString();
        await session.SendAsync("CSS.setStyleSheetText", new { styleSheetId = id, text = HiddenCaretRule }, null, cancellationToken).ConfigureAwait(false);
        return id;
    }

    /// <summary>
    /// Stops the page's animations for a capture: the document's animation timeline is frozen (playback rate 0, so
    /// nothing moves, also an animation that starts meanwhile), finite animations are moved to their end and infinite
    /// ones to their start. (Pausing single animations was tried first: Chromium kept drawing the infinite one where its
    /// compositor had it, so the picture changed between captures; the frozen timeline holds.)
    /// </summary>
    private async Task<AnimationPause> StopAnimationsAsync(ChromiumSession session, CancellationToken cancellationToken)
    {
        var seen = new ConcurrentDictionary<string, JsonElement>(StringComparer.Ordinal);
        void Note(ProtocolEvent e)
        {
            if (e.Params.TryGetProperty("animation", out var animation) && Text(animation, "id") is string id)
            {
                seen[id] = animation.Clone();
            }
        }
        var pause = new AnimationPause();
        double rate;
        using (session.Subscribe("Animation.animationStarted", Note))
        using (session.Subscribe("Animation.animationUpdated", Note))
        {
            // Enabling reports the animations that run now; a round trip and a flush make sure every report is in.
            await session.SendAsync("Animation.enable", null, null, cancellationToken).ConfigureAwait(false);
            pause.Enabled = true;
            var current = await session.SendAsync("Animation.getPlaybackRate", null, null, cancellationToken).ConfigureAwait(false);
            rate = Number(current, "playbackRate");
            await client.Connection.FlushEventsAsync(cancellationToken).ConfigureAwait(false);
        }
        var running = seen.Values.Where(a => Text(a, "playState") is "running" or "pending" && a.TryGetProperty("source", out _)).ToList();
        if (running.Count == 0)
        {
            return pause;
        }
        await session.SendAsync("Animation.setPlaybackRate", new { playbackRate = 0 }, null, cancellationToken).ConfigureAwait(false);
        pause.RestoreRate = rate > 0 ? rate : 1;
        foreach (var animation in running)
        {
            var source = animation.GetProperty("source");
            bool finite = source.TryGetProperty("iterations", out var iterations) && iterations.ValueKind == JsonValueKind.Number
                          && !double.IsInfinity(iterations.GetDouble());
            double time = finite ? Number(source, "delay") + Number(source, "duration") * iterations.GetDouble() + Number(source, "endDelay") : 0;
            await session.SendAsync("Animation.seekAnimations", new { animations = new[] { Text(animation, "id") }, currentTime = time }, null, cancellationToken).ConfigureAwait(false);
        }
        // The new animation times reach the picture with the next rendered frames (the protocol has no frame clock).
        await Task.Delay(AnimationSettleDelay, cancellationToken).ConfigureAwait(false);
        return pause;
    }

    private async Task ResumeAnimationsAsync(ChromiumSession session, AnimationPause pause)
    {
        if (pause.RestoreRate != null)
        {
            await Quietly(session.SendAsync("Animation.setPlaybackRate", new { playbackRate = pause.RestoreRate.Value }, null, CancellationToken.None)).ConfigureAwait(false);
        }
        if (pause.Enabled)
        {
            await Quietly(session.SendAsync("Animation.disable", null, null, CancellationToken.None)).ConfigureAwait(false);
        }
    }

    /// <summary>The audio events of a page session; the contexts are kept per main-frame document.</summary>
    private List<ProtocolSubscription> SubscribeAudio(ChromiumSession session, string targetId)
    {
        var tracked = audio.GetOrAdd(targetId, _ => new ChromiumPageAudio());
        return new List<ProtocolSubscription>
        {
            session.Subscribe("WebAudio.contextCreated", e => tracked.Update(e.Params)),
            session.Subscribe("WebAudio.contextChanged", e => tracked.Update(e.Params)),
            session.Subscribe("WebAudio.contextWillBeDestroyed", e => tracked.Remove(Text(e.Params, "contextId"))),
            // contextWillBeDestroyed does not come when a document goes (phase 1): a new main-frame document starts empty.
            session.Subscribe("Page.frameNavigated", e =>
            {
                if (e.Params.TryGetProperty("frame", out var frame) && !frame.TryGetProperty("parentId", out _) && Text(frame, "id") == targetId)
                {
                    tracked.Clear();
                }
            }),
        };
    }

    private static double Number(JsonElement element, string name)
        => element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number ? value.GetDouble() : 0;

    private static async Task Quietly(Task task)
    {
        try
        {
            await task.ConfigureAwait(false);
        }
        catch (PlayTestException)
        {
            // Putting something back on a page that is going away: nothing to put back.
        }
        catch (OperationCanceledException)
        {
            // Likewise.
        }
    }

    /// <summary>What a capture stopped, to put back afterwards.</summary>
    private sealed class AnimationPause
    {
        public bool Enabled { get; set; }

        public double? RestoreRate { get; set; }
    }

    /// <summary>The audio contexts of one page's current document, from the WebAudio events.</summary>
    private sealed class ChromiumPageAudio
    {
        private readonly object gate = new object();
        private readonly List<BackendAudioContext> contexts = new List<BackendAudioContext>();

        public void Update(JsonElement parameters)
        {
            if (!parameters.TryGetProperty("context", out var context))
            {
                return;
            }
            var entry = new BackendAudioContext
            {
                Id = Text(context, "contextId"),
                Type = Text(context, "contextType"),
                State = Text(context, "contextState"),
                SampleRate = Number(context, "sampleRate"),
                CallbackBufferSize = Number(context, "callbackBufferSize"),
                MaxOutputChannelCount = Number(context, "maxOutputChannelCount"),
            };
            lock (gate)
            {
                int at = contexts.FindIndex(c => c.Id == entry.Id);
                if (at >= 0)
                {
                    contexts[at] = entry;
                }
                else
                {
                    contexts.Add(entry);
                }
            }
        }

        public void Remove(string id)
        {
            lock (gate)
            {
                contexts.RemoveAll(c => c.Id == id);
            }
        }

        public void Clear()
        {
            lock (gate)
            {
                contexts.Clear();
            }
        }

        public IReadOnlyList<BackendAudioContext> Snapshot()
        {
            lock (gate)
            {
                return contexts.ToArray();
            }
        }
    }
}
