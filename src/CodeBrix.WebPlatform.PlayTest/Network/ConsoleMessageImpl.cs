using System.Globalization;
using CodeBrix.WebPlatform.PlayTest.Engine;
using CodeBrix.WebPlatform.PlayTest.Protocols;

namespace CodeBrix.WebPlatform.PlayTest.Network;

/// <summary><see cref="IConsoleMessage"/>: one message a page's script wrote to the console.</summary>
internal sealed class ConsoleMessageImpl : IConsoleMessage
{
    /// <summary>Creates the message.</summary>
    /// <param name="page">The page.</param>
    /// <param name="message">The back end's report.</param>
    public ConsoleMessageImpl(PageImpl page, BackendConsoleMessage message)
    {
        PageImpl = page;
        Type = message.Type ?? "log";
        Text = message.Text ?? "";
        Location = (message.Url ?? "") + ":" + message.LineNumber.ToString(CultureInfo.InvariantCulture) + ":" + message.ColumnNumber.ToString(CultureInfo.InvariantCulture);
        Timestamp = (float)message.Timestamp;
    }

    /// <summary>The page.</summary>
    internal PageImpl PageImpl { get; }

    /// <inheritdoc/>
    public string Location { get; }

    /// <inheritdoc/>
    public IPage Page => PageImpl;

    /// <inheritdoc/>
    public string Text { get; }

    /// <inheritdoc/>
    public float Timestamp { get; }

    /// <inheritdoc/>
    public string Type { get; }

    /// <inheritdoc/>
    public override string ToString() => Type + ": " + Text;
}
