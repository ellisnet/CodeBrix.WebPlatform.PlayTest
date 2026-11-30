using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using CodeBrix.WebPlatform.PlayTest.Protocols;

namespace CodeBrix.WebPlatform.PlayTest.Selectors;

// The rules in this file follow, in C#, packages/injected/src/roleUtils.ts of microsoft/playwright at v1.65.1
// (Apache-2.0): the implicit-role table (kImplicitRoleByTagName, inputTypeToRole), the explicit-role and
// presentation rules (getExplicitAriaRole, computeAriaRole), the states (getAriaChecked, getAriaPressed,
// getAriaExpanded, getAriaLevel, getAriaDisabled, getAriaSelected, getReadonly) with their role lists, and label
// association (getIdRefs, labels). They decide only what the browser's own accessibility support cannot tell the
// engine: hidden elements' roles on Chromium (IncludeHidden), and on Firefox the states and the candidate names of
// the two-step name match (the browser confirms every name before an element is reported). The accessible-name
// computation below is a SHORT form of the accessible name rules (accname 1.2), not a port of the upstream one.

/// <summary>ARIA rules computed from the DOM snapshot.</summary>
internal static class AriaRules
{
    /// <summary>Roles whose name comes from the element's content.</summary>
    public static readonly HashSet<string> NameFromContentRoles = new HashSet<string>(StringComparer.Ordinal)
    {
        "button", "cell", "checkbox", "columnheader", "gridcell", "heading", "link", "menuitem", "menuitemcheckbox",
        "menuitemradio", "option", "radio", "row", "rowheader", "switch", "tab", "tooltip", "treeitem",
    };

    private static readonly string[] ValidRoles =
    {
        "alert", "alertdialog", "application", "article", "banner", "blockquote", "button", "caption", "cell", "checkbox", "code", "columnheader", "combobox",
        "complementary", "contentinfo", "definition", "deletion", "dialog", "directory", "document", "emphasis", "feed", "figure", "form", "generic", "grid",
        "gridcell", "group", "heading", "img", "insertion", "link", "list", "listbox", "listitem", "log", "main", "mark", "marquee", "math", "meter", "menu",
        "menubar", "menuitem", "menuitemcheckbox", "menuitemradio", "navigation", "none", "note", "option", "paragraph", "presentation", "progressbar", "radio", "radiogroup",
        "region", "row", "rowgroup", "rowheader", "scrollbar", "search", "searchbox", "separator", "slider",
        "spinbutton", "status", "strong", "subscript", "superscript", "switch", "tab", "table", "tablist", "tabpanel", "term", "textbox", "time", "timer",
        "toolbar", "tooltip", "tree", "treegrid", "treeitem",
    };

    private static readonly string[] CheckedRoles = { "checkbox", "menuitemcheckbox", "option", "radio", "switch", "menuitemradio", "treeitem" };
    private static readonly string[] ReadonlyRoles = { "checkbox", "combobox", "grid", "gridcell", "listbox", "radiogroup", "slider", "spinbutton", "textbox", "columnheader", "rowheader", "searchbox", "switch", "treegrid" };
    private static readonly string[] SelectedRoles = { "gridcell", "option", "row", "tab", "rowheader", "columnheader", "treeitem" };
    private static readonly string[] ExpandedRoles = { "application", "button", "checkbox", "combobox", "gridcell", "link", "listbox", "menuitem", "row", "rowheader", "tab", "treeitem", "columnheader", "menuitemcheckbox", "menuitemradio", "switch" };
    private static readonly string[] LevelRoles = { "heading", "listitem", "row", "treeitem" };
    private static readonly string[] DisabledRoles = { "application", "button", "composite", "gridcell", "group", "input", "link", "menuitem", "scrollbar", "separator", "tab", "checkbox", "columnheader", "combobox", "grid", "listbox", "menu", "menubar", "menuitemcheckbox", "menuitemradio", "option", "radio", "radiogroup", "row", "rowheader", "searchbox", "select", "slider", "spinbutton", "switch", "tablist", "textbox", "toolbar", "tree", "treegrid", "treeitem" };
    private static readonly string[] AncestorsPreventingLandmark = { "ARTICLE", "ASIDE", "MAIN", "NAV", "SECTION" };

