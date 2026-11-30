namespace CodeBrix.WebPlatform.PlayTest;

/// <summary>
/// The simulated operating-system theme a run presents to the application: what the page sees as its
/// preferred colour scheme. It is fixed for the run and never follows the real desktop.
/// </summary>
public enum ApplicationTheme
{
    /// <summary>A light theme (the default).</summary>
    Light,

    /// <summary>A dark theme.</summary>
    Dark,
}
