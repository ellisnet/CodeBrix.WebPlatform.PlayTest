using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Protocols;
using CodeBrix.WebPlatform.PlayTest.Selectors;

namespace CodeBrix.WebPlatform.PlayTest.Engine;

/// <summary>The actions of <see cref="ILocator"/>, each with auto-waiting through <see cref="Actionability"/>.</summary>
internal sealed partial class LocatorImpl
{
    private static readonly HashSet<string> SetValueInputTypes = new HashSet<string>(StringComparer.Ordinal) { "color", "date", "time", "datetime-local", "month", "range", "week" };
    private static readonly HashSet<string> UnfillableInputTypes = new HashSet<string>(StringComparer.Ordinal) { "checkbox", "radio", "file", "button", "submit", "reset", "image", "hidden" };

    /// <inheritdoc/>
    public Task ClickAsync(LocatorClickOptions options = default)
        => ClickCoreAsync("locator.click", "click", options?.Button, options?.ClickCount ?? 1, options?.Delay, options?.Modifiers, options?.Position, options?.Steps,
            options?.Force == true, options?.Trial == true, options?.Scroll == ScrollMode.None, options?.Timeout);

    /// <inheritdoc/>
    public Task DblClickAsync(LocatorDblClickOptions options = default)
        => ClickCoreAsync("locator.dblclick", "dblclick", options?.Button, 2, options?.Delay, options?.Modifiers, options?.Position, options?.Steps,
            options?.Force == true, options?.Trial == true, options?.Scroll == ScrollMode.None, options?.Timeout);

    /// <inheritdoc/>
    public Task HoverAsync(LocatorHoverOptions options = default)
        => PageImpl.RunAsync("locator.hover", Display, async action =>
        {
            var pointer = new PointerOptions { Force = options?.Force == true, Trial = options?.Trial == true, Position = options?.Position, NoScroll = options?.Scroll == ScrollMode.None, WaitForEnabled = false };
            await Actionability.RunAsync(this, action, "hover", options?.Timeout, pointer.Trial, attempt => Actionability.PointerAsync(Backend, PageImpl, attempt, pointer, async (x, y) =>
            {
                var restore = await PageImpl.KeyboardImpl.EnsureModifiersAsync(Modifiers(options?.Modifiers), attempt.Token).ConfigureAwait(false);
                await PageImpl.MouseImpl.MoveCoreAsync(x, y, 1, attempt.Token).ConfigureAwait(false);
                await PageImpl.KeyboardImpl.EnsureModifiersAsync(restore, attempt.Token).ConfigureAwait(false);
            })).ConfigureAwait(false);
            return true;
        });

    /// <inheritdoc/>
    public Task TapAsync(LocatorTapOptions options = default)
        => PageImpl.RunAsync("locator.tap", Display, async action =>
        {
            TouchscreenImpl.RequireTouch(PageImpl);
            Backend.Capabilities.Require(Capability.TouchInput);
            var pointer = new PointerOptions { Force = options?.Force == true, Trial = options?.Trial == true, Position = options?.Position, NoScroll = options?.Scroll == ScrollMode.None };
            await Actionability.RunAsync(this, action, "tap", options?.Timeout, pointer.Trial, attempt => Actionability.PointerAsync(Backend, PageImpl, attempt, pointer, async (x, y) =>
            {
                var restore = await PageImpl.KeyboardImpl.EnsureModifiersAsync(Modifiers(options?.Modifiers), attempt.Token).ConfigureAwait(false);
                await PageImpl.TouchscreenImpl.TapCoreAsync(x, y, attempt.Token).ConfigureAwait(false);
                await PageImpl.KeyboardImpl.EnsureModifiersAsync(restore, attempt.Token).ConfigureAwait(false);
            })).ConfigureAwait(false);
            return true;
        });

    /// <inheritdoc/>
    public Task CheckAsync(LocatorCheckOptions options = default)
        => SetCheckedCoreAsync("locator.check", true, options?.Force == true, options?.Trial == true, options?.Position, options?.Scroll == ScrollMode.None, options?.Timeout);

    /// <inheritdoc/>
    public Task UncheckAsync(LocatorUncheckOptions options = default)
        => SetCheckedCoreAsync("locator.uncheck", false, options?.Force == true, options?.Trial == true, options?.Position, options?.Scroll == ScrollMode.None, options?.Timeout);