    /// <summary>The element's ARIA role (explicit, else implicit), or null.</summary>
    /// <param name="snapshot">The snapshot.</param>
    /// <param name="element">The element.</param>
    /// <returns>The role, or null.</returns>
    public static string Role(DomSnapshot snapshot, DomNode element)
    {
        var explicitRole = ExplicitRole(element);
        if (explicitRole == null)
        {
            return ImplicitRole(snapshot, element);
        }
        if (explicitRole == "none" || explicitRole == "presentation")
        {
            var implicitRole = ImplicitRole(snapshot, element);
            if (HasPresentationConflictResolution(element))
            {
                return implicitRole;
            }
        }
        return explicitRole;
    }

    /// <summary>True for elements never exposed to assistive technology (style, script, noscript, template).</summary>
    /// <param name="element">The element.</param>
    /// <returns>True when ignored.</returns>
    public static bool IsIgnoredForAria(DomNode element)
    {
        var tag = element.TagName;
        return tag == "STYLE" || tag == "SCRIPT" || tag == "NOSCRIPT" || tag == "TEMPLATE";
    }

    /// <summary>The checked state: true, false or "mixed"; null when the element cannot be checked.</summary>
    /// <param name="snapshot">The snapshot.</param>
    /// <param name="element">The element.</param>
    /// <param name="live">The element's live state (needed for native checkboxes and radio buttons).</param>
    /// <param name="allowMixed">True to report "mixed" for an indeterminate checkbox.</param>
    /// <returns>"true", "false", "mixed", or null.</returns>
    public static string Checked(DomSnapshot snapshot, DomNode element, ElementLiveState live, bool allowMixed)
    {
        if (element.TagName == "INPUT")
        {
            var type = InputType(element);
            if (allowMixed && live?.Indeterminate == true && (type == "checkbox" || type == "radio"))
            {
                return "mixed";
            }
            if (type == "checkbox" || type == "radio")
            {
                return live?.Checked == true ? "true" : "false";
            }
        }
        if (Array.IndexOf(CheckedRoles, Role(snapshot, element)) >= 0)
        {
            var value = (element.GetAttribute("aria-checked") ?? "").ToLowerInvariant();
            if (value == "true")
            {
                return "true";
            }
            return allowMixed && value == "mixed" ? "mixed" : "false";
        }
        return null;
    }

    /// <summary>The pressed state: "true", "false" or "mixed".</summary>
    /// <param name="snapshot">The snapshot.</param>
    /// <param name="element">The element.</param>
    /// <returns>The state.</returns>
    public static string Pressed(DomSnapshot snapshot, DomNode element)
    {
        if (Role(snapshot, element) == "button")
        {
            var value = (element.GetAttribute("aria-pressed") ?? "").ToLowerInvariant();
            if (value == "true" || value == "mixed")
            {
                return value;
            }
        }
        return "false";
    }

    /// <summary>The expanded state, or null when the element has none.</summary>
    /// <param name="snapshot">The snapshot.</param>
    /// <param name="element">The element.</param>
    /// <returns>True, false or null.</returns>
    public static bool? Expanded(DomSnapshot snapshot, DomNode element)
    {
        if (element.TagName == "DETAILS")
        {
            return element.HasAttribute("open");
        }
        if (Array.IndexOf(ExpandedRoles, Role(snapshot, element)) >= 0)
        {
            var value = element.GetAttribute("aria-expanded");
            return value == null ? null : value.Equals("true", StringComparison.OrdinalIgnoreCase);
        }
        return null;
    }

    /// <summary>The level of a heading, list item, row or tree item (0 for none).</summary>
    /// <param name="snapshot">The snapshot.</param>
    /// <param name="element">The element.</param>
    /// <returns>The level.</returns>
    public static int Level(DomSnapshot snapshot, DomNode element)
    {
        var tag = element.TagName;
        if (tag.Length == 2 && tag[0] == 'H' && tag[1] >= '1' && tag[1] <= '6')
        {
            return tag[1] - '0';
        }
        if (Array.IndexOf(LevelRoles, Role(snapshot, element)) >= 0
            && int.TryParse(element.GetAttribute("aria-level"), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var level) && level >= 1)
        {
            return level;
        }
        return 0;
    }

