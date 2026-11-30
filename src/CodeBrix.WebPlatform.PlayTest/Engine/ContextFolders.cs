using System;
using System.Globalization;
using System.IO;
using System.Threading;
using CodeBrix.WebPlatform.PlayTest.Browsers;

namespace CodeBrix.WebPlatform.PlayTest.Engine;

/// <summary>
/// A context's temporary folder: <c>contexts/&lt;n&gt;</c> inside its browser's launch folder (so a crashed run's
/// leftovers are swept with the launch), holding <c>downloads/</c> (where the browser writes the context's downloads)
/// and <c>files/&lt;n&gt;/</c> (the in-memory file payloads set on file inputs). Removed when the context closes.
/// </summary>
internal sealed class ContextFolders
{
    private static int contextNumber;
    private readonly object gate = new object();
    private int uploadNumber;
    private bool removed;

    /// <summary>Plans the folder of a new context (nothing is created until used, except by <see cref="CreateDownloads"/>).</summary>
    /// <param name="launchFolder">The browser's launch folder.</param>
    public ContextFolders(string launchFolder)
    {
        FullPath = Path.Combine(launchFolder, "contexts", Interlocked.Increment(ref contextNumber).ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>The context's folder.</summary>
    public string FullPath { get; }

    /// <summary>The downloads folder.</summary>
    public string Downloads => Path.Combine(FullPath, "downloads");

    /// <summary>Creates the downloads folder (the browser writes into it).</summary>
    /// <returns>Its path.</returns>
    public string CreateDownloads()
    {
        lock (gate)
        {
            ThrowIfRemoved();
            Directory.CreateDirectory(Downloads);
            return Downloads;
        }
    }

    /// <summary>A new, empty folder for one file payload.</summary>
    /// <returns>Its path.</returns>
    public string NewUploadFolder()
    {
        lock (gate)
        {
            ThrowIfRemoved();
            var folder = Path.Combine(FullPath, "files", (++uploadNumber).ToString(CultureInfo.InvariantCulture));
            Directory.CreateDirectory(folder);
            return folder;
        }
    }

    /// <summary>Removes the folder and everything in it (after the context closed).</summary>
    /// <returns>Null when removed (or never made); otherwise what was left.</returns>
    public string Remove()
    {
        lock (gate)
        {
            removed = true;
        }
        if (!Directory.Exists(FullPath))
        {
            return null;
        }
        var left = LaunchFolder.DeleteDirectory(FullPath, 30);
        var parent = Path.GetDirectoryName(FullPath);
        try
        {
            if (Directory.Exists(parent) && Directory.GetFileSystemEntries(parent).Length == 0)
            {
                Directory.Delete(parent);
            }
        }
        catch (IOException)
        {
            // Another context made its folder meanwhile.
        }
        return left;
    }

    private void ThrowIfRemoved()
    {
        if (removed)
        {
            throw Closed.Error(null);
        }
    }
}