    /// <inheritdoc/>
    public Task SetCheckedAsync(bool checkedState, LocatorSetCheckedOptions options = default)
        => SetCheckedCoreAsync("locator.setChecked", checkedState, options?.Force == true, options?.Trial == true, options?.Position, options?.Scroll == ScrollMode.None, options?.Timeout);

    /// <inheritdoc/>
    public Task FillAsync(string value, LocatorFillOptions options = default)
    {
        ArgumentNullException.ThrowIfNull(value);
        return FillCoreAsync("locator.fill", value, options?.Force == true, options?.Timeout);
    }

    /// <inheritdoc/>
    public Task ClearAsync(LocatorClearOptions options = default) => FillCoreAsync("locator.clear", "", options?.Force == true, options?.Timeout);

    /// <inheritdoc/>
    public Task FocusAsync(LocatorFocusOptions options = default)
        => PageImpl.RunAsync("locator.focus", Display, async action =>
        {
            await Actionability.RunAsync(this, action, "focus", options?.Timeout, false, async attempt =>
            {
                await Backend.FocusAsync(attempt.Element, attempt.Token).ConfigureAwait(false);
                return AttemptResult.Finished;
            }).ConfigureAwait(false);
            return true;
        });

    /// <inheritdoc/>
    public Task PressAsync(string key, LocatorPressOptions options = default)
    {
        ArgumentNullException.ThrowIfNull(key);
        return PageImpl.RunAsync("locator.press", Display + " " + key, async action =>
        {
            await Actionability.RunAsync(this, action, "press", options?.Timeout, false, async attempt =>
            {
                await FocusIfNeededAsync(attempt).ConfigureAwait(false);
                await PageImpl.KeyboardImpl.PressCoreAsync(key, options?.Delay, attempt.Token).ConfigureAwait(false);
                return AttemptResult.Finished;
            }).ConfigureAwait(false);
            return true;
        });
    }

    /// <inheritdoc/>
    public Task PressSequentiallyAsync(string text, LocatorPressSequentiallyOptions options = default)
    {
        ArgumentNullException.ThrowIfNull(text);
        return PageImpl.RunAsync("locator.pressSequentially", Display, async action =>
        {
            await Actionability.RunAsync(this, action, "type", options?.Timeout, false, async attempt =>
            {
                await FocusIfNeededAsync(attempt).ConfigureAwait(false);
                await PageImpl.KeyboardImpl.TypeCoreAsync(text, options?.Delay, attempt.Token).ConfigureAwait(false);
                return AttemptResult.Finished;
            }).ConfigureAwait(false);
            return true;
        });
    }

    /// <inheritdoc/>
    public Task ScrollIntoViewIfNeededAsync(LocatorScrollIntoViewIfNeededOptions options = default)
        => PageImpl.RunAsync("locator.scrollIntoViewIfNeeded", Display, async action =>
        {
            await Actionability.RunAsync(this, action, "scroll into view", options?.Timeout, false, async attempt =>
            {
                var check = await Actionability.CheckStatesAsync(Backend, attempt, visible: true, enabled: false, stable: true, editable: false).ConfigureAwait(false);
                if (!check.Done)
                {
                    return check;
                }
                await Backend.ScrollIntoViewAsync(attempt.Element, attempt.Token).ConfigureAwait(false);
                return AttemptResult.Finished;
            }).ConfigureAwait(false);
            return true;
        });

    /// <inheritdoc/>
    public Task<IReadOnlyList<string>> SelectOptionAsync(string values, LocatorSelectOptionOptions options = default)
        => SelectCoreAsync(values == null ? Array.Empty<SelectOptionValue>() : new[] { new SelectOptionValue { Value = values } }, true, options?.Force == true, options?.Timeout);

    /// <inheritdoc/>
    public Task<IReadOnlyList<string>> SelectOptionAsync(IEnumerable<string> values, LocatorSelectOptionOptions options = default)
        => SelectCoreAsync((values ?? Array.Empty<string>()).Select(v => new SelectOptionValue { Value = v }).ToList(), true, options?.Force == true, options?.Timeout);

    /// <inheritdoc/>
    public Task<IReadOnlyList<string>> SelectOptionAsync(SelectOptionValue values, LocatorSelectOptionOptions options = default)
        => SelectCoreAsync(values == null ? Array.Empty<SelectOptionValue>() : new[] { values }, false, options?.Force == true, options?.Timeout);

    /// <inheritdoc/>
    public Task<IReadOnlyList<string>> SelectOptionAsync(IEnumerable<SelectOptionValue> values, LocatorSelectOptionOptions options = default)
        => SelectCoreAsync((values ?? Array.Empty<SelectOptionValue>()).ToList(), false, options?.Force == true, options?.Timeout);

