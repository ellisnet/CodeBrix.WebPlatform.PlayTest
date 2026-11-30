using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Selectors;

namespace CodeBrix.WebPlatform.PlayTest.Engine;

/// <summary>
/// The locator half of <see cref="IPage"/> (phase 4): the GetBy... locators, the keyboard, mouse and touch screen,
/// the page's selector-string shortcuts (CSS only; the first match unless the context or the call asks for strict
/// selectors) and the page's markup.
/// </summary>
internal sealed partial class PageImpl
{
    /// <summary>The page's keyboard.</summary>
    internal KeyboardImpl KeyboardImpl { get; }

    /// <summary>The page's mouse.</summary>
    internal MouseImpl MouseImpl { get; }

    /// <summary>The page's touch screen.</summary>
    internal TouchscreenImpl TouchscreenImpl { get; }

    /// <summary>The attribute GetByTestId matches for locators created now.</summary>
    internal string TestIdAttribute => ((SelectorsImpl)ContextImpl.BrowserImpl.PlayTest.Selectors).TestIdAttribute;

    /// <inheritdoc/>
    public IKeyboard Keyboard => KeyboardImpl;

    /// <inheritdoc/>
    public IMouse Mouse => MouseImpl;

    /// <inheritdoc/>
    public ITouchscreen Touchscreen => TouchscreenImpl;

    /// <inheritdoc/>
    public ILocator Locator(string selector, PageLocatorOptions options = default)
    {
        var query = LocatorQuery.Root.Then(LocatorSteps.Css(selector));
        if (options != null)
        {
            query = LocatorSteps.Filters(query, this, options.HasText ?? options.HasTextString, options.HasTextRegex, options.HasNotText ?? options.HasNotTextString,
                options.HasNotTextRegex, options.Has, options.HasNot, null);
        }
        return new LocatorImpl(this, query);
    }

    /// <inheritdoc/>
    public ILocator GetByRole(AriaRole role, PageGetByRoleOptions options = default)
        => Root(LocatorSteps.Role(role, options?.Name ?? options?.NameString, options?.NameRegex, options?.Exact, options?.Description ?? options?.DescriptionString,
            options?.DescriptionRegex, options?.Checked, options?.Disabled, options?.Expanded, options?.IncludeHidden, options?.Level, options?.Pressed, options?.Selected));

    /// <inheritdoc/>
    public ILocator GetByText(string text, PageGetByTextOptions options = default) => Root(LocatorSteps.Text(text, null, options?.Exact));

    /// <inheritdoc/>
    public ILocator GetByText(Regex text, PageGetByTextOptions options = default) => Root(LocatorSteps.Text(null, text, null));

    /// <inheritdoc/>
    public ILocator GetByLabel(string text, PageGetByLabelOptions options = default) => Root(LocatorSteps.Label(text, null, options?.Exact));

    /// <inheritdoc/>
    public ILocator GetByLabel(Regex text, PageGetByLabelOptions options = default) => Root(LocatorSteps.Label(null, text, null));

    /// <inheritdoc/>
    public ILocator GetByPlaceholder(string text, PageGetByPlaceholderOptions options = default) => Root(LocatorSteps.Attribute("GetByPlaceholder", "placeholder", text, null, options?.Exact));

    /// <inheritdoc/>
    public ILocator GetByPlaceholder(Regex text, PageGetByPlaceholderOptions options = default) => Root(LocatorSteps.Attribute("GetByPlaceholder", "placeholder", null, text, null));

    /// <inheritdoc/>
    public ILocator GetByAltText(string text, PageGetByAltTextOptions options = default) => Root(LocatorSteps.Attribute("GetByAltText", "alt", text, null, options?.Exact));

    /// <inheritdoc/>
    public ILocator GetByAltText(Regex text, PageGetByAltTextOptions options = default) => Root(LocatorSteps.Attribute("GetByAltText", "alt", null, text, null));

    /// <inheritdoc/>
    public ILocator GetByTitle(string text, PageGetByTitleOptions options = default) => Root(LocatorSteps.Attribute("GetByTitle", "title", text, null, options?.Exact));

    /// <inheritdoc/>
    public ILocator GetByTitle(Regex text, PageGetByTitleOptions options = default) => Root(LocatorSteps.Attribute("GetByTitle", "title", null, text, null));

    /// <inheritdoc/>
    public ILocator GetByTestId(string testId) => Root(LocatorSteps.TestId(TestIdAttribute, testId, null));

    /// <inheritdoc/>
    public ILocator GetByTestId(Regex testId) => Root(LocatorSteps.TestId(TestIdAttribute, null, testId));

