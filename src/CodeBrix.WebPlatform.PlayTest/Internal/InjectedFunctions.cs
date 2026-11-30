// =====================================================================================================================
// THE INJECTED-FUNCTION CATALOGUE: EVERY PIECE OF JAVASCRIPT OF THE LIBRARY'S OWN THAT IS EVER SENT TO A PAGE.
//
// EVERY FUNCTION IN THIS FILE IS A DRAFT AWAITING JEREMY'S APPROVAL BY NAME. NOTHING MAY BE ADDED TO THIS FILE, AND
// NO FUNCTION IN IT MAY BE CHANGED, WITHOUT HIS APPROVAL BY NAME. NO OTHER FILE MAY BUILD OR SEND SCRIPT: the back
// ends send these entries through ONE method each (ChromiumBackend.CallCatalogueAsync, BiDiBackend.CallCatalogueAsync),
// as the function declaration of Runtime.callFunctionOn / script.callFunction, in an isolated world (Chromium) or a
// sandbox realm (Firefox), never by evaluating text assembled at run time. The developer's own EvaluateAsync text is a
// separate, clearly named path (IBrowserBackend.EvaluateAsync / EvaluateOnElementsAsync) and is not library script.
// The suite's catalogue guard (tests: Internal/InjectedFunctionsTests) fails if any other script text is sent.
// =====================================================================================================================

using System;
using System.Collections.Generic;

namespace CodeBrix.WebPlatform.PlayTest.Internal;

/// <summary>The functions of the catalogue, by name.</summary>
internal enum CatalogueFunction
{
    /// <summary><c>elementBox</c>.</summary>
    ElementBox,

    /// <summary><c>computedStyle</c>.</summary>
    ComputedStyle,

    /// <summary><c>hitTest</c>.</summary>
    HitTest,

    /// <summary><c>elementText</c>.</summary>
    ElementText,

    /// <summary><c>elementState</c>.</summary>
    ElementState,

    /// <summary><c>scrollIntoView</c>.</summary>
    ScrollIntoView,

    /// <summary><c>focusElement</c>.</summary>
    FocusElement,

    /// <summary><c>selectOptions</c>.</summary>
    SelectOptions,

    /// <summary><c>setInputValue</c> (an addition beyond the eleven drafted in phase 1).</summary>
    SetInputValue,

    /// <summary><c>insertText</c> (an addition beyond the eleven drafted in phase 1).</summary>
    InsertText,

    /// <summary><c>elementArray</c> (an addition beyond the eleven drafted in phase 1).</summary>
    ElementArray,

    /// <summary><c>readLocalStorage</c> (one of the eleven drafted in phase 1).</summary>
    ReadLocalStorage,

    /// <summary><c>writeLocalStorage</c> (one of the eleven drafted in phase 1).</summary>
    WriteLocalStorage,

    /// <summary><c>webGpuInfo</c> (one of the eleven drafted in phase 1; added in phase 7).</summary>
    WebGpuInfo,
}

/// <summary>Which back ends use a catalogue function.</summary>
[Flags]
internal enum CatalogueBackEnds
{
    /// <summary>Chrome and Edge (the Chromium protocol).</summary>
    Chromium = 1,

    /// <summary>Firefox (WebDriver BiDi).</summary>
    Firefox = 2,
}

/// <summary>Where a catalogue function runs.</summary>
internal enum CatalogueWorld
{
    /// <summary>An isolated world (Chromium) or sandbox realm (Firefox): the page's own globals are untouched and unseen.</summary>
    Isolated,

    /// <summary>The page's main world: only for a value that must be handed on to the developer's own function.</summary>
    Main,
}

/// <summary>One catalogue entry: its name, what it returns, who uses it, why the protocol cannot answer, and its code.</summary>
internal sealed class CatalogueEntry
{
    /// <summary>The name the owner approves the function by.</summary>
    public string Name { get; init; }

    /// <summary>What the function returns.</summary>
    public string Returns { get; init; }

    /// <summary>Which back ends send it.</summary>
    public CatalogueBackEnds BackEnds { get; init; }

    /// <summary>Where it runs.</summary>
    public CatalogueWorld World { get; init; }

    /// <summary>Why the browser's protocol alone cannot answer.</summary>
    public string Why { get; init; }

    /// <summary>The function's code, exactly as sent. An element argument always comes first.</summary>
    public string Code { get; init; }

    /// <summary>True when the first argument is an element.</summary>
    public bool TakesElement { get; init; } = true;
}