    /// <inheritdoc/>
    public Task DragToAsync(ILocator target, LocatorDragToOptions options = default)
    {
        ArgumentNullException.ThrowIfNull(target);
        if (target is not LocatorImpl targetLocator)
        {
            throw new ArgumentException("The target must be a locator of this library.", nameof(target));
        }
        if (!ReferenceEquals(targetLocator.PageImpl, PageImpl))
        {
            throw new PlayTestException("The target locator of a drag must belong to the same page.");
        }
        return DragCoreAsync("locator.dragTo", targetLocator, ToPosition(options?.SourcePosition?.X, options?.SourcePosition?.Y), ToPosition(options?.TargetPosition?.X, options?.TargetPosition?.Y), options?.Steps, options?.Force == true, options?.Trial == true,
            options?.Scroll == ScrollMode.None, options?.Timeout);
    }

    // ------------------------------------------------------------------ shared action bodies

    /// <summary>A click with the familiar options (also the body of the page's selector shortcut).</summary>
    internal Task ClickCoreAsync(string name, string actionName, MouseButton? button, int clickCount, float? delay, IEnumerable<KeyboardModifier> modifiers, Position position,
                                 int? steps, bool force, bool trial, bool noScroll, float? timeout)
        => PageImpl.RunAsync(name, Display, async action =>
        {
            var pointer = new PointerOptions { Force = force, Trial = trial, Position = position, NoScroll = noScroll };
            string buttonName = button == MouseButton.Right ? "right" : button == MouseButton.Middle ? "middle" : "left";
            await Actionability.RunAsync(this, action, actionName, timeout, trial, attempt => Actionability.PointerAsync(Backend, PageImpl, attempt, pointer, async (x, y) =>
            {
                var restore = await PageImpl.KeyboardImpl.EnsureModifiersAsync(Modifiers(modifiers), attempt.Token).ConfigureAwait(false);
                await PageImpl.MouseImpl.ClickCoreAsync(x, y, buttonName, clickCount, delay, steps, attempt.Token).ConfigureAwait(false);
                await PageImpl.KeyboardImpl.EnsureModifiersAsync(restore, attempt.Token).ConfigureAwait(false);
            })).ConfigureAwait(false);
            return true;
        });

    /// <summary>Check, uncheck or set: done at once when the state is already right; otherwise a click, and the state must have changed.</summary>
    internal Task SetCheckedCoreAsync(string name, bool wanted, bool force, bool trial, Position position, bool noScroll, float? timeout)
        => PageImpl.RunAsync(name, Display, async action =>
        {
            var pointer = new PointerOptions { Force = force, Trial = trial, Position = position, NoScroll = noScroll };
            await Actionability.RunAsync(this, action, wanted ? "check" : "uncheck", timeout, trial, async attempt =>
            {
                var state = await CheckedStateAsync(attempt.Resolution, attempt.Element.Node, allowMixed: false, attempt.Token).ConfigureAwait(false);
                if (state == (wanted ? "true" : "false"))
                {
                    attempt.Action.Step("  already " + (wanted ? "checked" : "unchecked"));
                    return AttemptResult.Finished;
                }
                var clicked = await Actionability.PointerAsync(Backend, PageImpl, attempt, pointer, (x, y) => PageImpl.MouseImpl.ClickCoreAsync(x, y, "left", 1, null, null, attempt.Token)).ConfigureAwait(false);
                if (!clicked.Done || trial)
                {
                    return clicked;
                }
                var after = await ResolveAsync(attempt.Token).ConfigureAwait(false);
                var node = Single(after) ?? attempt.Element.Node;
                if (await CheckedStateAsync(after, node, allowMixed: false, attempt.Token).ConfigureAwait(false) != (wanted ? "true" : "false"))
                {
                    throw new PlayTestException("Clicking the checkbox did not change its state: " + node.Describe());
                }
                return AttemptResult.Finished;
            }).ConfigureAwait(false);
            return true;
        });

