using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Internal;
using CodeBrix.WebPlatform.PlayTest.Protocols.Chromium;

namespace CodeBrix.WebPlatform.PlayTest.Protocols.BiDi;

/// <summary>
/// Phase 7 on Firefox: screenshots (browsingContext.captureScreenshot; its captures never show the text caret, so
/// hiding it needs nothing), no audio observation (no protocol route: <see cref="Capability.AudioObservation"/>), and
/// the WebGPU probe (the catalogue's webGpuInfo in a probe tab; Firefox here has no WebGPU, and PlayTest never turns it
/// on).
/// </summary>
internal sealed partial class BiDiBackend
{
    /// <inheritdoc/>
    public async Task<byte[]> CaptureScreenshotAsync(BackendPage page, ScreenshotRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        EnsureOpen(page);
        // The engine asks for these only where the capability table allows them; Firefox has neither.
        if (request.OmitBackground)
        {
            Capabilities.Require(Capability.ScreenshotWithoutBackground);
        }
        if (request.StopAnimations)
        {
            Capabilities.Require(Capability.ScreenshotAnimationsStopped);
        }
        var format = new JsonObject { ["type"] = "image/" + request.Format };
        if (request.Quality != null && request.Format != "png")
        {
            format["quality"] = request.Quality.Value / 100.0;
        }
        var parameters = new JsonObject { ["context"] = page.Id, ["format"] = format };
        switch (request.Area)
        {
            case ScreenshotArea.Element:
                // The element's own box; "document" so an element taller than the viewport is captured whole.
                parameters["origin"] = "document";
                parameters["clip"] = new JsonObject { ["type"] = "element", ["element"] = new JsonObject { ["sharedId"] = request.Element.Key } };
                break;
            case ScreenshotArea.FullPage:
                parameters["origin"] = "document";
                if (request.Clip != null)
                {
                    parameters["clip"] = Box(request.Clip);
                }
                break;
            default:
                parameters["origin"] = "viewport";
                if (request.Clip != null)
                {
                    parameters["clip"] = Box(request.Clip);
                }
                break;
        }
        var result = await Connected().SendAsync("browsingContext.captureScreenshot", parameters, null, cancellationToken).ConfigureAwait(false);
        return Convert.FromBase64String(result.GetProperty("data").GetString() ?? "");
    }

    /// <inheritdoc/>
    public Task<IReadOnlyList<BackendAudioContext>> GetAudioContextsAsync(BackendPage page, CancellationToken cancellationToken)
    {
        // Proved in phase 1: WebDriver BiDi has no route to a page's audio contexts.
        Capabilities.Require(Capability.AudioObservation);
        return Task.FromResult<IReadOnlyList<BackendAudioContext>>(Array.Empty<BackendAudioContext>());
    }

    /// <inheritdoc/>
    public async Task<BackendWebGpuStatus> ProbeWebGpuAsync(string origin, CancellationToken cancellationToken)
    {
        // No browser-level WebGPU status in WebDriver BiDi: only what a page of the origin is given.
        var context = await CreateContextAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var page = await CreatePageAsync(context, cancellationToken).ConfigureAwait(false);
            await ShowBlankDocumentOfOriginAsync(page, origin, cancellationToken).ConfigureAwait(false);
            var answer = await CallCatalogueAsync(page, CatalogueFunction.WebGpuInfo, null, Array.Empty<JsonNode>(), cancellationToken).ConfigureAwait(false);
            var plain = RemoteValues.ToPlainJson(answer);
            using var document = JsonDocument.Parse(plain?.ToJsonString() ?? "null");
            return ChromiumBackend.WebGpuStatus(document.RootElement.Clone(), null, null, null);
        }
        catch (PlayTestException ex)
        {
            return new BackendWebGpuStatus { ProbeError = ex.Message };
        }
        finally
        {
            try
            {
                await CloseContextAsync(context, CancellationToken.None).ConfigureAwait(false);
            }
            catch (PlayTestException)
            {
                // The browser is going away: nothing left to close.
            }
        }
    }

    private static JsonObject Box(ScreenshotRect rect) => new JsonObject
    {
        ["type"] = "box",
        ["x"] = rect.X,
        ["y"] = rect.Y,
        ["width"] = rect.Width,
        ["height"] = rect.Height,
    };
}
