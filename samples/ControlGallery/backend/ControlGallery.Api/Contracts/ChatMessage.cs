using CodeBrix.WebPlatform.Core.Mapping;

namespace ControlGallery.Api.Contracts;

/// <summary>One message of the chat hub, as every connected page receives it.</summary>
[WireRequired]
public sealed class ChatMessage
{
    /// <summary>The message's number since the start (or the last reset), from 1.</summary>
    public int Number { get; set; }

    /// <summary>Who sent it: the signed-in user's name, or "guest".</summary>
    public string Author { get; set; }

    /// <summary>The text.</summary>
    public string Text { get; set; }
}
