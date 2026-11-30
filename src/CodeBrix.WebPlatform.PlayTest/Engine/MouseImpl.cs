using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Protocols;

namespace CodeBrix.WebPlatform.PlayTest.Engine;

// The rules follow packages/playwright-core/src/server/input.ts of microsoft/playwright at v1.65.1.
/// <summary>
/// <see cref="IMouse"/> of one page: real pointer events at viewport coordinates (raw coordinates never scroll the
/// page), moves in steps along a straight line, the buttons held tracked and released when the context closes.
/// </summary>
internal sealed class MouseImpl : IMouse
{
    private readonly object gate = new object();
    private readonly HashSet<string> buttons = new HashSet<string>(StringComparer.Ordinal);
    private double x;
    private double y;
    private string lastButton = "none";

    /// <summary>Creates the mouse of a page.</summary>
    /// <param name="page">The page.</param>
    /// <param name="keyboard">The page's keyboard (its held modifiers go with every event).</param>
    public MouseImpl(PageImpl page, KeyboardImpl keyboard)
    {
        Page = page;
        Keyboard = keyboard;
    }

    /// <summary>The page.</summary>
    internal PageImpl Page { get; }

    /// <summary>The keyboard.</summary>
    internal KeyboardImpl Keyboard { get; }

    /// <inheritdoc/>
    public Task MoveAsync(float x, float y, MouseMoveOptions options = default)
        => Page.RunAsync("mouse.move", Point(x, y), _ => MoveCoreAsync(x, y, options?.Steps ?? 1, CancellationToken.None));

    /// <inheritdoc/>
    public Task DownAsync(MouseDownOptions options = default)
        => Page.RunAsync("mouse.down", Name(options?.Button), _ => DownCoreAsync(Name(options?.Button), options?.ClickCount ?? 1, CancellationToken.None));

    /// <inheritdoc/>
    public Task UpAsync(MouseUpOptions options = default)
        => Page.RunAsync("mouse.up", Name(options?.Button), _ => UpCoreAsync(Name(options?.Button), options?.ClickCount ?? 1, CancellationToken.None));

    /// <inheritdoc/>
    public Task ClickAsync(float x, float y, MouseClickOptions options = default)
        => Page.RunAsync("mouse.click", Point(x, y), _ => ClickCoreAsync(x, y, Name(options?.Button), options?.ClickCount ?? 1, options?.Delay, null, CancellationToken.None));

    /// <inheritdoc/>
    public Task DblClickAsync(float x, float y, MouseDblClickOptions options = default)
        => Page.RunAsync("mouse.dblclick", Point(x, y), _ => ClickCoreAsync(x, y, Name(options?.Button), 2, options?.Delay, null, CancellationToken.None));

    /// <inheritdoc/>
    public Task WheelAsync(float deltaX, float deltaY)
        => Page.RunAsync("mouse.wheel", deltaX + "," + deltaY, async _ =>
        {
            double px, py;
            lock (gate)
            {
                px = x;
                py = y;
            }
            await Page.Backend.DispatchWheelAsync(Page.BackendPage, px, py, deltaX, deltaY, Keyboard.ModifierMask, CancellationToken.None).ConfigureAwait(false);
            return true;
        });

    /// <summary>Moves in steps from the current position.</summary>
    internal async Task<bool> MoveCoreAsync(double toX, double toY, int steps, CancellationToken cancellationToken)
    {
        double fromX, fromY;
        lock (gate)
        {
            fromX = x;
            fromY = y;
            x = toX;
            y = toY;
        }
        steps = Math.Max(1, steps);
        for (int i = 1; i <= steps; i++)
        {
            double middleX = fromX + (toX - fromX) * ((double)i / steps);
            double middleY = fromY + (toY - fromY) * ((double)i / steps);
            await Page.Backend.DispatchMouseAsync(Page.BackendPage, Event("move", middleX, middleY, LastButton, 0), cancellationToken).ConfigureAwait(false);
        }
        return true;
    }

    /// <summary>Presses a button at the current position.</summary>
    internal async Task<bool> DownCoreAsync(string button, int clickCount, CancellationToken cancellationToken)
    {
        double px, py;
        lock (gate)
        {
            lastButton = button;
            buttons.Add(button);
            px = x;
            py = y;
        }
        await Page.Backend.DispatchMouseAsync(Page.BackendPage, Event("down", px, py, button, clickCount), cancellationToken).ConfigureAwait(false);
        return true;
    }

    /// <summary>Releases a button at the current position.</summary>
    internal async Task<bool> UpCoreAsync(string button, int clickCount, CancellationToken cancellationToken)
    {
        double px, py;
        lock (gate)
        {
            lastButton = "none";
            buttons.Remove(button);
            px = x;
            py = y;
        }
        await Page.Backend.DispatchMouseAsync(Page.BackendPage, Event("up", px, py, button, clickCount), cancellationToken).ConfigureAwait(false);
        return true;
    }

    /// <summary>Moves to a point and clicks it <paramref name="clickCount"/> times (counts 1, 2, ... as a person's quick clicks).</summary>
    internal async Task<bool> ClickCoreAsync(double toX, double toY, string button, int clickCount, float? delay, int? steps, CancellationToken cancellationToken)
    {
        await MoveCoreAsync(toX, toY, steps ?? 1, cancellationToken).ConfigureAwait(false);
        if (!(delay > 0))
        {
            // Without a delay the clicks go as one sequence, so every browser counts them (double and triple clicks).
            await Page.Backend.DispatchClicksAsync(Page.BackendPage, Event("down", toX, toY, button, 1), clickCount, cancellationToken).ConfigureAwait(false);
            return true;
        }
        for (int count = 1; count <= clickCount; count++)
        {
            await DownCoreAsync(button, count, cancellationToken).ConfigureAwait(false);
            if (delay > 0)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(delay.Value), cancellationToken).ConfigureAwait(false);
            }
            await UpCoreAsync(button, count, cancellationToken).ConfigureAwait(false);
            if (delay > 0 && count < clickCount)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(delay.Value), cancellationToken).ConfigureAwait(false);
            }
        }
        return true;
    }

    /// <summary>The buttons still held (the context is closing), as release events; forgets them.</summary>
    /// <returns>The release events.</returns>
    internal IReadOnlyList<MouseInput> TakeHeldButtons()
    {
        lock (gate)
        {
            var held = buttons.Select(b => new MouseInput { Type = "up", X = x, Y = y, Button = b, ClickCount = 1 }).ToList();
            buttons.Clear();
            lastButton = "none";
            return held;
        }
    }

    private string LastButton
    {
        get
        {
            lock (gate)
            {
                return lastButton;
            }
        }
    }

    private MouseInput Event(string type, double px, double py, string button, int clickCount)
    {
        int mask;
        lock (gate)
        {
            mask = (buttons.Contains("left") ? 1 : 0) | (buttons.Contains("right") ? 2 : 0) | (buttons.Contains("middle") ? 4 : 0);
        }
        return new MouseInput { Type = type, X = px, Y = py, Button = button, Buttons = mask, ClickCount = clickCount, Modifiers = Keyboard.ModifierMask };
    }

    private static string Name(MouseButton? button) => button switch
    {
        MouseButton.Right => "right",
        MouseButton.Middle => "middle",
        _ => "left",
    };

    private static string Point(float px, float py) => px.ToString(System.Globalization.CultureInfo.InvariantCulture) + "," + py.ToString(System.Globalization.CultureInfo.InvariantCulture);
}
