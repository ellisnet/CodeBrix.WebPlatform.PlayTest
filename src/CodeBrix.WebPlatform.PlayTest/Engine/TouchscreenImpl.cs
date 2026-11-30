using System.Globalization;
using System.Threading;
using System.Threading.Tasks;

namespace CodeBrix.WebPlatform.PlayTest.Engine;

/// <summary><see cref="ITouchscreen"/> of one page: one-finger taps at viewport coordinates, in a context created with HasTouch.</summary>
internal sealed class TouchscreenImpl : ITouchscreen
{
    /// <summary>Creates the touch screen of a page.</summary>
    /// <param name="page">The page.</param>
    /// <param name="keyboard">The page's keyboard (its held modifiers go with the tap).</param>
    public TouchscreenImpl(PageImpl page, KeyboardImpl keyboard)
    {
        Page = page;
        Keyboard = keyboard;
    }

    /// <summary>The page.</summary>
    internal PageImpl Page { get; }

    /// <summary>The keyboard.</summary>
    internal KeyboardImpl Keyboard { get; }

    /// <inheritdoc/>
    public Task TapAsync(float x, float y)
        => Page.RunAsync("touchscreen.tap", x.ToString(CultureInfo.InvariantCulture) + "," + y.ToString(CultureInfo.InvariantCulture), async _ =>
        {
            await TapCoreAsync(x, y, CancellationToken.None).ConfigureAwait(false);
            return true;
        });

    /// <summary>Taps without an action record of its own (for actions built on the touch screen).</summary>
    /// <param name="x">The x coordinate.</param>
    /// <param name="y">The y coordinate.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The work.</returns>
    internal Task TapCoreAsync(double x, double y, CancellationToken cancellationToken)
    {
        RequireTouch(Page);
        Page.Backend.Capabilities.Require(Protocols.Capability.TouchInput);
        return Page.Backend.TapAsync(Page.BackendPage, x, y, Keyboard.ModifierMask, cancellationToken);
    }

    /// <summary>Fails at once when the page's context was not created with HasTouch.</summary>
    /// <param name="page">The page.</param>
    /// <exception cref="PlayTestException">The context has no touch.</exception>
    internal static void RequireTouch(PageImpl page)
    {
        if (!page.ContextImpl.Settings.HasTouch)
        {
            throw new PlayTestException("Tapping needs a touch-enabled context: create the context with BrowserNewContextOptions.HasTouch = true.");
        }
    }
}
