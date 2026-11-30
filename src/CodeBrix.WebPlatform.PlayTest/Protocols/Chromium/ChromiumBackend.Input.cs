using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;

namespace CodeBrix.WebPlatform.PlayTest.Protocols.Chromium;

// The drag rules follow packages/playwright-core/src/server/chromium/crDragDrop.ts of microsoft/playwright at v1.65.1;
// the key event fields follow crInput.ts there.
/// <summary>
/// The input half of the Chromium back end (phase 4): mouse, wheel, keys, inserted text and touch through the
/// Input domain, the browser's own input pipeline. An HTML5 drag started by a pointer move with the left button
/// held is taken over by the protocol's drag interception (<c>Input.setInterceptDrags</c>, <c>dragIntercepted</c>,
/// <c>dispatchDragEvent</c>), the rule the familiar library's Chromium drag manager follows, without its page
/// script: the drag is recognised by the interception event alone.
/// </summary>
internal sealed partial class ChromiumBackend
{
    private readonly ConcurrentDictionary<string, DragState> drags = new ConcurrentDictionary<string, DragState>(StringComparer.Ordinal);

    /// <inheritdoc/>
    public async Task DispatchMouseAsync(BackendPage page, MouseInput input, CancellationToken cancellationToken)
    {
        var session = SessionOf(page);
        var drag = drags.GetOrAdd(page.Id, _ => new DragState());
        switch (input.Type)
        {
            case "move":
                if (drag.Data != null)
                {
                    await DragEventAsync(session, "dragOver", input, drag.Data.Value, cancellationToken).ConfigureAwait(false);
                    return;
                }
                if ((input.Buttons & 1) == 0)
                {
                    await MouseEventAsync(session, "mouseMoved", input, cancellationToken).ConfigureAwait(false);
                    return;
                }
                await MoveWithLeftButtonAsync(session, drag, input, cancellationToken).ConfigureAwait(false);
                return;
            case "down":
                if (drag.Data != null)
                {
                    return;
                }
                await MouseEventAsync(session, "mousePressed", input, cancellationToken).ConfigureAwait(false);
                return;
            case "up":
                if (drag.Data != null)
                {
                    var data = drag.Data.Value;
                    drag.Data = null;
                    await DragEventAsync(session, "drop", input, data, cancellationToken).ConfigureAwait(false);
                    return;
                }
                await MouseEventAsync(session, "mouseReleased", input, cancellationToken).ConfigureAwait(false);
                return;
            default:
                throw new ArgumentException("Unknown mouse event type " + input.Type + ".", nameof(input));
        }
    }

    /// <inheritdoc/>
    public async Task DispatchClicksAsync(BackendPage page, MouseInput down, int clickCount, CancellationToken cancellationToken)
    {
        int mask = ButtonMask(down.Button);
        for (int count = 1; count <= clickCount; count++)
        {
            await DispatchMouseAsync(page, new MouseInput { Type = "down", X = down.X, Y = down.Y, Button = down.Button, Buttons = down.Buttons | mask, ClickCount = count, Modifiers = down.Modifiers }, cancellationToken).ConfigureAwait(false);
            await DispatchMouseAsync(page, new MouseInput { Type = "up", X = down.X, Y = down.Y, Button = down.Button, Buttons = down.Buttons & ~mask, ClickCount = count, Modifiers = down.Modifiers }, cancellationToken).ConfigureAwait(false);
        }
    }

    private static int ButtonMask(string button) => button switch
    {
        "left" => 1,
        "right" => 2,
        "middle" => 4,
        _ => 0,
    };

    /// <inheritdoc/>
    public Task DispatchWheelAsync(BackendPage page, double x, double y, double deltaX, double deltaY, int modifiers, CancellationToken cancellationToken)
        => SessionOf(page).SendAsync("Input.dispatchMouseEvent", new { type = "mouseWheel", x, y, deltaX, deltaY, modifiers }, null, cancellationToken);

