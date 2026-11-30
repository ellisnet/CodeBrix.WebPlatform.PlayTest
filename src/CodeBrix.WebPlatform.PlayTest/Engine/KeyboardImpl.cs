using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Input;
using CodeBrix.WebPlatform.PlayTest.Protocols;

namespace CodeBrix.WebPlatform.PlayTest.Engine;

// The key rules follow packages/playwright-core/src/server/input.ts of microsoft/playwright at v1.65.1.
/// <summary>
/// <see cref="IKeyboard"/> of one page: real key events through the browser's input pipeline, the US layout, held
/// keys tracked (a second <see cref="DownAsync"/> of a held key is a repeat) and released when the context closes.
/// </summary>
internal sealed class KeyboardImpl : IKeyboard
{
    private readonly object gate = new object();
    private readonly Dictionary<string, KeyInput> pressedKeys = new Dictionary<string, KeyInput>(StringComparer.Ordinal);
    private readonly List<string> pressedModifiers = new List<string>();

    /// <summary>Creates the keyboard of a page.</summary>
    /// <param name="page">The page.</param>
    public KeyboardImpl(PageImpl page)
    {
        Page = page;
    }

    /// <summary>The page.</summary>
    internal PageImpl Page { get; }

    /// <summary>The modifiers held now.</summary>
    internal IReadOnlyCollection<string> Modifiers
    {
        get
        {
            lock (gate)
            {
                return pressedModifiers.ToArray();
            }
        }
    }

    /// <summary>Chromium's bit mask of the modifiers held now.</summary>
    internal int ModifierMask => KeyDescriptions.Mask(Modifiers);

    /// <inheritdoc/>
    public Task DownAsync(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        return Page.RunAsync("keyboard.down", key, _ => DownCoreAsync(key, CancellationToken.None));
    }

    /// <inheritdoc/>
    public Task UpAsync(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        return Page.RunAsync("keyboard.up", key, _ => UpCoreAsync(key, CancellationToken.None));
    }

    /// <inheritdoc/>
    public Task PressAsync(string key, KeyboardPressOptions options = default)
    {
        ArgumentNullException.ThrowIfNull(key);
        return Page.RunAsync("keyboard.press", key, _ => PressCoreAsync(key, options?.Delay, CancellationToken.None));
    }

    /// <inheritdoc/>
    public Task TypeAsync(string text, KeyboardTypeOptions options = default)
    {
        ArgumentNullException.ThrowIfNull(text);
        return Page.RunAsync("keyboard.type", text, _ => TypeCoreAsync(text, options?.Delay, CancellationToken.None));
    }

    /// <inheritdoc/>
    public Task InsertTextAsync(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return Page.RunAsync("keyboard.insertText", text, async _ =>
        {
            await Page.Backend.InsertTextAsync(Page.BackendPage, text, CancellationToken.None).ConfigureAwait(false);
            return true;
        });
    }

