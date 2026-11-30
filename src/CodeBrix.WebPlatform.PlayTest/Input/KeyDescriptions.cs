using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;

namespace CodeBrix.WebPlatform.PlayTest.Input;

// The rules in this file follow, in C#, packages/playwright-core/src/server/input.ts of microsoft/playwright at
// v1.65.1 (Apache-2.0): the key descriptions built from the US layout (aliases, shifted keys, numpad keys never
// chosen by key value), the ControlOrMeta modifier, the "a+b" chord split, and the rule that no text is typed while
// a modifier other than Shift is held.

/// <summary>A key as it is dispatched: key, code, key code, the text it types, location.</summary>
internal sealed class KeyDescription
{
    /// <summary>The DOM key value.</summary>
    public string Key { get; init; }

    /// <summary>The Windows virtual key code.</summary>
    public int KeyCode { get; init; }

    /// <summary>The key code without the location.</summary>
    public int KeyCodeWithoutLocation { get; init; }

    /// <summary>The text the key types ("" for none).</summary>
    public string Text { get; init; }

    /// <summary>The DOM code.</summary>
    public string Code { get; init; }

    /// <summary>The location.</summary>
    public int Location { get; init; }

    /// <summary>The description with Shift held, or null.</summary>
    public KeyDescription Shifted { get; init; }

    /// <summary>A copy with another text.</summary>
    /// <param name="text">The text.</param>
    /// <returns>The copy.</returns>
    public KeyDescription WithText(string text) => new KeyDescription
    {
        Key = Key, KeyCode = KeyCode, KeyCodeWithoutLocation = KeyCodeWithoutLocation, Text = text, Code = Code, Location = Location, Shifted = Shifted,
    };
}

/// <summary>The key rules of the US layout.</summary>
internal static class KeyDescriptions
{
    /// <summary>The four modifiers, in the order the platform tracks them.</summary>
    public static readonly string[] Modifiers = { "Alt", "Control", "Meta", "Shift" };

