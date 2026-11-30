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

// Ported from packages/playwright-core/src/server/macEditingCommands.ts at v1.65.1 (microsoft/playwright): the same
// table, translated from TypeScript to C# data for CodeBrix.WebPlatform.PlayTest; the header's comment opens with /*
// (C# reads /** as documentation).

using System.Collections.Generic;

namespace CodeBrix.WebPlatform.PlayTest.Input;

/// <summary>The macOS editing commands of key chords, for Chromium's key events on macOS (the browser does not map them there itself).</summary>
internal static class MacEditingCommands
{
    /// <summary>Chord (modifiers in the order Shift, Control, Alt, Meta, then the DOM code) to commands.</summary>
    public static readonly IReadOnlyDictionary<string, string[]> Commands = new Dictionary<string, string[]>
    {
        ["Backspace"] = new[] { "deleteBackward:" },
        ["Enter"] = new[] { "insertNewline:" },
        ["NumpadEnter"] = new[] { "insertNewline:" },
        ["Escape"] = new[] { "cancelOperation:" },
        ["ArrowUp"] = new[] { "moveUp:" },
        ["ArrowDown"] = new[] { "moveDown:" },
        ["ArrowLeft"] = new[] { "moveLeft:" },
        ["ArrowRight"] = new[] { "moveRight:" },
        ["F5"] = new[] { "complete:" },
        ["Delete"] = new[] { "deleteForward:" },
        ["Home"] = new[] { "scrollToBeginningOfDocument:" },
        ["End"] = new[] { "scrollToEndOfDocument:" },
        ["PageUp"] = new[] { "scrollPageUp:" },
        ["PageDown"] = new[] { "scrollPageDown:" },
        ["Shift+Backspace"] = new[] { "deleteBackward:" },
        ["Shift+Enter"] = new[] { "insertNewline:" },
        ["Shift+NumpadEnter"] = new[] { "insertNewline:" },
        ["Shift+Escape"] = new[] { "cancelOperation:" },
        ["Shift+ArrowUp"] = new[] { "moveUpAndModifySelection:" },
        ["Shift+ArrowDown"] = new[] { "moveDownAndModifySelection:" },
        ["Shift+ArrowLeft"] = new[] { "moveLeftAndModifySelection:" },
        ["Shift+ArrowRight"] = new[] { "moveRightAndModifySelection:" },
        ["Shift+F5"] = new[] { "complete:" },
        ["Shift+Delete"] = new[] { "deleteForward:" },
        ["Shift+Home"] = new[] { "moveToBeginningOfDocumentAndModifySelection:" },
        ["Shift+End"] = new[] { "moveToEndOfDocumentAndModifySelection:" },
        ["Shift+PageUp"] = new[] { "pageUpAndModifySelection:" },
        ["Shift+PageDown"] = new[] { "pageDownAndModifySelection:" },
        ["Shift+Numpad5"] = new[] { "delete:" },
        ["Control+Tab"] = new[] { "selectNextKeyView:" },
        ["Control+Enter"] = new[] { "insertLineBreak:" },
        ["Control+NumpadEnter"] = new[] { "insertLineBreak:" },
        ["Control+Quote"] = new[] { "insertSingleQuoteIgnoringSubstitution:" },
        ["Control+KeyA"] = new[] { "moveToBeginningOfParagraph:" },
        ["Control+KeyB"] = new[] { "moveBackward:" },
        ["Control+KeyD"] = new[] { "deleteForward:" },
        ["Control+KeyE"] = new[] { "moveToEndOfParagraph:" },
        ["Control+KeyF"] = new[] { "moveForward:" },
        ["Control+KeyH"] = new[] { "deleteBackward:" },
        ["Control+KeyK"] = new[] { "deleteToEndOfParagraph:" },
        ["Control+KeyL"] = new[] { "centerSelectionInVisibleArea:" },
        ["Control+KeyN"] = new[] { "moveDown:" },
        ["Control+KeyO"] = new[] { "insertNewlineIgnoringFieldEditor:", "moveBackward:" },
        ["Control+KeyP"] = new[] { "moveUp:" },
        ["Control+KeyT"] = new[] { "transpose:" },
        ["Control+KeyV"] = new[] { "pageDown:" },
        ["Control+KeyY"] = new[] { "yank:" },
        ["Control+Backspace"] = new[] { "deleteBackwardByDecomposingPreviousCharacter:" },
        ["Control+ArrowUp"] = new[] { "scrollPageUp:" },
        ["Control+ArrowDown"] = new[] { "scrollPageDown:" },
        ["Control+ArrowLeft"] = new[] { "moveToLeftEndOfLine:" },
        ["Control+ArrowRight"] = new[] { "moveToRightEndOfLine:" },
        ["Shift+Control+Enter"] = new[] { "insertLineBreak:" },
        ["Shift+Control+NumpadEnter"] = new[] { "insertLineBreak:" },
        ["Shift+Control+Tab"] = new[] { "selectPreviousKeyView:" },
        ["Shift+Control+Quote"] = new[] { "insertDoubleQuoteIgnoringSubstitution:" },
        ["Shift+Control+KeyA"] = new[] { "moveToBeginningOfParagraphAndModifySelection:" },
        ["Shift+Control+KeyB"] = new[] { "moveBackwardAndModifySelection:" },
        ["Shift+Control+KeyE"] = new[] { "moveToEndOfParagraphAndModifySelection:" },
        ["Shift+Control+KeyF"] = new[] { "moveForwardAndModifySelection:" },
        ["Shift+Control+KeyN"] = new[] { "moveDownAndModifySelection:" },
        ["Shift+Control+KeyP"] = new[] { "moveUpAndModifySelection:" },
        ["Shift+Control+KeyV"] = new[] { "pageDownAndModifySelection:" },
        ["Shift+Control+Backspace"] = new[] { "deleteBackwardByDecomposingPreviousCharacter:" },
        ["Shift+Control+ArrowUp"] = new[] { "scrollPageUp:" },
        ["Shift+Control+ArrowDown"] = new[] { "scrollPageDown:" },
        ["Shift+Control+ArrowLeft"] = new[] { "moveToLeftEndOfLineAndModifySelection:" },
        ["Shift+Control+ArrowRight"] = new[] { "moveToRightEndOfLineAndModifySelection:" },
        ["Alt+Backspace"] = new[] { "deleteWordBackward:" },
        ["Alt+Enter"] = new[] { "insertNewlineIgnoringFieldEditor:" },
        ["Alt+NumpadEnter"] = new[] { "insertNewlineIgnoringFieldEditor:" },
        ["Alt+Escape"] = new[] { "complete:" },
        ["Alt+ArrowUp"] = new[] { "moveBackward:", "moveToBeginningOfParagraph:" },
        ["Alt+ArrowDown"] = new[] { "moveForward:", "moveToEndOfParagraph:" },
        ["Alt+ArrowLeft"] = new[] { "moveWordLeft:" },
        ["Alt+ArrowRight"] = new[] { "moveWordRight:" },
        ["Alt+Delete"] = new[] { "deleteWordForward:" },
        ["Alt+PageUp"] = new[] { "pageUp:" },
        ["Alt+PageDown"] = new[] { "pageDown:" },
        ["Shift+Alt+Backspace"] = new[] { "deleteWordBackward:" },
        ["Shift+Alt+Enter"] = new[] { "insertNewlineIgnoringFieldEditor:" },
        ["Shift+Alt+NumpadEnter"] = new[] { "insertNewlineIgnoringFieldEditor:" },
        ["Shift+Alt+Escape"] = new[] { "complete:" },
        ["Shift+Alt+ArrowUp"] = new[] { "moveParagraphBackwardAndModifySelection:" },
        ["Shift+Alt+ArrowDown"] = new[] { "moveParagraphForwardAndModifySelection:" },
        ["Shift+Alt+ArrowLeft"] = new[] { "moveWordLeftAndModifySelection:" },
        ["Shift+Alt+ArrowRight"] = new[] { "moveWordRightAndModifySelection:" },
        ["Shift+Alt+Delete"] = new[] { "deleteWordForward:" },
        ["Shift+Alt+PageUp"] = new[] { "pageUp:" },
        ["Shift+Alt+PageDown"] = new[] { "pageDown:" },
        ["Control+Alt+KeyB"] = new[] { "moveWordBackward:" },
        ["Control+Alt+KeyF"] = new[] { "moveWordForward:" },
        ["Control+Alt+Backspace"] = new[] { "deleteWordBackward:" },
        ["Shift+Control+Alt+KeyB"] = new[] { "moveWordBackwardAndModifySelection:" },
        ["Shift+Control+Alt+KeyF"] = new[] { "moveWordForwardAndModifySelection:" },
        ["Shift+Control+Alt+Backspace"] = new[] { "deleteWordBackward:" },
        ["Meta+NumpadSubtract"] = new[] { "cancel:" },
        ["Meta+Backspace"] = new[] { "deleteToBeginningOfLine:" },
        ["Meta+ArrowUp"] = new[] { "moveToBeginningOfDocument:" },
        ["Meta+ArrowDown"] = new[] { "moveToEndOfDocument:" },
        ["Meta+ArrowLeft"] = new[] { "moveToLeftEndOfLine:" },
        ["Meta+ArrowRight"] = new[] { "moveToRightEndOfLine:" },
        ["Shift+Meta+NumpadSubtract"] = new[] { "cancel:" },
        ["Shift+Meta+Backspace"] = new[] { "deleteToBeginningOfLine:" },
        ["Shift+Meta+ArrowUp"] = new[] { "moveToBeginningOfDocumentAndModifySelection:" },
        ["Shift+Meta+ArrowDown"] = new[] { "moveToEndOfDocumentAndModifySelection:" },
        ["Shift+Meta+ArrowLeft"] = new[] { "moveToLeftEndOfLineAndModifySelection:" },
        ["Shift+Meta+ArrowRight"] = new[] { "moveToRightEndOfLineAndModifySelection:" },
        ["Meta+KeyA"] = new[] { "selectAll:" },
        ["Meta+KeyC"] = new[] { "copy:" },
        ["Meta+KeyX"] = new[] { "cut:" },
        ["Meta+KeyV"] = new[] { "paste:" },
        ["Meta+KeyZ"] = new[] { "undo:" },
        ["Shift+Meta+KeyZ"] = new[] { "redo:" },
    };
}