    /// <summary>The selected state (an option's live selection, else aria-selected for the roles that support it).</summary>
    /// <param name="snapshot">The snapshot.</param>
    /// <param name="element">The element.</param>
    /// <param name="optionSelected">For an option element, its live selection (null when not read).</param>
    /// <returns>True when selected.</returns>
    public static bool Selected(DomSnapshot snapshot, DomNode element, bool? optionSelected)
    {
        if (element.TagName == "OPTION")
        {
            return optionSelected == true;
        }
        return Array.IndexOf(SelectedRoles, Role(snapshot, element)) >= 0
               && string.Equals(element.GetAttribute("aria-selected"), "true", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>True when the element is disabled: natively (attribute, disabled fieldset or option group) or by aria-disabled on it or an ancestor.</summary>
    /// <param name="snapshot">The snapshot.</param>
    /// <param name="element">The element.</param>
    /// <returns>True when disabled.</returns>
    public static bool Disabled(DomSnapshot snapshot, DomNode element)
        => IsNativelyDisabled(element) || (Array.IndexOf(DisabledRoles, Role(snapshot, element)) >= 0 && AriaDisabledInChain(element));

    /// <summary>True when the element is read-only; null when read-only does not apply to it.</summary>
    /// <param name="snapshot">The snapshot.</param>
    /// <param name="element">The element.</param>
    /// <returns>True, false, or null (not an input, textarea, select, editable content or a role allowing aria-readonly).</returns>
    public static bool? ReadOnly(DomSnapshot snapshot, DomNode element)
    {
        var tag = element.TagName;
        if (tag == "INPUT" || tag == "TEXTAREA" || tag == "SELECT")
        {
            return element.HasAttribute("readonly");
        }
        if (Array.IndexOf(ReadonlyRoles, Role(snapshot, element)) >= 0)
        {
            return string.Equals(element.GetAttribute("aria-readonly"), "true", StringComparison.OrdinalIgnoreCase);
        }
        if (IsContentEditable(element))
        {
            return false;
        }
        return null;
    }

    /// <summary>True when the element's content is editable (contenteditable on it or the nearest ancestor that sets it).</summary>
    /// <param name="element">The element.</param>
    /// <returns>True when editable.</returns>
    public static bool IsContentEditable(DomNode element)
    {
        for (var node = element; node != null && node.IsElement; node = node.ParentElementOrHost)
        {
            var value = node.GetAttribute("contenteditable");
            if (value != null)
            {
                value = value.ToLowerInvariant();
                return value == "" || value == "true" || value == "plaintext-only";
            }
        }
        return false;
    }

    /// <summary>The input's type in lower case ("text" when absent).</summary>
    /// <param name="element">The input.</param>
    /// <returns>The type.</returns>
    public static string InputType(DomNode element)
    {
        var type = (element.GetAttribute("type") ?? "text").Trim().ToLowerInvariant();
        return type.Length == 0 ? "text" : type;
    }

    /// <summary>The elements an id-reference attribute names, in its tree; null when the attribute is absent or names none.</summary>
    /// <param name="snapshot">The snapshot.</param>
    /// <param name="element">The element holding the attribute.</param>
    /// <param name="references">The attribute's value.</param>
    /// <returns>The elements, or null.</returns>
    public static IReadOnlyList<DomNode> IdRefs(DomSnapshot snapshot, DomNode element, string references)
    {
        if (string.IsNullOrEmpty(references))
        {
            return null;
        }
        var result = new List<DomNode>();
        foreach (var id in references.Split(new[] { ' ', '\t', '\n', '\f', '\r' }, StringSplitOptions.RemoveEmptyEntries))
        {
            var found = snapshot.FindById(element, id);
            if (found != null && !result.Contains(found))
            {
                result.Add(found);
            }
        }
        return result.Count == 0 ? null : result;
    }

    /// <summary>True for an element that a label element can label.</summary>
    /// <param name="element">The element.</param>
    /// <returns>True when labelable.</returns>
    public static bool IsLabelable(DomNode element)
    {
        var tag = element.TagName;
        if (tag == "INPUT")
        {
            return InputType(element) != "hidden";
        }
        return tag == "BUTTON" || tag == "METER" || tag == "OUTPUT" || tag == "PROGRESS" || tag == "SELECT" || tag == "TEXTAREA";
    }

    /// <summary>The label elements of a labelable control: labels whose for attribute names its id, and the label around it.</summary>
    /// <param name="snapshot">The snapshot.</param>
    /// <param name="element">The control.</param>
    /// <returns>The labels in tree order.</returns>
    public static IReadOnlyList<DomNode> LabelsOf(DomSnapshot snapshot, DomNode element)
    {
        var labels = new List<DomNode>();
        var id = element.GetAttribute("id");
        foreach (var candidate in DomSnapshot.ElementsOfTree(DomSnapshot.TreeRoot(element)))
        {
            if (candidate.TagName != "LABEL")
            {
                continue;
            }
            var target = LabelControl(snapshot, candidate);
            if (ReferenceEquals(target, element))
            {
                labels.Add(candidate);
            }
        }
        return labels;
    }

    /// <summary>The control a label element labels (its for attribute's element, else its first labelable descendant), or null.</summary>
    /// <param name="snapshot">The snapshot.</param>
    /// <param name="label">The label.</param>
    /// <returns>The control, or null.</returns>
    public static DomNode LabelControl(DomSnapshot snapshot, DomNode label)
    {
        var forId = label.GetAttribute("for");
        if (forId != null)
        {
            var target = snapshot.FindById(label, forId);
            return target != null && IsLabelable(target) ? target : null;
        }
        foreach (var descendant in DomSnapshot.ElementsOfTree(label))
        {
            if (IsLabelable(descendant))
            {
                return descendant;
            }
        }
        return null;
    }

    /// <summary>
    /// A short form of the accessible name: aria-labelledby, aria-label, the native label (labels, alt, legend,
    /// caption, a button input's value), content for the roles named by content, then title and placeholder.
    /// Used where the browser cannot report the name (Firefox candidates, which the browser then confirms; hidden
    /// elements on Chromium).
    /// </summary>
    /// <param name="snapshot">The snapshot.</param>
    /// <param name="texts">The text cache.</param>
    /// <param name="element">The element.</param>
    /// <returns>The name, whitespace normalised.</returns>
    public static string AccessibleName(DomSnapshot snapshot, TextCache texts, DomNode element)
    {
        var labelledBy = IdRefs(snapshot, element, element.GetAttribute("aria-labelledby"));
        if (labelledBy != null)
        {
            return TextRules.NormalizeWhiteSpace(string.Join(" ", labelledBy.Select(e => NameFromContent(snapshot, texts, e, true))));
        }
        var ariaLabel = element.GetAttribute("aria-label");
        if (ariaLabel != null && ariaLabel.Trim().Length > 0)
        {
            return TextRules.NormalizeWhiteSpace(ariaLabel);
        }
        var tag = element.TagName;
        var role = Role(snapshot, element);
        if (tag == "INPUT")
        {
            var type = InputType(element);
            if (type == "submit" || type == "reset" || type == "button")
            {
                var value = element.GetAttribute("value");
                if (!string.IsNullOrEmpty(value))
                {
                    return TextRules.NormalizeWhiteSpace(value);
                }
                return type == "submit" ? "Submit" : type == "reset" ? "Reset" : "";
            }
            if (type == "image")
            {
                return TextRules.NormalizeWhiteSpace(element.GetAttribute("alt") ?? element.GetAttribute("value") ?? "Submit");
            }
        }
        if (IsLabelable(element))
        {
            var labels = LabelsOf(snapshot, element);
            if (labels.Count > 0)
            {
                return TextRules.NormalizeWhiteSpace(string.Join(" ", labels.Select(l => NameFromContent(snapshot, texts, l, false))));
            }
        }
        if (tag == "IMG" || tag == "AREA")
        {
            var alt = element.GetAttribute("alt");
            if (!string.IsNullOrEmpty(alt))
            {
                return TextRules.NormalizeWhiteSpace(alt);
            }
        }
        if (tag == "FIELDSET")
        {
            var legend = element.Children.FirstOrDefault(c => c.TagName == "LEGEND");
            if (legend != null)
            {
                return TextRules.NormalizeWhiteSpace(texts.Of(legend).Full);
            }
        }
        if (tag == "TABLE")
        {
            var caption = element.Children.FirstOrDefault(c => c.TagName == "CAPTION");
            if (caption != null)
            {
                return TextRules.NormalizeWhiteSpace(texts.Of(caption).Full);
            }
        }
        if (tag == "FIGURE")
        {
            var caption = element.Children.FirstOrDefault(c => c.TagName == "FIGCAPTION");
            if (caption != null)
            {
                return TextRules.NormalizeWhiteSpace(texts.Of(caption).Full);
            }
        }
        if (role != null && NameFromContentRoles.Contains(role))
        {
            var content = NameFromContent(snapshot, texts, element, false);
            if (content.Length > 0)
            {
                return content;
            }
        }
        var title = element.GetAttribute("title");
        if (!string.IsNullOrWhiteSpace(title))
        {
            return TextRules.NormalizeWhiteSpace(title);
        }
        if (tag == "INPUT" || tag == "TEXTAREA")
        {
            var placeholder = element.GetAttribute("placeholder");
            if (!string.IsNullOrWhiteSpace(placeholder))
            {
                return TextRules.NormalizeWhiteSpace(placeholder);
            }
        }
        return "";
    }

    /// <summary>The short description: aria-describedby texts, else aria-description, else a title not used as the name.</summary>
    /// <param name="snapshot">The snapshot.</param>
    /// <param name="texts">The text cache.</param>
    /// <param name="element">The element.</param>
    /// <returns>The description, whitespace normalised.</returns>
    public static string AccessibleDescription(DomSnapshot snapshot, TextCache texts, DomNode element)
    {
        var describedBy = IdRefs(snapshot, element, element.GetAttribute("aria-describedby"));
        if (describedBy != null)
        {
            return TextRules.NormalizeWhiteSpace(string.Join(" ", describedBy.Select(e => NameFromContent(snapshot, texts, e, true))));
        }
        var description = element.GetAttribute("aria-description");
        if (description != null)
        {
            return TextRules.NormalizeWhiteSpace(description);
        }
        var title = element.GetAttribute("title");
        if (!string.IsNullOrWhiteSpace(title) && AccessibleName(snapshot, texts, element) != TextRules.NormalizeWhiteSpace(title))
        {
            return TextRules.NormalizeWhiteSpace(title);
        }
        return "";
    }

    /// <summary>
    /// The error message of an invalid element: when aria-invalid is set (anything but "false"), the texts of the
    /// elements its aria-errormessage names; "" otherwise.
    /// </summary>
    /// <param name="snapshot">The snapshot.</param>
    /// <param name="texts">The text cache.</param>
    /// <param name="element">The element.</param>
    /// <returns>The error message, whitespace normalised.</returns>
    public static string AccessibleErrorMessage(DomSnapshot snapshot, TextCache texts, DomNode element)
    {
        var invalid = element.GetAttribute("aria-invalid");
        if (invalid == null || invalid.Equals("false", StringComparison.OrdinalIgnoreCase))
        {
            return "";
        }
        var messages = IdRefs(snapshot, element, element.GetAttribute("aria-errormessage"));
        if (messages == null)
        {
            return "";
        }
        return TextRules.NormalizeWhiteSpace(string.Join(" ", messages.Select(e => NameFromContent(snapshot, texts, e, true))));
    }

    private static string NameFromContent(DomSnapshot snapshot, TextCache texts, DomNode element, bool referenced)
    {
        // Content text, with an embedded image's alternative text and a nested control's value-less name.
        var text = new StringBuilder();
        void Walk(DomNode node)
        {
            foreach (var child in node.Children)
            {
                if (child.NodeType == 3)
                {
                    text.Append(child.NodeValue);
                }
                else if (child.IsElement)
                {
                    if (IsIgnoredForAria(child) || string.Equals(child.GetAttribute("aria-hidden"), "true", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }
                    if (child.TagName == "IMG")
                    {
                        text.Append(' ').Append(child.GetAttribute("aria-label") ?? child.GetAttribute("alt") ?? "").Append(' ');
                        continue;
                    }
                    var label = child.GetAttribute("aria-label");
                    if (label != null && label.Trim().Length > 0)
                    {
                        text.Append(' ').Append(label).Append(' ');
                        continue;
                    }
                    bool block = child.TagName is "DIV" or "P" or "LI" or "BR" or "H1" or "H2" or "H3" or "H4" or "H5" or "H6" or "TD" or "TH" or "TR";
                    if (block)
                    {
                        text.Append(' ');
                    }
                    Walk(child);
                    if (block)
                    {
                        text.Append(' ');
                    }
                }
            }
            if (node.ShadowRoot != null)
            {
                Walk(node.ShadowRoot);
            }
        }
        Walk(element);
        return TextRules.NormalizeWhiteSpace(text.ToString());
    }

    private static string ExplicitRole(DomNode element)
    {
        var value = element.GetAttribute("role");
        if (value == null)
        {
            return null;
        }
        foreach (var role in value.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (Array.IndexOf(ValidRoles, role.Trim()) >= 0)
            {
                return role.Trim();
            }
        }
        return null;
    }

    private static string ImplicitRole(DomSnapshot snapshot, DomNode e)
    {
        switch (e.TagName)
        {
            case "A":
            case "AREA":
                return e.HasAttribute("href") ? "link" : null;
            case "ARTICLE": return "article";
            case "ASIDE": return "complementary";
            case "BLOCKQUOTE": return "blockquote";
            case "BUTTON": return "button";
            case "CAPTION": return "caption";
            case "CODE": return "code";
            case "DATALIST": return "listbox";
            case "DD": return "definition";
            case "DEL": return "deletion";
            case "DETAILS": return "group";
            case "DFN": return "term";
            case "DIALOG": return "dialog";
            case "DT": return "term";
            case "EM": return "emphasis";
            case "FIELDSET": return "group";
            case "FIGURE": return "figure";
            case "FOOTER": return HasLandmarkBlocker(e) ? null : "contentinfo";
            case "FORM": return e.HasAttribute("aria-label") || e.HasAttribute("aria-labelledby") ? "form" : null;
            case "H1":
            case "H2":
            case "H3":
            case "H4":
            case "H5":
            case "H6":
                return "heading";
            case "HEADER": return HasLandmarkBlocker(e) ? null : "banner";
            case "HR": return "separator";
            case "HTML": return "document";
            case "IMG":
                return e.GetAttribute("alt") == "" && string.IsNullOrEmpty(e.GetAttribute("title")) && !e.HasAttribute("tabindex") ? "presentation" : "img";
            case "INPUT":
            {
                var type = InputType(e);
                switch (type)
                {
                    case "email":
                    case "tel":
                    case "text":
                    case "url":
                        return e.HasAttribute("list") && snapshot.FindById(e, e.GetAttribute("list"))?.TagName == "DATALIST" ? "combobox" : "textbox";
                    case "search":
                        return e.HasAttribute("list") && snapshot.FindById(e, e.GetAttribute("list"))?.TagName == "DATALIST" ? "combobox" : "searchbox";
                    case "hidden": return null;
                    case "file": return "button";
                    case "button":
                    case "image":
                    case "reset":
                    case "submit":
                        return "button";
                    case "checkbox": return "checkbox";
                    case "number": return "spinbutton";
                    case "radio": return "radio";
                    case "range": return "slider";
                    default: return "textbox";
                }
            }
            case "INS": return "insertion";
            case "LI": return "listitem";
            case "MAIN": return "main";
            case "MARK": return "mark";
            case "MATH": return "math";
            case "MENU": return "list";
            case "METER": return "meter";
            case "NAV": return "navigation";
            case "OL": return "list";
            case "OPTGROUP": return "group";
            case "OPTION": return "option";
            case "OUTPUT": return "status";
            case "P": return "paragraph";
            case "PROGRESS": return "progressbar";
            case "SEARCH": return "search";
            case "SECTION": return e.HasAttribute("aria-label") || e.HasAttribute("aria-labelledby") ? "region" : null;
            case "SELECT":
            {
                bool listBox = e.HasAttribute("multiple") || (int.TryParse(e.GetAttribute("size"), out var size) && size > 1);
                return listBox ? "listbox" : "combobox";
            }
            case "STRONG": return "strong";
            case "SUB": return "subscript";
            case "SUP": return "superscript";
            case "SVG": return "img";
            case "TABLE": return "table";
            case "TBODY":
            case "TFOOT":
            case "THEAD":
                return "rowgroup";
            case "TD":
            {
                var role = e.Closest("TABLE") is { } table ? ExplicitRole(table) : null;
                return role == "grid" || role == "treegrid" ? "gridcell" : "cell";
            }
            case "TEXTAREA": return "textbox";
            case "TH":
            {
                var scope = e.GetAttribute("scope");
                if (scope == "row" || scope == "rowgroup")
                {
                    return "rowheader";
                }
                return "columnheader";
            }
            case "TIME": return "time";
            case "TR": return "row";
            case "UL": return "list";
            default: return null;
        }
    }

    private static bool HasLandmarkBlocker(DomNode element)
    {
        for (var node = element.ParentElementOrHost; node != null; node = node.ParentElementOrHost)
        {
            if (Array.IndexOf(AncestorsPreventingLandmark, node.TagName) >= 0 && !node.HasAttribute("role"))
            {
                return true;
            }
            var role = ExplicitRole(node);
            if (role is "article" or "complementary" or "main" or "navigation" or "region")
            {
                return true;
            }
        }
        return false;
    }

    private static bool HasPresentationConflictResolution(DomNode element)
    {
        // A global ARIA attribute or focusability overrides role="none" / "presentation".
        foreach (var attribute in element.Attributes)
        {
            if (attribute.Key is "aria-atomic" or "aria-busy" or "aria-controls" or "aria-current" or "aria-describedby" or "aria-details"
                or "aria-dropeffect" or "aria-flowto" or "aria-grabbed" or "aria-hidden" or "aria-keyshortcuts" or "aria-live" or "aria-owns" or "aria-relevant")
            {
                return true;
            }
        }
        if (IsNativelyDisabled(element))
        {
            return false;
        }
        var tag = element.TagName;
        if (tag is "BUTTON" or "DETAILS" or "SELECT" or "TEXTAREA" or "INPUT")
        {
            return true;
        }
        if ((tag == "A" || tag == "AREA") && element.HasAttribute("href"))
        {
            return true;
        }
        return int.TryParse(element.GetAttribute("tabindex"), out _);
    }

    private static bool IsNativelyDisabled(DomNode element)
    {
        var tag = element.TagName;
        bool control = tag is "BUTTON" or "INPUT" or "SELECT" or "TEXTAREA" or "OPTION" or "OPTGROUP";
        if (!control)
        {
            return false;
        }
        if (element.HasAttribute("disabled"))
        {
            return true;
        }
        if (tag == "OPTION")
        {
            var group = element.Closest("OPTGROUP");
            if (group != null && group.HasAttribute("disabled"))
            {
                return true;
            }
        }
        for (var node = element.Parent; node != null && !node.IsShadowRoot && node.NodeType != 9; node = node.Parent)
        {
            if (node.TagName == "FIELDSET" && node.HasAttribute("disabled"))
            {
                // Controls in the fieldset's first legend stay enabled.
                var legend = node.Children.FirstOrDefault(c => c.TagName == "LEGEND");
                return legend == null || !legend.Contains(element);
            }
        }
        return false;
    }

    private static bool AriaDisabledInChain(DomNode element)
    {
        for (var node = element; node != null; node = node.ParentElementOrHost)
        {
            var value = (node.GetAttribute("aria-disabled") ?? "").ToLowerInvariant();
            if (value == "true")
            {
                return true;
            }
            if (value == "false")
            {
                return false;
            }
        }
        return false;
    }
}