    /// <inheritdoc/>
    public Task<string> ContentAsync(PageContentOptions options = default)
        => RunAsync("page.content", null, action => Backend.GetContentAsync(BackendPage, CancellationToken.None));

    // ------------------------------------------------------------------ the selector-string shortcuts

    /// <inheritdoc/>
    public Task ClickAsync(string selector, PageClickOptions options = default)
        => Shortcut(selector, options?.Strict).ClickCoreAsync("page.click", "click", options?.Button, options?.ClickCount ?? 1, options?.Delay, options?.Modifiers, options?.Position,
            null, options?.Force == true, options?.Trial == true, options?.Scroll == ScrollMode.None, options?.Timeout);

    /// <inheritdoc/>
    public Task DblClickAsync(string selector, PageDblClickOptions options = default)
        => Shortcut(selector, options?.Strict).ClickCoreAsync("page.dblclick", "dblclick", options?.Button, 2, options?.Delay, options?.Modifiers, options?.Position,
            null, options?.Force == true, options?.Trial == true, options?.Scroll == ScrollMode.None, options?.Timeout);

    /// <inheritdoc/>
    public Task CheckAsync(string selector, PageCheckOptions options = default)
        => Shortcut(selector, options?.Strict).SetCheckedCoreAsync("page.check", true, options?.Force == true, options?.Trial == true, options?.Position, options?.Scroll == ScrollMode.None, options?.Timeout);

    /// <inheritdoc/>
    public Task UncheckAsync(string selector, PageUncheckOptions options = default)
        => Shortcut(selector, options?.Strict).SetCheckedCoreAsync("page.uncheck", false, options?.Force == true, options?.Trial == true, options?.Position, options?.Scroll == ScrollMode.None, options?.Timeout);

    /// <inheritdoc/>
    public Task SetCheckedAsync(string selector, bool checkedState, PageSetCheckedOptions options = default)
        => Shortcut(selector, options?.Strict).SetCheckedCoreAsync("page.setChecked", checkedState, options?.Force == true, options?.Trial == true, options?.Position, options?.Scroll == ScrollMode.None, options?.Timeout);

    /// <inheritdoc/>
    public Task FillAsync(string selector, string value, PageFillOptions options = default)
    {
        ArgumentNullException.ThrowIfNull(value);
        return Shortcut(selector, options?.Strict).FillCoreAsync("page.fill", value, options?.Force == true, options?.Timeout);
    }

    /// <inheritdoc/>
    public Task FocusAsync(string selector, PageFocusOptions options = default)
        => Shortcut(selector, options?.Strict).FocusAsync(new LocatorFocusOptions { Timeout = options?.Timeout });

    /// <inheritdoc/>
    public Task HoverAsync(string selector, PageHoverOptions options = default)
        => Shortcut(selector, options?.Strict).HoverAsync(new LocatorHoverOptions
        {
            Force = options?.Force, Modifiers = options?.Modifiers, Position = options?.Position, Scroll = options?.Scroll, Timeout = options?.Timeout, Trial = options?.Trial,
        });

    /// <inheritdoc/>
    public Task TapAsync(string selector, PageTapOptions options = default)
        => Shortcut(selector, options?.Strict).TapAsync(new LocatorTapOptions
        {
            Force = options?.Force, Modifiers = options?.Modifiers, Position = options?.Position, Scroll = options?.Scroll, Timeout = options?.Timeout, Trial = options?.Trial,
        });

    /// <inheritdoc/>
    public Task PressAsync(string selector, string key, PagePressOptions options = default)
        => Shortcut(selector, options?.Strict).PressAsync(key, new LocatorPressOptions { Delay = options?.Delay, Timeout = options?.Timeout });

    /// <inheritdoc/>
    public Task<IReadOnlyList<string>> SelectOptionAsync(string selector, string values, PageSelectOptionOptions options = default)
        => Shortcut(selector, options?.Strict).SelectOptionAsync(values, Select(options));

    /// <inheritdoc/>
    public Task<IReadOnlyList<string>> SelectOptionAsync(string selector, IEnumerable<string> values, PageSelectOptionOptions options = default)
        => Shortcut(selector, options?.Strict).SelectOptionAsync(values, Select(options));

    /// <inheritdoc/>
    public Task<IReadOnlyList<string>> SelectOptionAsync(string selector, SelectOptionValue values, PageSelectOptionOptions options = default)
        => Shortcut(selector, options?.Strict).SelectOptionAsync(values, Select(options));

    /// <inheritdoc/>
    public Task<IReadOnlyList<string>> SelectOptionAsync(string selector, IEnumerable<SelectOptionValue> values, PageSelectOptionOptions options = default)
        => Shortcut(selector, options?.Strict).SelectOptionAsync(values, Select(options));

