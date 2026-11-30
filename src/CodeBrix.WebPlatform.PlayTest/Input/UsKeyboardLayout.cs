/*
 * Copyright 2017 Google Inc. All rights reserved.
 * Modifications copyright (c) Microsoft Corporation.
 *
 * Licensed under the Apache License, Version 2.0 (the 'License');
 * you may not use this file except in compliance with the License.
 * You may obtain a copy of the License at
 *
 *     http://www.apache.org/licenses/LICENSE-2.0
 *
 * Unless required by applicable law or agreed to in writing, software
 * distributed under the License is distributed on an 'AS IS' BASIS,
 * WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
 * See the License for the specific language governing permissions and
 * limitations under the License.
 */

// Ported from packages/playwright-core/src/server/usKeyboardLayout.ts at v1.65.1 (microsoft/playwright): the same
// table, translated from TypeScript to C# data for CodeBrix.WebPlatform.PlayTest; the header's comment opens with /*
// (C# reads /** as documentation).

using System.Collections.Generic;

namespace CodeBrix.WebPlatform.PlayTest.Input;

/// <summary>One key of a keyboard layout.</summary>
internal sealed class KeyDefinition
{
    /// <summary>The DOM key value.</summary>
    public string Key { get; init; }

    /// <summary>The Windows virtual key code.</summary>
    public int KeyCode { get; init; }

    /// <summary>The key code without the location (Shift for ShiftLeft), or 0 when the same.</summary>
    public int KeyCodeWithoutLocation { get; init; }

    /// <summary>The key value with Shift held, or null.</summary>
    public string ShiftKey { get; init; }

    /// <summary>The key code with Shift held, or 0.</summary>
    public int ShiftKeyCode { get; init; }

    /// <summary>The text the key types, or null (single-character keys type their key).</summary>
    public string Text { get; init; }

    /// <summary>The location: 0 standard, 1 left, 2 right, 3 numpad.</summary>
    public int Location { get; init; }
}

/// <summary>The US keyboard layout: DOM code to key definition.</summary>
internal static class UsKeyboardLayout
{
    /// <summary>The numpad location.</summary>
    public const int KeypadLocation = 3;