    /// <summary>Fill (and clear): waits for a visible, enabled, editable field, then replaces its text.</summary>
    internal Task FillCoreAsync(string name, string value, bool force, float? timeout)
        => PageImpl.RunAsync(name, Display, async action =>
        {
            await Actionability.RunAsync(this, action, "fill", timeout, false, async attempt =>
            {
                var snapshot = attempt.Resolution.Snapshot;
                var target = Retarget(snapshot, attempt.Element.Node);
                var element = Element(target);
                if (!force)
                {
                    attempt.Action.Step("  waiting for element to be visible, enabled and editable");
                    var check = await Actionability.CheckStatesAsync(Backend, new Attempt { Resolution = attempt.Resolution, Element = element, Number = attempt.Number, Token = attempt.Token, Action = attempt.Action },
                        visible: true, enabled: true, stable: false, editable: true).ConfigureAwait(false);
                    if (!check.Done)
                    {
                        return check;
                    }
                }
                var tag = target.TagName;
                if (tag == "INPUT")
                {
                    var type = AriaRules.InputType(target);
                    if (UnfillableInputTypes.Contains(type))
                    {
                        throw new PlayTestException("Input of type \"" + type + "\" cannot be filled: " + target.Describe());
                    }
                    if (type == "number" && value.Trim().Length > 0 && !double.TryParse(value.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out _))
                    {
                        throw new PlayTestException("Cannot type text into input[type=number]: \"" + value + "\"");
                    }
                    if (SetValueInputTypes.Contains(type))
                    {
                        var trimmed = value.Trim();
                        await Backend.FocusAsync(element, attempt.Token).ConfigureAwait(false);
                        var result = await Backend.SetInputValueAsync(element, trimmed, attempt.Token).ConfigureAwait(false);
                        if (!string.Equals(result, trimmed, StringComparison.Ordinal))
                        {
                            throw new PlayTestException("Malformed value \"" + value + "\" for an input of type \"" + type + "\" (it holds \"" + result + "\").");
                        }
                        return AttemptResult.Finished;
                    }
                }
                else if (tag != "TEXTAREA" && !AriaRules.IsContentEditable(target))
                {
                    throw new PlayTestException("Element is not an <input>, <textarea> or [contenteditable] element: " + target.Describe());
                }
                await Backend.FocusAsync(element, attempt.Token).ConfigureAwait(false);
                // The field's text is selected with the platform's select-all shortcut (real keys), then replaced.
                await PageImpl.KeyboardImpl.PressCoreAsync("ControlOrMeta+a", null, attempt.Token).ConfigureAwait(false);
                if (value.Length == 0)
                {
                    await PageImpl.KeyboardImpl.PressCoreAsync("Delete", null, attempt.Token).ConfigureAwait(false);
                }
                else
                {
                    await Backend.InsertTextAsync(PageImpl.BackendPage, value, attempt.Token).ConfigureAwait(false);
                }
                return AttemptResult.Finished;
            }).ConfigureAwait(false);
            return true;
        });

    /// <summary>Choosing options: waits for a visible, enabled select holding every option asked for, then chooses them.</summary>
    internal Task<IReadOnlyList<string>> SelectCoreAsync(IReadOnlyList<SelectOptionValue> wanted, bool valueOrLabel, bool force, float? timeout)
        => PageImpl.RunAsync("locator.selectOption", Display, async action =>
        {
            IReadOnlyList<string> chosen = Array.Empty<string>();
            await Actionability.RunAsync(this, action, "select option", timeout, false, async attempt =>
            {
                var snapshot = attempt.Resolution.Snapshot;
                var select = Retarget(snapshot, attempt.Element.Node);
                if (select.TagName != "SELECT")
                {
                    throw new PlayTestException("Element is not a <select> element: " + select.Describe());
                }
                var element = Element(select);
                if (!force)
                {
                    attempt.Action.Step("  waiting for element to be visible and enabled");
                    var check = await Actionability.CheckStatesAsync(Backend, new Attempt { Resolution = attempt.Resolution, Element = element, Number = attempt.Number, Token = attempt.Token, Action = attempt.Action },
                        visible: true, enabled: true, stable: false, editable: false).ConfigureAwait(false);
                    if (!check.Done)
                    {
                        return check;
                    }
                }
                var options = select.DescendantElements().Where(e => e.TagName == "OPTION").ToList();
                var values = new List<string>();
                foreach (var request in wanted)
                {
                    int index = options.FindIndex(o => OptionMatches(o, options.IndexOf(o), request, valueOrLabel));
                    if (index < 0)
                    {
                        return AttemptResult.Retry("did not find some options");
                    }
                    if (AriaRules.Disabled(snapshot, options[index]))
                    {
                        return AttemptResult.Retry("option being selected is not enabled");
                    }
                    values.Add(OptionValue(options[index]));
                    if (!select.HasAttribute("multiple"))
                    {
                        break;
                    }
                }
                chosen = await Backend.SelectOptionsAsync(element, values, attempt.Token).ConfigureAwait(false);
                return AttemptResult.Finished;
            }).ConfigureAwait(false);
            return chosen;
        });