/// <summary>
/// The catalogue itself (the file header states the approval rule every entry is under). Each entry's code is as
/// small as the job allows; anything the protocol can answer is answered by the protocol instead.
/// </summary>
internal static class InjectedFunctions
{
    private static readonly Dictionary<CatalogueFunction, CatalogueEntry> Entries = new Dictionary<CatalogueFunction, CatalogueEntry>
    {
        [CatalogueFunction.ElementBox] = new CatalogueEntry
        {
            Name = "elementBox",
            Returns = "[x, y, width, height, [[x, y, width, height] per line box]] in viewport CSS pixels",
            BackEnds = CatalogueBackEnds.Firefox,
            Why = "WebDriver BiDi has no command for an element's box or quads (Chromium: DOM.getContentQuads)",
            Code = "(e) => { const r = e.getBoundingClientRect(); return [r.x, r.y, r.width, r.height, Array.from(e.getClientRects(), c => [c.x, c.y, c.width, c.height])]; }",
        },
        [CatalogueFunction.ComputedStyle] = new CatalogueEntry
        {
            Name = "computedStyle",
            Returns = "the computed values of the named CSS properties of the element (or of its pseudo-element '::before' / '::after'), in order",
            BackEnds = CatalogueBackEnds.Firefox,
            Why = "WebDriver BiDi has no CSS module (Chromium: CSS.getComputedStyleForNode)",
            Code = "(e, names, pseudo) => { const s = getComputedStyle(e, pseudo); return names.map(n => s.getPropertyValue(n)); }",
        },
        [CatalogueFunction.HitTest] = new CatalogueEntry
        {
            Name = "hitTest",
            Returns = "null when the point lands on the element or inside it, otherwise the element that receives it",
            BackEnds = CatalogueBackEnds.Firefox,
            Why = "WebDriver BiDi has no hit test, and input.performActions does not check what covers the target (Chromium: DOM.getNodeForLocation)",
            Code = "(e, x, y) => { const root = e.getRootNode(); const h = (root.elementFromPoint ? root : document).elementFromPoint(x, y); return h === e || e.contains(h) ? null : h; }",
        },
        [CatalogueFunction.ElementText] = new CatalogueEntry
        {
            Name = "elementText",
            Returns = "the element's innerText or innerHTML (kind 'innerText' or 'innerHTML')",
            BackEnds = CatalogueBackEnds.Firefox,
            Why = "BiDi node serialisation carries text nodes (textContent is built from them in C#) but neither the rendered text nor the browser's own HTML serialisation (Chromium: DOMSnapshot layout text, DOM.getOuterHTML)",
            Code = "(e, kind) => kind === 'innerText' ? e.innerText : e.innerHTML",
        },
        [CatalogueFunction.ElementState] = new CatalogueEntry
        {
            Name = "elementState",
            Returns = "{ value, checked, indeterminate, selected: [values] or null, focused }",
            BackEnds = CatalogueBackEnds.Firefox,
            Why = "BiDi node serialisation gives attribute values only, never the live value, checked, indeterminate, selected or focus state (Chromium: Runtime.getProperties and the accessibility tree); disabled and read-only come from attributes in C#",
            Code = "(e) => ({ value: e.value, checked: e.checked, indeterminate: e.indeterminate, selected: e.selectedOptions ? Array.from(e.selectedOptions, o => o.value) : null, focused: e.getRootNode().activeElement === e })",
        },
        [CatalogueFunction.ScrollIntoView] = new CatalogueEntry
        {
            Name = "scrollIntoView",
            Returns = "nothing",
            BackEnds = CatalogueBackEnds.Firefox,
            Why = "WebDriver BiDi has no scroll command, and pointer actions at an element outside the viewport fail (Chromium: DOM.scrollIntoViewIfNeeded)",
            Code = "(e) => e.scrollIntoView({ block: 'center', inline: 'center', behavior: 'instant' })",
        },
        [CatalogueFunction.FocusElement] = new CatalogueEntry
        {
            Name = "focusElement",
            Returns = "nothing",
            BackEnds = CatalogueBackEnds.Firefox,
            Why = "WebDriver BiDi has no focus command (Chromium: DOM.focus)",
            Code = "(e) => e.focus()",
        },
        [CatalogueFunction.SelectOptions] = new CatalogueEntry
        {
            Name = "selectOptions",
            Returns = "the values of the options now chosen",
            BackEnds = CatalogueBackEnds.Chromium | CatalogueBackEnds.Firefox,
            Why = "a select's option list is browser interface outside the page that neither protocol's input reaches, and choosing several options of a multiple list has no keyboard route",
            Code = "(e, values) => { for (const o of e.options) o.selected = values.includes(o.value); e.dispatchEvent(new Event('input', { bubbles: true })); e.dispatchEvent(new Event('change', { bubbles: true })); return Array.from(e.selectedOptions, o => o.value); }",
        },
        [CatalogueFunction.SetInputValue] = new CatalogueEntry
        {
            Name = "setInputValue",
            Returns = "the value the input holds afterwards (the browser drops a malformed one)",
            BackEnds = CatalogueBackEnds.Chromium | CatalogueBackEnds.Firefox,
            Why = "FillAsync on date, time, month, week, local date-time, colour and range inputs: these controls take no inserted text and their pickers are browser interface outside the page; and (Chromium) SetInputFilesAsync with no files, because DOM.setFileInputFiles with an empty list leaves a file input unchanged",
            Code = "(e, value) => { e.value = value; e.dispatchEvent(new Event('input', { bubbles: true })); e.dispatchEvent(new Event('change', { bubbles: true })); return e.value; }",
        },
        [CatalogueFunction.InsertText] = new CatalogueEntry
        {
            Name = "insertText",
            Returns = "true when the browser inserted the text into the focused field",
            BackEnds = CatalogueBackEnds.Firefox,
            Why = "WebDriver BiDi has no command that inserts text without key events (Chromium: Input.insertText); FillAsync and Keyboard.InsertTextAsync need one",
            Code = "(text) => document.execCommand('insertText', false, text)",
            TakesElement = false,
        },
        [CatalogueFunction.ElementArray] = new CatalogueEntry
        {
            Name = "elementArray",
            Returns = "an array of the elements passed (kept as a reference in the page, never serialised)",
            BackEnds = CatalogueBackEnds.Chromium,
            World = CatalogueWorld.Main,
            Why = "EvaluateAllAsync hands the developer's function ONE array of the matched elements; the Chromium protocol can pass each element by reference but cannot build an array of references (WebDriver BiDi can, so Firefox needs no script)",
            Code = "(...elements) => elements",
        },
        [CatalogueFunction.ReadLocalStorage] = new CatalogueEntry
        {
            Name = "readLocalStorage",
            Returns = "the localStorage items of the document's origin, as [key, value] pairs",
            BackEnds = CatalogueBackEnds.Firefox,
            Why = "WebDriver BiDi's storage module reads and writes cookies only; no command reads localStorage (Chromium: DOMStorage.getDOMStorageItems); StorageStateAsync needs it",
            Code = "() => Object.entries(localStorage)",
            TakesElement = false,
        },
        [CatalogueFunction.WriteLocalStorage] = new CatalogueEntry
        {
            Name = "writeLocalStorage",
            Returns = "nothing (the origin's localStorage then holds exactly the items given)",
            BackEnds = CatalogueBackEnds.Firefox,
            Why = "WebDriver BiDi's storage module reads and writes cookies only; no command writes or clears localStorage (Chromium: DOMStorage.clear / setDOMStorageItem); a saved state's localStorage is restored with it, replacing what the origin held",
            Code = "(items) => { localStorage.clear(); for (const [k, v] of items) localStorage.setItem(k, v); }",
            TakesElement = false,
        },
        [CatalogueFunction.WebGpuInfo] = new CatalogueEntry
        {
            Name = "webGpuInfo",
            Returns = "null when the page has no WebGPU interface, 'no-adapter' when the browser gives it no adapter, else the adapter's [vendor, architecture, device, description]",
            BackEnds = CatalogueBackEnds.Chromium | CatalogueBackEnds.Firefox,
            Why = "neither protocol says whether a page is given a WebGPU adapter (Chromium's SystemInfo.getInfo reports the browser's feature status and the GPU, not the adapter a page gets; WebDriver BiDi has nothing); PlayTestApplication.WebGpu needs it. Sent only in PlayTest's own probe tab, which shows an empty document of the application's origin served by PlayTest, once per launched browser",
            Code = "async () => { if (!('gpu' in navigator)) return null; const a = await navigator.gpu.requestAdapter(); return a ? [a.info.vendor, a.info.architecture, a.info.device, a.info.description] : 'no-adapter'; }",
            TakesElement = false,
        },
    };

    /// <summary>Every entry.</summary>
    public static IReadOnlyCollection<CatalogueEntry> All => Entries.Values;

    /// <summary>An entry by name.</summary>
    /// <param name="function">The function.</param>
    /// <returns>The entry.</returns>
    public static CatalogueEntry Get(CatalogueFunction function) => Entries[function];
}
