using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace CodeBrix.WebPlatform.PlayTest.Engine;

/// <summary>
/// The files a <c>SetInputFilesAsync</c> / <c>SetFilesAsync</c> call sets: files on disk (their full paths), or files
/// given in memory (<see cref="FilePayload"/>), which are written first into a folder of their own inside the context's
/// temporary folder (removed when the context closes), under their own names. Both protocols set a file input's files
/// from paths. An empty list clears the input.
/// </summary>
internal sealed class InputFiles
{
    private readonly IReadOnlyList<string> paths;
    private readonly IReadOnlyList<FilePayload> payloads;

    private InputFiles(IReadOnlyList<string> paths, IReadOnlyList<FilePayload> payloads)
    {
        this.paths = paths;
        this.payloads = payloads;
    }

    /// <summary>How many files.</summary>
    public int Count => paths?.Count ?? payloads.Count;

    /// <summary>Files on disk.</summary>
    /// <param name="files">The paths (relative ones from the current folder).</param>
    /// <returns>The files.</returns>
    /// <exception cref="PlayTestException">A file does not exist.</exception>
    public static InputFiles FromPaths(IEnumerable<string> files)
    {
        var list = new List<string>();
        foreach (var file in files ?? Array.Empty<string>())
        {
            if (string.IsNullOrEmpty(file))
            {
                throw new ArgumentException("A file path is empty.", nameof(files));
            }
            var full = Path.GetFullPath(file);
            if (!File.Exists(full))
            {
                throw new PlayTestException("The file to set does not exist: " + full);
            }
            list.Add(full);
        }
        return new InputFiles(list, null);
    }

    /// <summary>Files given in memory.</summary>
    /// <param name="files">The payloads.</param>
    /// <returns>The files.</returns>
    public static InputFiles FromPayloads(IEnumerable<FilePayload> files)
    {
        var list = (files ?? Array.Empty<FilePayload>()).ToList();
        foreach (var payload in list)
        {
            if (payload == null || string.IsNullOrEmpty(payload.Name))
            {
                throw new ArgumentException("A file payload needs a Name.", nameof(files));
            }
            if (payload.Name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || payload.Name == "." || payload.Name == "..")
            {
                throw new ArgumentException("The file payload's Name is not a file name: " + payload.Name, nameof(files));
            }
        }
        return new InputFiles(null, list);
    }

    /// <summary>The full paths to set: the files on disk, or the payloads written into the context's temporary folder.</summary>
    /// <param name="context">The context.</param>
    /// <returns>The paths.</returns>
    public IReadOnlyList<string> Materialize(BrowserContextImpl context)
    {
        if (paths != null)
        {
            return paths;
        }
        var written = new List<string>();
        foreach (var payload in payloads)
        {
            // A folder per file keeps every file's own name, also when two payloads share one.
            var folder = context.Folders.NewUploadFolder();
            var path = Path.Combine(folder, payload.Name);
            File.WriteAllBytes(path, payload.Buffer ?? Array.Empty<byte>());
            written.Add(path);
        }
        return written;
    }
}
