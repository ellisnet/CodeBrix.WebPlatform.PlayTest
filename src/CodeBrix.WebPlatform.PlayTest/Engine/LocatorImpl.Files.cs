using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace CodeBrix.WebPlatform.PlayTest.Engine;

/// <summary>
/// Setting the files of a file input (phase 5): the locator's element, or the control of the label it is (the
/// familiar "follow label" rule), must be an <c>input type="file"</c>; the input may be hidden (file inputs often
/// are), so only its presence is waited for. The browser sets the files through its protocol (Chromium
/// DOM.setFileInputFiles, BiDi input.setFiles) and fires input and change; an empty list clears the input.
/// </summary>
internal sealed partial class LocatorImpl
{
    /// <inheritdoc/>
    public Task SetInputFilesAsync(string files, LocatorSetInputFilesOptions options = default)
        => SetInputFilesCoreAsync("locator.setInputFiles", InputFiles.FromPaths(new[] { files }), options?.Timeout);

    /// <inheritdoc/>
    public Task SetInputFilesAsync(IEnumerable<string> files, LocatorSetInputFilesOptions options = default)
        => SetInputFilesCoreAsync("locator.setInputFiles", InputFiles.FromPaths(files), options?.Timeout);

    /// <inheritdoc/>
    public Task SetInputFilesAsync(FilePayload files, LocatorSetInputFilesOptions options = default)
        => SetInputFilesCoreAsync("locator.setInputFiles", InputFiles.FromPayloads(new[] { files }), options?.Timeout);

    /// <inheritdoc/>
    public Task SetInputFilesAsync(IEnumerable<FilePayload> files, LocatorSetInputFilesOptions options = default)
        => SetInputFilesCoreAsync("locator.setInputFiles", InputFiles.FromPayloads(files), options?.Timeout);

    /// <summary>Sets the files (also the body of the page's selector shortcut).</summary>
    internal Task SetInputFilesCoreAsync(string name, InputFiles files, float? timeout)
        => PageImpl.RunAsync(name, Display, async action =>
        {
            IReadOnlyList<string> paths = null;
            await Actionability.RunAsync(this, action, "set input files", timeout, false, async attempt =>
            {
                var input = Retarget(attempt.Resolution.Snapshot, attempt.Element.Node);
                if (input.TagName != "INPUT")
                {
                    throw new PlayTestException("Node is not an HTMLInputElement: " + input.Describe());
                }
                if (!string.Equals(input.GetAttribute("type"), "file", StringComparison.OrdinalIgnoreCase))
                {
                    throw new PlayTestException("Not an input[type=file] element: " + input.Describe());
                }
                if (files.Count > 1 && !input.HasAttribute("multiple") && !input.HasAttribute("webkitdirectory"))
                {
                    throw new PlayTestException("Non-multiple file input can only accept single file");
                }
                // Payloads are written once, however many attempts it takes.
                paths ??= files.Materialize(PageImpl.ContextImpl);
                attempt.Action.Step("  setting " + files.Count + " file(s)");
                await Backend.SetInputFilesAsync(Element(input), paths, attempt.Token).ConfigureAwait(false);
                return AttemptResult.Finished;
            }).ConfigureAwait(false);
            return true;
        });
}
