using System.Collections.Generic;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Protocols;

namespace CodeBrix.WebPlatform.PlayTest.Engine;

/// <summary>
/// <see cref="IFileChooser"/>: the file chooser a file input opened while the page's choosers were intercepted (a
/// FileChooser handler or waiter was attached). Setting its files sets them on that input, as
/// <see cref="ILocator.SetInputFilesAsync(string, LocatorSetInputFilesOptions)"/> does.
/// </summary>
internal sealed class FileChooserImpl : IFileChooser
{
    private readonly BackendFileChooser chooser;

    /// <summary>Wraps a chooser the back end reported.</summary>
    /// <param name="page">The page.</param>
    /// <param name="chooser">The back end's chooser.</param>
    public FileChooserImpl(PageImpl page, BackendFileChooser chooser)
    {
        PageImpl = page;
        this.chooser = chooser;
    }

    /// <inheritdoc/>
    public bool IsMultiple => chooser.IsMultiple;

    /// <inheritdoc/>
    public IPage Page => PageImpl;

    /// <summary>The page.</summary>
    internal PageImpl PageImpl { get; }

    /// <inheritdoc/>
    public Task SetFilesAsync(string files, FileChooserSetFilesOptions options = default)
        => SetAsync(InputFiles.FromPaths(new[] { files }), options);

    /// <inheritdoc/>
    public Task SetFilesAsync(IEnumerable<string> files, FileChooserSetFilesOptions options = default)
        => SetAsync(InputFiles.FromPaths(files), options);

    /// <inheritdoc/>
    public Task SetFilesAsync(FilePayload files, FileChooserSetFilesOptions options = default)
        => SetAsync(InputFiles.FromPayloads(new[] { files }), options);

    /// <inheritdoc/>
    public Task SetFilesAsync(IEnumerable<FilePayload> files, FileChooserSetFilesOptions options = default)
        => SetAsync(InputFiles.FromPayloads(files), options);

    private Task SetAsync(InputFiles files, FileChooserSetFilesOptions options)
        => PageImpl.RunAsync("fileChooser.setFiles", chooser.IsMultiple ? "multiple" : "single", async action =>
        {
            if (!chooser.IsMultiple && files.Count > 1)
            {
                throw new PlayTestException("Non-multiple file input can only accept single file");
            }
            var node = new DomNode { Key = chooser.ElementKey, NodeType = 1, LocalName = "input", NamespaceUri = "http://www.w3.org/1999/xhtml" };
            var paths = files.Materialize(PageImpl.ContextImpl);
            action.Step("setting " + files.Count + " file(s) on the chooser's input");
            await PageImpl.Backend.SetInputFilesAsync(new BackendElement(PageImpl.BackendPage, node), paths, System.Threading.CancellationToken.None).ConfigureAwait(false);
            return true;
        });
}
