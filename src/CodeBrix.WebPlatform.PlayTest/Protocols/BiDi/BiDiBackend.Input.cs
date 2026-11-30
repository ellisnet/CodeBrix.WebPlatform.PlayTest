using System;
using System.Collections.Generic;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Internal;

namespace CodeBrix.WebPlatform.PlayTest.Protocols.BiDi;

/// <summary>
/// The input half of the BiDi back end (phase 4): <c>input.performActions</c> with one mouse, one touch, one wheel
/// and one key source per page (the protocol keeps their state between calls, so held keys and buttons stay held),
/// viewport coordinates throughout, and <c>input.releaseActions</c> at the end. Inserting text without key events
/// has no command: the catalogue's <c>insertText</c> does it.
/// </summary>
internal sealed partial class BiDiBackend
{
    private const string MouseSource = "playtest-mouse";
    private const string TouchSource = "playtest-touch";
    private const string WheelSource = "playtest-wheel";
    private const string KeySource = "playtest-keyboard";

    /// <inheritdoc/>
    public Task DispatchMouseAsync(BackendPage page, MouseInput input, CancellationToken cancellationToken)
    {
        JsonObject action = input.Type switch
        {
            "move" => new JsonObject { ["type"] = "pointerMove", ["x"] = input.X, ["y"] = input.Y, ["duration"] = 0 },
            "down" => new JsonObject { ["type"] = "pointerDown", ["button"] = ButtonNumber(input.Button) },
            "up" => new JsonObject { ["type"] = "pointerUp", ["button"] = ButtonNumber(input.Button) },
            _ => throw new ArgumentException("Unknown mouse event type " + input.Type + ".", nameof(input)),
        };
        return PerformAsync(page, new JsonObject
        {
            ["type"] = "pointer",
            ["id"] = MouseSource,
            ["parameters"] = new JsonObject { ["pointerType"] = "mouse" },
            ["actions"] = new JsonArray { action },
        }, cancellationToken);
    }

    /// <inheritdoc/>
    public Task DispatchClicksAsync(BackendPage page, MouseInput down, int clickCount, CancellationToken cancellationToken)
    {
        // One action sequence: Firefox counts quick clicks (detail 2, dblclick) only within it.
        var actions = new JsonArray { new JsonObject { ["type"] = "pointerMove", ["x"] = down.X, ["y"] = down.Y, ["duration"] = 0 } };
        for (int count = 1; count <= clickCount; count++)
        {
            actions.Add(new JsonObject { ["type"] = "pointerDown", ["button"] = ButtonNumber(down.Button) });
            actions.Add(new JsonObject { ["type"] = "pointerUp", ["button"] = ButtonNumber(down.Button) });
        }
        return PerformAsync(page, new JsonObject
        {
            ["type"] = "pointer",
            ["id"] = MouseSource,
            ["parameters"] = new JsonObject { ["pointerType"] = "mouse" },
            ["actions"] = actions,
        }, cancellationToken);
    }

    /// <inheritdoc/>
    public Task DispatchWheelAsync(BackendPage page, double x, double y, double deltaX, double deltaY, int modifiers, CancellationToken cancellationToken)
        => PerformAsync(page, new JsonObject
        {
            ["type"] = "wheel",
            ["id"] = WheelSource,
            ["actions"] = new JsonArray
            {
                // The wheel source takes whole numbers only.
                new JsonObject { ["type"] = "scroll", ["x"] = (int)Math.Floor(x), ["y"] = (int)Math.Floor(y), ["deltaX"] = (int)Math.Round(deltaX), ["deltaY"] = (int)Math.Round(deltaY) },
            },
        }, cancellationToken);

    /// <inheritdoc/>
    public Task DispatchKeyAsync(BackendPage page, KeyInput input, CancellationToken cancellationToken)
        => PerformAsync(page, new JsonObject
        {
            ["type"] = "key",
            ["id"] = KeySource,
            ["actions"] = new JsonArray { new JsonObject { ["type"] = input.Down ? "keyDown" : "keyUp", ["value"] = BiDiKeys.Value(input.KeyName) } },
        }, cancellationToken);

    /// <inheritdoc/>
    public Task InsertTextAsync(BackendPage page, string text, CancellationToken cancellationToken)
        => CallCatalogueAsync(page, CatalogueFunction.InsertText, null, new JsonNode[] { JsonValue.Create(text) }, cancellationToken);

    /// <inheritdoc/>
    public Task TapAsync(BackendPage page, double x, double y, int modifiers, CancellationToken cancellationToken)
        => PerformAsync(page, new JsonObject
        {
            ["type"] = "pointer",
            ["id"] = TouchSource,
            ["parameters"] = new JsonObject { ["pointerType"] = "touch" },
            ["actions"] = new JsonArray
            {
                new JsonObject { ["type"] = "pointerMove", ["x"] = x, ["y"] = y, ["duration"] = 0 },
                new JsonObject { ["type"] = "pointerDown", ["button"] = 0 },
                new JsonObject { ["type"] = "pointerUp", ["button"] = 0 },
            },
        }, cancellationToken);

    /// <inheritdoc/>
    public async Task ReleaseInputAsync(BackendPage page, IReadOnlyList<KeyInput> heldKeys, IReadOnlyList<MouseInput> heldButtons, CancellationToken cancellationToken)
    {
        if (page.IsClosed)
        {
            return;
        }
        // The protocol releases everything its sources hold, in reverse order, with the key and button up events.
        await Connected().SendAsync("input.releaseActions", new { context = page.Id }, null, cancellationToken).ConfigureAwait(false);
    }

    private async Task PerformAsync(BackendPage page, JsonObject source, CancellationToken cancellationToken)
    {
        EnsureOpen(page);
        try
        {
            await Connected().SendAsync("input.performActions", new JsonObject
            {
                ["context"] = page.Id,
                ["actions"] = new JsonArray { source },
            }, System.Threading.Timeout.InfiniteTimeSpan, cancellationToken).ConfigureAwait(false);
        }
        catch (ProtocolErrorException ex) when (string.Equals(ex.Code, "move target out of bounds", StringComparison.Ordinal))
        {
            throw new PlayTestException("The point is outside the page's viewport (" + ex.ProtocolMessage + ").", ex);
        }
    }

    private static int ButtonNumber(string button) => button switch
    {
        "middle" => 1,
        "right" => 2,
        _ => 0,
    };
}