    /// <inheritdoc/>
    public async Task DispatchKeyAsync(BackendPage page, KeyInput input, CancellationToken cancellationToken)
    {
        var session = SessionOf(page);
        if (input.Down)
        {
            if (input.Code == "Escape" && drags.TryGetValue(page.Id, out var drag) && drag.Data != null)
            {
                // Escape cancels an HTML5 drag in progress, as it does for a person.
                drag.Data = null;
                await session.SendAsync("Input.dispatchDragEvent", new JsonObject
                {
                    ["type"] = "dragCancel",
                    ["x"] = 0,
                    ["y"] = 0,
                    ["data"] = new JsonObject { ["items"] = new JsonArray(), ["dragOperationsMask"] = 0xFFFF },
                }, null, cancellationToken).ConfigureAwait(false);
                return;
            }
            var commands = new JsonArray();
            foreach (var command in input.Commands)
            {
                commands.Add(command);
            }
            await session.SendAsync("Input.dispatchKeyEvent", new JsonObject
            {
                ["type"] = input.Text.Length > 0 ? "keyDown" : "rawKeyDown",
                ["modifiers"] = input.Modifiers,
                ["windowsVirtualKeyCode"] = input.KeyCode,
                ["code"] = input.Code,
                ["commands"] = commands,
                ["key"] = input.Key,
                ["text"] = input.Text,
                ["unmodifiedText"] = input.Text,
                ["autoRepeat"] = input.AutoRepeat,
                ["location"] = input.Location,
                ["isKeypad"] = input.Location == 3,
            }, null, cancellationToken).ConfigureAwait(false);
            return;
        }
        await session.SendAsync("Input.dispatchKeyEvent", new JsonObject
        {
            ["type"] = "keyUp",
            ["modifiers"] = input.Modifiers,
            ["key"] = input.Key,
            ["windowsVirtualKeyCode"] = input.KeyCode,
            ["code"] = input.Code,
            ["location"] = input.Location,
        }, null, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public Task InsertTextAsync(BackendPage page, string text, CancellationToken cancellationToken)
        => SessionOf(page).SendAsync("Input.insertText", new { text }, null, cancellationToken);

    /// <inheritdoc/>
    public async Task TapAsync(BackendPage page, double x, double y, int modifiers, CancellationToken cancellationToken)
    {
        var session = SessionOf(page);
        await session.SendAsync("Input.dispatchTouchEvent", new { type = "touchStart", modifiers, touchPoints = new[] { new { x, y } } }, null, cancellationToken).ConfigureAwait(false);
        await session.SendAsync("Input.dispatchTouchEvent", new { type = "touchEnd", modifiers, touchPoints = Array.Empty<object>() }, null, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task ReleaseInputAsync(BackendPage page, IReadOnlyList<KeyInput> heldKeys, IReadOnlyList<MouseInput> heldButtons, CancellationToken cancellationToken)
    {
        drags.TryRemove(page.Id, out _);
        if (page.IsClosed)
        {
            return;
        }
        foreach (var key in heldKeys)
        {
            await DispatchKeyAsync(page, key, cancellationToken).ConfigureAwait(false);
        }
        foreach (var button in heldButtons)
        {
            await MouseEventAsync(SessionOf(page), "mouseReleased", button, cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task MoveWithLeftButtonAsync(ChromiumSession session, DragState drag, MouseInput input, CancellationToken cancellationToken)
    {
        // The move may start an HTML5 drag: with interception on, the browser hands the drag to us instead of
        // running it natively, and says so with Input.dragIntercepted.
        JsonElement? intercepted = null;
        using var subscription = session.Subscribe("Input.dragIntercepted", e =>
        {
            if (e.Params.TryGetProperty("data", out var data))
            {
                intercepted = data.Clone();
            }
        });
        await session.SendAsync("Input.setInterceptDrags", new { enabled = true }, null, cancellationToken).ConfigureAwait(false);
        try
        {
            await MouseEventAsync(session, "mouseMoved", input, cancellationToken).ConfigureAwait(false);
            await client.Connection.FlushEventsAsync(cancellationToken).ConfigureAwait(false);
            if (intercepted == null)
            {
                // A drag start reaches the browser with the move; one more round trip lets its event arrive.
                await session.SendAsync("Page.getLayoutMetrics", null, null, cancellationToken).ConfigureAwait(false);
                await client.Connection.FlushEventsAsync(cancellationToken).ConfigureAwait(false);
            }
        }
        finally
        {
            if (!session.IsDetached && !client.Connection.IsClosed)
            {
                await session.SendAsync("Input.setInterceptDrags", new { enabled = false }, null, CancellationToken.None).ConfigureAwait(false);
            }
        }
        if (intercepted != null)
        {
            drag.Data = intercepted;
            await DragEventAsync(session, "dragEnter", input, intercepted.Value, cancellationToken).ConfigureAwait(false);
        }
    }

    private static Task MouseEventAsync(ChromiumSession session, string type, MouseInput input, CancellationToken cancellationToken)
        => session.SendAsync("Input.dispatchMouseEvent", new
        {
            type,
            x = input.X,
            y = input.Y,
            button = input.Button,
            buttons = input.Buttons,
            clickCount = type == "mouseMoved" ? 0 : Math.Max(1, input.ClickCount),
            modifiers = input.Modifiers,
        }, null, cancellationToken);

    private static Task DragEventAsync(ChromiumSession session, string type, MouseInput input, JsonElement data, CancellationToken cancellationToken)
        => session.SendAsync("Input.dispatchDragEvent", new JsonObject
        {
            ["type"] = type,
            ["x"] = input.X,
            ["y"] = input.Y,
            ["data"] = JsonNode.Parse(data.GetRawText()),
            ["modifiers"] = input.Modifiers,
        }, null, cancellationToken);

    private sealed class DragState
    {
        public JsonElement? Data { get; set; }
    }
}