    private static readonly Dictionary<string, string[]> Aliases = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        ["ShiftLeft"] = new[] { "Shift" },
        ["ControlLeft"] = new[] { "Control" },
        ["AltLeft"] = new[] { "Alt" },
        ["MetaLeft"] = new[] { "Meta" },
        ["Enter"] = new[] { "\n", "\r" },
    };

    private static readonly Dictionary<string, KeyDescription> Layout = Build();

    /// <summary>True on macOS, where ControlOrMeta means Meta.</summary>
    public static bool IsMac { get; } = RuntimeInformation.IsOSPlatform(OSPlatform.OSX);

    /// <summary>"ControlOrMeta" as the platform's modifier; any other name unchanged.</summary>
    /// <param name="key">The key name.</param>
    /// <returns>The resolved name.</returns>
    public static string ResolveSmartModifier(string key) => key == "ControlOrMeta" ? (IsMac ? "Meta" : "Control") : key;

    /// <summary>True when the layout knows the key (a code, an alias or a key value).</summary>
    /// <param name="key">The key.</param>
    /// <returns>True when known.</returns>
    public static bool Has(string key) => Layout.ContainsKey(key);

    /// <summary>The description of a key name, given the modifiers held.</summary>
    /// <param name="key">The key name (ControlOrMeta allowed).</param>
    /// <param name="pressedModifiers">The modifiers held.</param>
    /// <returns>The description.</returns>
    /// <exception cref="PlayTestException">The key is unknown.</exception>
    public static KeyDescription Describe(string key, IReadOnlyCollection<string> pressedModifiers)
    {
        var name = ResolveSmartModifier(key);
        if (!Layout.TryGetValue(name, out var description))
        {
            throw new PlayTestException("Unknown key: \"" + name + "\"");
        }
        bool shift = pressedModifiers.Contains("Shift");
        if (shift && description.Shifted != null)
        {
            description = description.Shifted;
        }
        // Any modifier other than Shift held: no text is typed.
        if (pressedModifiers.Count > 1 || (!shift && pressedModifiers.Count == 1))
        {
            return description.WithText("");
        }
        return description;
    }

    /// <summary>A chord such as "Control+Shift+a" as its keys (a "+" key itself stays a key: "Shift++").</summary>
    /// <param name="chord">The chord.</param>
    /// <returns>The keys, the last being the pressed key.</returns>
    public static IReadOnlyList<string> Split(string chord)
    {
        var keys = new List<string>();
        var building = new System.Text.StringBuilder();
        foreach (var c in chord)
        {
            if (c == '+' && building.Length > 0)
            {
                keys.Add(building.ToString());
                building.Clear();
            }
            else
            {
                building.Append(c);
            }
        }
        keys.Add(building.ToString());
        return keys;
    }

    /// <summary>Chromium's modifier bit mask (1 Alt, 2 Control, 4 Meta, 8 Shift).</summary>
    /// <param name="modifiers">The modifiers held.</param>
    /// <returns>The mask.</returns>
    public static int Mask(IReadOnlyCollection<string> modifiers)
        => (modifiers.Contains("Alt") ? 1 : 0) | (modifiers.Contains("Control") ? 2 : 0) | (modifiers.Contains("Meta") ? 4 : 0) | (modifiers.Contains("Shift") ? 8 : 0);

    /// <summary>The macOS editing commands for a code with the modifiers held (Chromium on macOS only; empty elsewhere).</summary>
    /// <param name="code">The DOM code.</param>
    /// <param name="modifiers">The modifiers held.</param>
    /// <returns>The commands, without their trailing colon, text-inserting commands left out.</returns>
    public static IReadOnlyList<string> MacCommands(string code, IReadOnlyCollection<string> modifiers)
    {
        if (!IsMac)
        {
            return Array.Empty<string>();
        }
        var parts = new[] { "Shift", "Control", "Alt", "Meta" }.Where(modifiers.Contains).ToList();
        parts.Add(code);
        if (!MacEditingCommands.Commands.TryGetValue(string.Join("+", parts), out var commands))
        {
            return Array.Empty<string>();
        }
        return commands.Where(c => !c.StartsWith("insert", StringComparison.Ordinal)).Select(c => c.Substring(0, c.Length - 1)).ToList();
    }

    private static Dictionary<string, KeyDescription> Build()
    {
        var result = new Dictionary<string, KeyDescription>(StringComparer.Ordinal);
        foreach (var (code, definition) in UsKeyboardLayout.Keys)
        {
            var text = definition.Text ?? "";
            if (definition.Key.Length == 1)
            {
                text = definition.Key;
            }
            KeyDescription shifted = null;
            if (definition.ShiftKey != null)
            {
                shifted = new KeyDescription
                {
                    Key = definition.ShiftKey,
                    KeyCode = definition.ShiftKeyCode != 0 ? definition.ShiftKeyCode : definition.KeyCode,
                    KeyCodeWithoutLocation = definition.ShiftKeyCode != 0 ? definition.ShiftKeyCode : (definition.KeyCodeWithoutLocation != 0 ? definition.KeyCodeWithoutLocation : definition.KeyCode),
                    Text = definition.ShiftKey,
                    Code = code,
                    Location = definition.Location,
                };
            }
            var description = new KeyDescription
            {
                Key = definition.Key,
                KeyCode = definition.KeyCode,
                KeyCodeWithoutLocation = definition.KeyCodeWithoutLocation != 0 ? definition.KeyCodeWithoutLocation : definition.KeyCode,
                Text = text,
                Code = code,
                Location = definition.Location,
                Shifted = shifted,
            };
            result[code] = description;
            if (Aliases.TryGetValue(code, out var aliases))
            {
                foreach (var alias in aliases)
                {
                    result[alias] = WithoutShift(description);
                }
            }
            // Numpad keys are never chosen by their key value.
            if (definition.Location != 0)
            {
                continue;
            }
            if (description.Key.Length == 1)
            {
                result[description.Key] = WithoutShift(description);
            }
            if (shifted != null)
            {
                result[shifted.Key] = shifted;
            }
        }
        return result;
    }

    private static KeyDescription WithoutShift(KeyDescription description) => new KeyDescription
    {
        Key = description.Key, KeyCode = description.KeyCode, KeyCodeWithoutLocation = description.KeyCodeWithoutLocation,
        Text = description.Text, Code = description.Code, Location = description.Location,
    };
}