    /// <summary>Presses a key without its own action record (for actions built on the keyboard).</summary>
    /// <param name="key">The key or chord.</param>
    /// <param name="delay">The time between down and up, in milliseconds, or null.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>True.</returns>
    internal async Task<bool> PressCoreAsync(string key, float? delay, CancellationToken cancellationToken)
    {
        var tokens = KeyDescriptions.Split(key);
        var last = tokens[tokens.Count - 1];
        for (int i = 0; i < tokens.Count - 1; i++)
        {
            await DownCoreAsync(tokens[i], cancellationToken).ConfigureAwait(false);
        }
        await DownCoreAsync(last, cancellationToken).ConfigureAwait(false);
        if (delay > 0)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(delay.Value), cancellationToken).ConfigureAwait(false);
        }
        await UpCoreAsync(last, cancellationToken).ConfigureAwait(false);
        for (int i = tokens.Count - 2; i >= 0; i--)
        {
            await UpCoreAsync(tokens[i], cancellationToken).ConfigureAwait(false);
        }
        return true;
    }

    /// <summary>Types text key by key (a character the layout lacks is inserted as text).</summary>
    /// <param name="text">The text.</param>
    /// <param name="delay">The time between keys, in milliseconds, or null.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>True.</returns>
    internal async Task<bool> TypeCoreAsync(string text, float? delay, CancellationToken cancellationToken)
    {
        var characters = System.Globalization.StringInfo.GetTextElementEnumerator(text);
        while (characters.MoveNext())
        {
            var character = (string)characters.Current;
            if (KeyDescriptions.Has(character))
            {
                await PressCoreAsync(character, delay, cancellationToken).ConfigureAwait(false);
            }
            else
            {
                if (delay > 0)
                {
                    await Task.Delay(TimeSpan.FromMilliseconds(delay.Value), cancellationToken).ConfigureAwait(false);
                }
                await Page.Backend.InsertTextAsync(Page.BackendPage, character, cancellationToken).ConfigureAwait(false);
            }
        }
        return true;
    }

    /// <summary>Holds exactly the modifiers given (pressing or releasing the others) and returns the ones held before.</summary>
    /// <param name="modifiers">The modifiers wanted (ControlOrMeta allowed).</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The modifiers held before, to restore.</returns>
    internal async Task<IReadOnlyList<string>> EnsureModifiersAsync(IEnumerable<string> modifiers, CancellationToken cancellationToken)
    {
        var wanted = modifiers.Select(KeyDescriptions.ResolveSmartModifier).ToList();
        foreach (var modifier in wanted)
        {
            if (Array.IndexOf(KeyDescriptions.Modifiers, modifier) < 0)
            {
                throw new PlayTestException("Unknown modifier " + modifier);
            }
        }
        var restore = Modifiers.ToList();
        foreach (var key in KeyDescriptions.Modifiers)
        {
            bool needDown = wanted.Contains(key);
            bool isDown = restore.Contains(key);
            if (needDown && !isDown)
            {
                await DownCoreAsync(key, cancellationToken).ConfigureAwait(false);
            }
            else if (!needDown && isDown)
            {
                await UpCoreAsync(key, cancellationToken).ConfigureAwait(false);
            }
        }
        return restore;
    }

    /// <summary>Releases every key still held (the context is closing), so none leaks into what follows.</summary>
    /// <returns>The key-up events for the held keys.</returns>
    internal IReadOnlyList<KeyInput> TakeHeldKeys()
    {
        lock (gate)
        {
            var held = pressedKeys.Values.Reverse().Select(k => new KeyInput
            {
                Down = false, KeyName = k.KeyName, Key = k.Key, Code = k.Code, KeyCode = k.KeyCode, Location = k.Location,
            }).ToList();
            pressedKeys.Clear();
            pressedModifiers.Clear();
            return held;
        }
    }

    internal async Task<bool> DownCoreAsync(string key, CancellationToken cancellationToken)
    {
        KeyInput input;
        lock (gate)
        {
            var description = KeyDescriptions.Describe(key, pressedModifiers);
            bool repeat = pressedKeys.ContainsKey(description.Code);
            if (Array.IndexOf(KeyDescriptions.Modifiers, description.Key) >= 0 && !pressedModifiers.Contains(description.Key))
            {
                pressedModifiers.Add(description.Key);
            }
            input = new KeyInput
            {
                Down = true,
                KeyName = KeyDescriptions.ResolveSmartModifier(key),
                Key = description.Key,
                Code = description.Code,
                KeyCode = description.KeyCodeWithoutLocation,
                Text = description.Text ?? "",
                Location = description.Location,
                Modifiers = KeyDescriptions.Mask(pressedModifiers),
                AutoRepeat = repeat,
                Commands = KeyDescriptions.MacCommands(description.Code, pressedModifiers),
            };
            pressedKeys[description.Code] = input;
        }
        await Page.Backend.DispatchKeyAsync(Page.BackendPage, input, cancellationToken).ConfigureAwait(false);
        return true;
    }

    internal async Task<bool> UpCoreAsync(string key, CancellationToken cancellationToken)
    {
        KeyInput input;
        lock (gate)
        {
            var description = KeyDescriptions.Describe(key, pressedModifiers);
            if (Array.IndexOf(KeyDescriptions.Modifiers, description.Key) >= 0)
            {
                pressedModifiers.Remove(description.Key);
            }
            pressedKeys.Remove(description.Code);
            input = new KeyInput
            {
                Down = false,
                KeyName = KeyDescriptions.ResolveSmartModifier(key),
                Key = description.Key,
                Code = description.Code,
                KeyCode = description.KeyCodeWithoutLocation,
                Location = description.Location,
                Modifiers = KeyDescriptions.Mask(pressedModifiers),
            };
        }
        await Page.Backend.DispatchKeyAsync(Page.BackendPage, input, cancellationToken).ConfigureAwait(false);
        return true;
    }
}
