namespace CodeBrix.WebPlatform.PlayTest;

/// <summary>
/// An installed browser that PlayTest can drive. The browser must already be installed on the host:
/// PlayTest never downloads or ships one.
/// </summary>
public enum Browser
{
    /// <summary>Google Chrome (the stable channel), driven over the Chromium DevTools protocol.</summary>
    Chrome,

    /// <summary>Microsoft Edge (the stable channel), driven over the Chromium DevTools protocol.</summary>
    Edge,

    /// <summary>Mozilla Firefox (release or ESR), driven over WebDriver BiDi.</summary>
    Firefox,
}
