using System;
using System.Collections.Generic;

namespace CodeBrix.WebPlatform.PlayTest.Protocols;

/// <summary>
/// What a back end reports about the page's surroundings (phase 5): new pages the browser opened (popups), dialogs,
/// file choosers and downloads. Every call comes on the protocol's dispatch task, in arrival order, except
/// <see cref="OnPageOpened"/> on Chromium, which comes from the new page's paused set-up just before the page is
/// resumed. The engine's implementation must never block: it records, queues the public events and returns. The
/// network, console and error events (phase 6) are the inherited <see cref="IBackendNetworkSink"/> members.
/// </summary>
internal interface IBackendEventSink : IBackendNetworkSink
{
    /// <summary>
    /// The browser opened a page the engine did not ask for (a link to a new tab, <c>window.open</c>, a click with a
    /// modifier), BEFORE the page runs where the protocol allows it (Chromium: paused at its start; BiDi: before any
    /// of its events, which arrive in order).
    /// </summary>
    /// <param name="page">The new page.</param>
    /// <param name="opener">The page that opened it, as the browser reports it, or null.</param>
    void OnPageOpened(BackendPage page, BackendPage opener);

    /// <summary>A JavaScript dialog (alert, confirm, prompt, beforeunload) opened on a page.</summary>
    /// <param name="dialog">The dialog.</param>
    void OnDialogOpened(BackendDialog dialog);

    /// <summary>A dialog of a page closed (handled by PlayTest or closed by the browser).</summary>
    /// <param name="page">The page.</param>
    void OnDialogClosed(BackendPage page);

    /// <summary>A file input opened its file chooser (only while the page's chooser is intercepted).</summary>
    /// <param name="chooser">The chooser.</param>
    void OnFileChooserOpened(BackendFileChooser chooser);

    /// <summary>A download started on a page.</summary>
    /// <param name="download">The download.</param>
    void OnDownloadStarted(BackendDownload download);

    /// <summary>A download ended.</summary>
    /// <param name="id">The download's protocol id (<see cref="BackendDownload.Id"/>).</param>
    /// <param name="completed">True when the file is complete; false when the browser cancelled or refused it.</param>
    /// <param name="filePath">Where the browser saved the file, when it says (BiDi), or null.</param>
    void OnDownloadFinished(string id, bool completed, string filePath);
}

/// <summary>A JavaScript dialog as the back end reports it.</summary>
internal sealed class BackendDialog
{
    /// <summary>The page the dialog belongs to.</summary>
    public BackendPage Page { get; init; }

    /// <summary>"alert", "confirm", "prompt" or "beforeunload".</summary>
    public string Type { get; init; }

    /// <summary>The message ("" for beforeunload, which shows the browser's own text).</summary>
    public string Message { get; init; }

    /// <summary>A prompt's default value; "" otherwise.</summary>
    public string DefaultValue { get; init; }
}

/// <summary>A file chooser as the back end reports it.</summary>
internal sealed class BackendFileChooser
{
    /// <summary>The page.</summary>
    public BackendPage Page { get; init; }

    /// <summary>The file input's key (Chromium backend node id, BiDi shared id).</summary>
    public string ElementKey { get; init; }

    /// <summary>True when the input takes several files.</summary>
    public bool IsMultiple { get; init; }
}

/// <summary>A download as the back end reports it at its start.</summary>
internal sealed class BackendDownload
{
    /// <summary>The page the download started from.</summary>
    public BackendPage Page { get; init; }

    /// <summary>The protocol's id (Chromium guid; BiDi navigation id).</summary>
    public string Id { get; init; }

    /// <summary>The address downloaded.</summary>
    public string Url { get; init; }

    /// <summary>The file name the browser suggests.</summary>
    public string SuggestedFilename { get; init; }

    /// <summary>Where the file is written while and after it downloads, when the back end knows it in advance (Chromium); else null.</summary>
    public string ExpectedPath { get; init; }
}

/// <summary>A cookie as both back ends read and write it (the familiar shape).</summary>
internal sealed class BackendCookie
{
    /// <summary>The name.</summary>
    public string Name { get; init; }

    /// <summary>The value.</summary>
    public string Value { get; init; }

    /// <summary>The domain (a leading dot for a domain cookie, none for a host-only one).</summary>
    public string Domain { get; init; }

    /// <summary>The path.</summary>
    public string Path { get; init; }

    /// <summary>Unix time in seconds; -1 for a session cookie.</summary>
    public double Expires { get; init; } = -1;

    /// <summary>True when the page's script cannot see it.</summary>
    public bool HttpOnly { get; init; }

    /// <summary>True when it is sent over HTTPS only.</summary>
    public bool Secure { get; init; }

    /// <summary>"Strict", "Lax" or "None"; null (when writing) leaves it to the browser.</summary>
    public string SameSite { get; init; }

    /// <inheritdoc/>
    public override string ToString() => Name + "=" + Value + " (" + Domain + Path + ")";
}

/// <summary>The web permission names <see cref="IBrowserContext.GrantPermissionsAsync"/> accepts.</summary>
internal static class BackendPermissionNames
{
    /// <summary>The permission names the familiar API documents, for the error message of an unknown one.</summary>
    public static readonly IReadOnlyList<string> Known = new[]
    {
        "geolocation", "midi", "midi-sysex", "notifications", "camera", "microphone", "background-sync", "ambient-light-sensor",
        "accelerometer", "gyroscope", "magnetometer", "clipboard-read", "clipboard-write", "payment-handler", "storage-access",
        "local-fonts", "local-network-access", "screen-wake-lock", "persistent-storage", "push",
    };

    /// <summary>Throws for a permission name outside <see cref="Known"/>.</summary>
    /// <param name="name">The name.</param>
    public static void Check(string name)
    {
        foreach (var known in Known)
        {
            if (string.Equals(known, name, StringComparison.Ordinal))
            {
                return;
            }
        }
        throw new PlayTestException("Unknown permission: " + name);
    }
}