    /// <summary>The layout, by DOM code, in the source's order.</summary>
    public static readonly IReadOnlyList<KeyValuePair<string, KeyDefinition>> Keys = new List<KeyValuePair<string, KeyDefinition>>
    {
        new KeyValuePair<string, KeyDefinition>("Escape", new KeyDefinition { Key = "Escape", KeyCode = 27 }),
        new KeyValuePair<string, KeyDefinition>("F1", new KeyDefinition { Key = "F1", KeyCode = 112 }),
        new KeyValuePair<string, KeyDefinition>("F2", new KeyDefinition { Key = "F2", KeyCode = 113 }),
        new KeyValuePair<string, KeyDefinition>("F3", new KeyDefinition { Key = "F3", KeyCode = 114 }),
        new KeyValuePair<string, KeyDefinition>("F4", new KeyDefinition { Key = "F4", KeyCode = 115 }),
        new KeyValuePair<string, KeyDefinition>("F5", new KeyDefinition { Key = "F5", KeyCode = 116 }),
        new KeyValuePair<string, KeyDefinition>("F6", new KeyDefinition { Key = "F6", KeyCode = 117 }),
        new KeyValuePair<string, KeyDefinition>("F7", new KeyDefinition { Key = "F7", KeyCode = 118 }),
        new KeyValuePair<string, KeyDefinition>("F8", new KeyDefinition { Key = "F8", KeyCode = 119 }),
        new KeyValuePair<string, KeyDefinition>("F9", new KeyDefinition { Key = "F9", KeyCode = 120 }),
        new KeyValuePair<string, KeyDefinition>("F10", new KeyDefinition { Key = "F10", KeyCode = 121 }),
        new KeyValuePair<string, KeyDefinition>("F11", new KeyDefinition { Key = "F11", KeyCode = 122 }),
        new KeyValuePair<string, KeyDefinition>("F12", new KeyDefinition { Key = "F12", KeyCode = 123 }),
        new KeyValuePair<string, KeyDefinition>("Backquote", new KeyDefinition { Key = "`", KeyCode = 192, ShiftKey = "~" }),
        new KeyValuePair<string, KeyDefinition>("Digit1", new KeyDefinition { Key = "1", KeyCode = 49, ShiftKey = "!" }),
        new KeyValuePair<string, KeyDefinition>("Digit2", new KeyDefinition { Key = "2", KeyCode = 50, ShiftKey = "@" }),
        new KeyValuePair<string, KeyDefinition>("Digit3", new KeyDefinition { Key = "3", KeyCode = 51, ShiftKey = "#" }),
        new KeyValuePair<string, KeyDefinition>("Digit4", new KeyDefinition { Key = "4", KeyCode = 52, ShiftKey = "$" }),
        new KeyValuePair<string, KeyDefinition>("Digit5", new KeyDefinition { Key = "5", KeyCode = 53, ShiftKey = "%" }),
        new KeyValuePair<string, KeyDefinition>("Digit6", new KeyDefinition { Key = "6", KeyCode = 54, ShiftKey = "^" }),
        new KeyValuePair<string, KeyDefinition>("Digit7", new KeyDefinition { Key = "7", KeyCode = 55, ShiftKey = "&" }),
        new KeyValuePair<string, KeyDefinition>("Digit8", new KeyDefinition { Key = "8", KeyCode = 56, ShiftKey = "*" }),
        new KeyValuePair<string, KeyDefinition>("Digit9", new KeyDefinition { Key = "9", KeyCode = 57, ShiftKey = "(" }),
        new KeyValuePair<string, KeyDefinition>("Digit0", new KeyDefinition { Key = "0", KeyCode = 48, ShiftKey = ")" }),
        new KeyValuePair<string, KeyDefinition>("Minus", new KeyDefinition { Key = "-", KeyCode = 189, ShiftKey = "_" }),
        new KeyValuePair<string, KeyDefinition>("Equal", new KeyDefinition { Key = "=", KeyCode = 187, ShiftKey = "+" }),
        new KeyValuePair<string, KeyDefinition>("Backslash", new KeyDefinition { Key = "\\", KeyCode = 220, ShiftKey = "|" }),
        new KeyValuePair<string, KeyDefinition>("Backspace", new KeyDefinition { Key = "Backspace", KeyCode = 8 }),
        new KeyValuePair<string, KeyDefinition>("Tab", new KeyDefinition { Key = "Tab", KeyCode = 9 }),
        new KeyValuePair<string, KeyDefinition>("KeyQ", new KeyDefinition { Key = "q", KeyCode = 81, ShiftKey = "Q" }),
        new KeyValuePair<string, KeyDefinition>("KeyW", new KeyDefinition { Key = "w", KeyCode = 87, ShiftKey = "W" }),
        new KeyValuePair<string, KeyDefinition>("KeyE", new KeyDefinition { Key = "e", KeyCode = 69, ShiftKey = "E" }),
        new KeyValuePair<string, KeyDefinition>("KeyR", new KeyDefinition { Key = "r", KeyCode = 82, ShiftKey = "R" }),
        new KeyValuePair<string, KeyDefinition>("KeyT", new KeyDefinition { Key = "t", KeyCode = 84, ShiftKey = "T" }),
        new KeyValuePair<string, KeyDefinition>("KeyY", new KeyDefinition { Key = "y", KeyCode = 89, ShiftKey = "Y" }),
        new KeyValuePair<string, KeyDefinition>("KeyU", new KeyDefinition { Key = "u", KeyCode = 85, ShiftKey = "U" }),
        new KeyValuePair<string, KeyDefinition>("KeyI", new KeyDefinition { Key = "i", KeyCode = 73, ShiftKey = "I" }),
        new KeyValuePair<string, KeyDefinition>("KeyO", new KeyDefinition { Key = "o", KeyCode = 79, ShiftKey = "O" }),
        new KeyValuePair<string, KeyDefinition>("KeyP", new KeyDefinition { Key = "p", KeyCode = 80, ShiftKey = "P" }),
        new KeyValuePair<string, KeyDefinition>("BracketLeft", new KeyDefinition { Key = "[", KeyCode = 219, ShiftKey = "{" }),
        new KeyValuePair<string, KeyDefinition>("BracketRight", new KeyDefinition { Key = "]", KeyCode = 221, ShiftKey = "}" }),
        new KeyValuePair<string, KeyDefinition>("CapsLock", new KeyDefinition { Key = "CapsLock", KeyCode = 20 }),
        new KeyValuePair<string, KeyDefinition>("KeyA", new KeyDefinition { Key = "a", KeyCode = 65, ShiftKey = "A" }),
        new KeyValuePair<string, KeyDefinition>("KeyS", new KeyDefinition { Key = "s", KeyCode = 83, ShiftKey = "S" }),
        new KeyValuePair<string, KeyDefinition>("KeyD", new KeyDefinition { Key = "d", KeyCode = 68, ShiftKey = "D" }),
        new KeyValuePair<string, KeyDefinition>("KeyF", new KeyDefinition { Key = "f", KeyCode = 70, ShiftKey = "F" }),
        new KeyValuePair<string, KeyDefinition>("KeyG", new KeyDefinition { Key = "g", KeyCode = 71, ShiftKey = "G" }),
        new KeyValuePair<string, KeyDefinition>("KeyH", new KeyDefinition { Key = "h", KeyCode = 72, ShiftKey = "H" }),
        new KeyValuePair<string, KeyDefinition>("KeyJ", new KeyDefinition { Key = "j", KeyCode = 74, ShiftKey = "J" }),
        new KeyValuePair<string, KeyDefinition>("KeyK", new KeyDefinition { Key = "k", KeyCode = 75, ShiftKey = "K" }),
        new KeyValuePair<string, KeyDefinition>("KeyL", new KeyDefinition { Key = "l", KeyCode = 76, ShiftKey = "L" }),
        new KeyValuePair<string, KeyDefinition>("Semicolon", new KeyDefinition { Key = ";", KeyCode = 186, ShiftKey = ":" }),
        new KeyValuePair<string, KeyDefinition>("Quote", new KeyDefinition { Key = "'", KeyCode = 222, ShiftKey = "\"" }),
        new KeyValuePair<string, KeyDefinition>("Enter", new KeyDefinition { Key = "Enter", KeyCode = 13, Text = "\r" }),
        new KeyValuePair<string, KeyDefinition>("ShiftLeft", new KeyDefinition { Key = "Shift", KeyCode = 160, KeyCodeWithoutLocation = 16, Location = 1 }),
        new KeyValuePair<string, KeyDefinition>("KeyZ", new KeyDefinition { Key = "z", KeyCode = 90, ShiftKey = "Z" }),
        new KeyValuePair<string, KeyDefinition>("KeyX", new KeyDefinition { Key = "x", KeyCode = 88, ShiftKey = "X" }),
        new KeyValuePair<string, KeyDefinition>("KeyC", new KeyDefinition { Key = "c", KeyCode = 67, ShiftKey = "C" }),
        new KeyValuePair<string, KeyDefinition>("KeyV", new KeyDefinition { Key = "v", KeyCode = 86, ShiftKey = "V" }),
        new KeyValuePair<string, KeyDefinition>("KeyB", new KeyDefinition { Key = "b", KeyCode = 66, ShiftKey = "B" }),
        new KeyValuePair<string, KeyDefinition>("KeyN", new KeyDefinition { Key = "n", KeyCode = 78, ShiftKey = "N" }),
        new KeyValuePair<string, KeyDefinition>("KeyM", new KeyDefinition { Key = "m", KeyCode = 77, ShiftKey = "M" }),
        new KeyValuePair<string, KeyDefinition>("Comma", new KeyDefinition { Key = ",", KeyCode = 188, ShiftKey = "<" }),
        new KeyValuePair<string, KeyDefinition>("Period", new KeyDefinition { Key = ".", KeyCode = 190, ShiftKey = ">" }),
        new KeyValuePair<string, KeyDefinition>("Slash", new KeyDefinition { Key = "/", KeyCode = 191, ShiftKey = "?" }),
        new KeyValuePair<string, KeyDefinition>("ShiftRight", new KeyDefinition { Key = "Shift", KeyCode = 161, KeyCodeWithoutLocation = 16, Location = 2 }),
        new KeyValuePair<string, KeyDefinition>("ControlLeft", new KeyDefinition { Key = "Control", KeyCode = 162, KeyCodeWithoutLocation = 17, Location = 1 }),
        new KeyValuePair<string, KeyDefinition>("MetaLeft", new KeyDefinition { Key = "Meta", KeyCode = 91, Location = 1 }),
        new KeyValuePair<string, KeyDefinition>("AltLeft", new KeyDefinition { Key = "Alt", KeyCode = 164, KeyCodeWithoutLocation = 18, Location = 1 }),
        new KeyValuePair<string, KeyDefinition>("Space", new KeyDefinition { Key = " ", KeyCode = 32 }),
        new KeyValuePair<string, KeyDefinition>("AltRight", new KeyDefinition { Key = "Alt", KeyCode = 165, KeyCodeWithoutLocation = 18, Location = 2 }),
        new KeyValuePair<string, KeyDefinition>("AltGraph", new KeyDefinition { Key = "AltGraph", KeyCode = 225 }),
        new KeyValuePair<string, KeyDefinition>("MetaRight", new KeyDefinition { Key = "Meta", KeyCode = 92, Location = 2 }),
        new KeyValuePair<string, KeyDefinition>("ContextMenu", new KeyDefinition { Key = "ContextMenu", KeyCode = 93 }),
        new KeyValuePair<string, KeyDefinition>("ControlRight", new KeyDefinition { Key = "Control", KeyCode = 163, KeyCodeWithoutLocation = 17, Location = 2 }),
        new KeyValuePair<string, KeyDefinition>("PrintScreen", new KeyDefinition { Key = "PrintScreen", KeyCode = 44 }),
        new KeyValuePair<string, KeyDefinition>("ScrollLock", new KeyDefinition { Key = "ScrollLock", KeyCode = 145 }),
        new KeyValuePair<string, KeyDefinition>("Pause", new KeyDefinition { Key = "Pause", KeyCode = 19 }),
        new KeyValuePair<string, KeyDefinition>("PageUp", new KeyDefinition { Key = "PageUp", KeyCode = 33 }),
        new KeyValuePair<string, KeyDefinition>("PageDown", new KeyDefinition { Key = "PageDown", KeyCode = 34 }),
        new KeyValuePair<string, KeyDefinition>("Insert", new KeyDefinition { Key = "Insert", KeyCode = 45 }),
        new KeyValuePair<string, KeyDefinition>("Delete", new KeyDefinition { Key = "Delete", KeyCode = 46 }),
        new KeyValuePair<string, KeyDefinition>("Home", new KeyDefinition { Key = "Home", KeyCode = 36 }),
        new KeyValuePair<string, KeyDefinition>("End", new KeyDefinition { Key = "End", KeyCode = 35 }),
        new KeyValuePair<string, KeyDefinition>("ArrowLeft", new KeyDefinition { Key = "ArrowLeft", KeyCode = 37 }),
        new KeyValuePair<string, KeyDefinition>("ArrowUp", new KeyDefinition { Key = "ArrowUp", KeyCode = 38 }),
        new KeyValuePair<string, KeyDefinition>("ArrowRight", new KeyDefinition { Key = "ArrowRight", KeyCode = 39 }),
        new KeyValuePair<string, KeyDefinition>("ArrowDown", new KeyDefinition { Key = "ArrowDown", KeyCode = 40 }),
        new KeyValuePair<string, KeyDefinition>("AudioVolumeMute", new KeyDefinition { Key = "AudioVolumeMute", KeyCode = 173 }),
        new KeyValuePair<string, KeyDefinition>("AudioVolumeDown", new KeyDefinition { Key = "AudioVolumeDown", KeyCode = 174 }),
        new KeyValuePair<string, KeyDefinition>("AudioVolumeUp", new KeyDefinition { Key = "AudioVolumeUp", KeyCode = 175 }),
        new KeyValuePair<string, KeyDefinition>("MediaTrackNext", new KeyDefinition { Key = "MediaTrackNext", KeyCode = 176 }),
        new KeyValuePair<string, KeyDefinition>("MediaTrackPrevious", new KeyDefinition { Key = "MediaTrackPrevious", KeyCode = 177 }),
        new KeyValuePair<string, KeyDefinition>("MediaPlayPause", new KeyDefinition { Key = "MediaPlayPause", KeyCode = 179 }),
        new KeyValuePair<string, KeyDefinition>("NumLock", new KeyDefinition { Key = "NumLock", KeyCode = 144 }),
        new KeyValuePair<string, KeyDefinition>("NumpadDivide", new KeyDefinition { Key = "/", KeyCode = 111, Location = 3 }),
        new KeyValuePair<string, KeyDefinition>("NumpadMultiply", new KeyDefinition { Key = "*", KeyCode = 106, Location = 3 }),
        new KeyValuePair<string, KeyDefinition>("NumpadSubtract", new KeyDefinition { Key = "-", KeyCode = 109, Location = 3 }),
        new KeyValuePair<string, KeyDefinition>("Numpad7", new KeyDefinition { Key = "Home", KeyCode = 36, ShiftKey = "7", ShiftKeyCode = 103, Location = 3 }),
        new KeyValuePair<string, KeyDefinition>("Numpad8", new KeyDefinition { Key = "ArrowUp", KeyCode = 38, ShiftKey = "8", ShiftKeyCode = 104, Location = 3 }),
        new KeyValuePair<string, KeyDefinition>("Numpad9", new KeyDefinition { Key = "PageUp", KeyCode = 33, ShiftKey = "9", ShiftKeyCode = 105, Location = 3 }),
        new KeyValuePair<string, KeyDefinition>("Numpad4", new KeyDefinition { Key = "ArrowLeft", KeyCode = 37, ShiftKey = "4", ShiftKeyCode = 100, Location = 3 }),
        new KeyValuePair<string, KeyDefinition>("Numpad5", new KeyDefinition { Key = "Clear", KeyCode = 12, ShiftKey = "5", ShiftKeyCode = 101, Location = 3 }),
        new KeyValuePair<string, KeyDefinition>("Numpad6", new KeyDefinition { Key = "ArrowRight", KeyCode = 39, ShiftKey = "6", ShiftKeyCode = 102, Location = 3 }),
        new KeyValuePair<string, KeyDefinition>("NumpadAdd", new KeyDefinition { Key = "+", KeyCode = 107, Location = 3 }),
        new KeyValuePair<string, KeyDefinition>("Numpad1", new KeyDefinition { Key = "End", KeyCode = 35, ShiftKey = "1", ShiftKeyCode = 97, Location = 3 }),
        new KeyValuePair<string, KeyDefinition>("Numpad2", new KeyDefinition { Key = "ArrowDown", KeyCode = 40, ShiftKey = "2", ShiftKeyCode = 98, Location = 3 }),
        new KeyValuePair<string, KeyDefinition>("Numpad3", new KeyDefinition { Key = "PageDown", KeyCode = 34, ShiftKey = "3", ShiftKeyCode = 99, Location = 3 }),
        new KeyValuePair<string, KeyDefinition>("Numpad0", new KeyDefinition { Key = "Insert", KeyCode = 45, ShiftKey = "0", ShiftKeyCode = 96, Location = 3 }),
        new KeyValuePair<string, KeyDefinition>("NumpadDecimal", new KeyDefinition { Key = "Delete", KeyCode = 46, ShiftKey = ".", ShiftKeyCode = 110, Location = 3 }),
        new KeyValuePair<string, KeyDefinition>("NumpadEnter", new KeyDefinition { Key = "Enter", KeyCode = 13, Text = "\r", Location = 3 }),
    };
}
