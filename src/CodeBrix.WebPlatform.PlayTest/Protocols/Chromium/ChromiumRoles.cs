using System;

namespace CodeBrix.WebPlatform.PlayTest.Protocols.Chromium;

/// <summary>
/// Chromium's accessibility roles as ARIA role names. The tree reports ARIA names for almost every role; the
/// exceptions are mapped here, to the role the ARIA in HTML mapping gives the element (recorded in
/// MAINTAINER-README, "Accessibility roles").
/// </summary>
internal static class ChromiumRoles
{
    /// <summary>The ARIA role name for a role value of Chromium's accessibility tree.</summary>
    /// <param name="chromiumRole">The tree's role value.</param>
    /// <returns>The ARIA role name (the value itself when it already is one).</returns>
    public static string ToAria(string chromiumRole)
    {
        switch (chromiumRole)
        {
            case "image":
                return "img";
            case "MenuListOption":
                return "option";
            case "MenuListPopup":
                return "listbox";
            case "Date":
            case "DateTime":
            case "InputTime":
            case "ColorWell":
                // Date, time and colour inputs have no ARIA role of their own; ARIA in HTML maps them to textbox.
                return "textbox";
            case "PdfRoot":
                return "document";
            default:
                return chromiumRole ?? "";
        }
    }
}