    /// <summary>A drag: press on the source (at its position), move to the target (in steps) and release there.</summary>
    internal Task DragCoreAsync(string name, LocatorImpl target, Position sourcePosition, Position targetPosition, int? steps, bool force, bool trial, bool noScroll, float? timeout)
        => PageImpl.RunAsync(name, Display + " to " + target.Display, async action =>
        {
            bool html5 = Backend.Capabilities.Supports(Capability.Html5DragAndDrop);
            var down = new PointerOptions { Force = force, Trial = trial, Position = sourcePosition, NoScroll = noScroll, WaitForEnabled = false };
            await Actionability.RunAsync(this, action, "move and down", timeout, trial, attempt =>
            {
                // HTML5 drag and drop never completes in a browser without it; a pointer-event drag works. Checked on
                // the RESOLVED source (it may appear only after the call began), before anything is pressed.
                if (!html5 && IsHtml5Draggable(attempt.Element.Node))
                {
                    Backend.Capabilities.Require(Capability.Html5DragAndDrop);
                }
                return Actionability.PointerAsync(Backend, PageImpl, attempt, down, async (x, y) =>
                {
                    await PageImpl.MouseImpl.MoveCoreAsync(x, y, 1, attempt.Token).ConfigureAwait(false);
                    await PageImpl.MouseImpl.DownCoreAsync("left", 1, attempt.Token).ConfigureAwait(false);
                });
            }).ConfigureAwait(false);
            var up = new PointerOptions { Force = force, Trial = trial, Position = targetPosition, NoScroll = noScroll, WaitForEnabled = false };
            await Actionability.RunAsync(target, action, "move and up", timeout, trial, attempt => Actionability.PointerAsync(Backend, PageImpl, attempt, up, async (x, y) =>
            {
                await PageImpl.MouseImpl.MoveCoreAsync(x, y, steps ?? 1, attempt.Token).ConfigureAwait(false);
                await PageImpl.MouseImpl.UpCoreAsync("left", 1, attempt.Token).ConfigureAwait(false);
            })).ConfigureAwait(false);
            return true;
        });

    /// <summary>A position from coordinates, or null when not given.</summary>
    internal static Position ToPosition(float? x, float? y) => x == null || y == null ? null : new Position { X = x.Value, Y = y.Value };

    private async Task FocusIfNeededAsync(Attempt attempt)
    {
        if (!await Backend.IsFocusedAsync(attempt.Element, attempt.Token).ConfigureAwait(false))
        {
            await Backend.FocusAsync(attempt.Element, attempt.Token).ConfigureAwait(false);
        }
    }

    private static IEnumerable<string> Modifiers(IEnumerable<KeyboardModifier> modifiers)
        => (modifiers ?? Array.Empty<KeyboardModifier>()).Select(m => m == KeyboardModifier.ControlOrMeta ? "ControlOrMeta" : m.ToString());

    private static bool IsHtml5Draggable(DomNode node)
    {
        for (var current = node; current != null && current.IsElement; current = current.ParentElementOrHost)
        {
            var draggable = current.GetAttribute("draggable");
            if (draggable != null)
            {
                return draggable.Equals("true", StringComparison.OrdinalIgnoreCase);
            }
            if ((current.TagName == "A" && current.HasAttribute("href")) || current.TagName == "IMG")
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>An option's value: its value attribute, else its text with whitespace stripped and collapsed.</summary>
    internal static string OptionValue(DomNode option) => option.GetAttribute("value") ?? TextRules.NormalizeWhiteSpace(TextContent(option));

    private static string OptionLabel(DomNode option) => option.GetAttribute("label") ?? TextRules.NormalizeWhiteSpace(TextContent(option));

    private static bool OptionMatches(DomNode option, int index, SelectOptionValue request, bool valueOrLabel)
    {
        if (valueOrLabel)
        {
            return OptionValue(option) == request.Value || OptionLabel(option) == request.Value;
        }
        if (request.Value != null && OptionValue(option) != request.Value)
        {
            return false;
        }
        if (request.Label != null && OptionLabel(option) != request.Label)
        {
            return false;
        }
        if (request.Index != null && index != request.Index.Value)
        {
            return false;
        }
        return request.Value != null || request.Label != null || request.Index != null;
    }
}