    /// <inheritdoc/>
    public Task DragAndDropAsync(string source, string target, PageDragAndDropOptions options = default)
    {
        var from = Shortcut(source, options?.Strict);
        var to = Shortcut(target, options?.Strict);
        return from.DragCoreAsync("page.dragAndDrop", to, LocatorImpl.ToPosition(options?.SourcePosition?.X, options?.SourcePosition?.Y), LocatorImpl.ToPosition(options?.TargetPosition?.X, options?.TargetPosition?.Y), options?.Steps, options?.Force == true, options?.Trial == true,
            options?.Scroll == ScrollMode.None, options?.Timeout);
    }

    /// <inheritdoc/>
    public Task<string> TextContentAsync(string selector, PageTextContentOptions options = default)
        => Shortcut(selector, options?.Strict).TextContentAsync(new LocatorTextContentOptions { Timeout = options?.Timeout });

    /// <inheritdoc/>
    public Task<string> InnerTextAsync(string selector, PageInnerTextOptions options = default)
        => Shortcut(selector, options?.Strict).InnerTextAsync(new LocatorInnerTextOptions { Timeout = options?.Timeout });

    /// <inheritdoc/>
    public Task<string> InnerHTMLAsync(string selector, PageInnerHTMLOptions options = default)
        => Shortcut(selector, options?.Strict).InnerHTMLAsync(new LocatorInnerHTMLOptions { Timeout = options?.Timeout });

    /// <inheritdoc/>
    public Task<string> InputValueAsync(string selector, PageInputValueOptions options = default)
        => Shortcut(selector, options?.Strict).InputValueAsync(new LocatorInputValueOptions { Timeout = options?.Timeout });

    /// <inheritdoc/>
    public Task<string> GetAttributeAsync(string selector, string name, PageGetAttributeOptions options = default)
        => Shortcut(selector, options?.Strict).GetAttributeAsync(name, new LocatorGetAttributeOptions { Timeout = options?.Timeout });

    /// <inheritdoc/>
    public Task<bool> IsCheckedAsync(string selector, PageIsCheckedOptions options = default)
        => Shortcut(selector, options?.Strict).IsCheckedAsync(new LocatorIsCheckedOptions { Timeout = options?.Timeout });

    /// <inheritdoc/>
    public Task<bool> IsDisabledAsync(string selector, PageIsDisabledOptions options = default)
        => Shortcut(selector, options?.Strict).IsDisabledAsync(new LocatorIsDisabledOptions { Timeout = options?.Timeout });

    /// <inheritdoc/>
    public Task<bool> IsEditableAsync(string selector, PageIsEditableOptions options = default)
        => Shortcut(selector, options?.Strict).IsEditableAsync(new LocatorIsEditableOptions { Timeout = options?.Timeout });

    /// <inheritdoc/>
    public Task<bool> IsEnabledAsync(string selector, PageIsEnabledOptions options = default)
        => Shortcut(selector, options?.Strict).IsEnabledAsync(new LocatorIsEnabledOptions { Timeout = options?.Timeout });

    /// <inheritdoc/>
    public Task<bool> IsHiddenAsync(string selector, PageIsHiddenOptions options = default)
        => Shortcut(selector, options?.Strict).IsHiddenAsync();

    /// <inheritdoc/>
    public Task<bool> IsVisibleAsync(string selector, PageIsVisibleOptions options = default)
        => Shortcut(selector, options?.Strict).IsVisibleAsync();

    /// <summary>Releases the keys and buttons the page's input still holds (its context is closing).</summary>
    /// <returns>The work.</returns>
    internal async Task ReleaseInputAsync()
    {
        var keys = KeyboardImpl.TakeHeldKeys();
        var buttons = MouseImpl.TakeHeldButtons();
        if (BackendPage.IsClosed || (keys.Count == 0 && buttons.Count == 0))
        {
            return;
        }
        try
        {
            await Backend.ReleaseInputAsync(BackendPage, keys, buttons, CancellationToken.None).ConfigureAwait(false);
        }
        catch (PlayTestException)
        {
            // The page went away meanwhile; nothing is held any more.
        }
    }

    private LocatorImpl Root(LocatorStep step) => new LocatorImpl(this, LocatorQuery.Root.Then(step));

    private LocatorImpl Shortcut(string selector, bool? strict)
        => new LocatorImpl(this, LocatorQuery.Root.Then(LocatorSteps.Css(selector)), null, strict ?? ContextImpl.StrictSelectors);

    private static LocatorSelectOptionOptions Select(PageSelectOptionOptions options)
        => new LocatorSelectOptionOptions { Force = options?.Force, Timeout = options?.Timeout };
}
