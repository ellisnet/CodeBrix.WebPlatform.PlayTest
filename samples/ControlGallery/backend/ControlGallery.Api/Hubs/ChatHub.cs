using System.Threading.Tasks;
using CodeBrix.WebPlatform.Core.Mapping;
using ControlGallery.Api.Contracts;
using ControlGallery.Api.State;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace ControlGallery.Api.Hubs;

/// <summary>What the chat hub sends to every connected page.</summary>
[WireRequired]
public interface IChatClient
{
    /// <summary>A message someone sent (the sender receives it too).</summary>
    /// <param name="message">The message.</param>
    /// <returns>The send.</returns>
    Task Message(ChatMessage message);
}

/// <summary>
/// The chat hub of the network page: a page sends a message, every connected page (every browser, signed in or not)
/// receives it. The author is the signed-in user (the session cookie reaches the hub, which sits below /api), or
/// "guest". Open to everyone; the platform's backend checks the Origin of every request below /api/hubs.
/// </summary>
[WireHub("/api/hubs/chat")]
[AllowAnonymous]
[WireRequired]
public sealed class ChatHub : Hub<IChatClient>
{
    private readonly GalleryState state;

    /// <summary>Creates the hub.</summary>
    /// <param name="state">The backend's state.</param>
    public ChatHub(GalleryState state)
    {
        this.state = state;
    }

    /// <summary>The author of a message sent by a visitor who is not signed in.</summary>
    public const string GuestAuthor = "guest";

    /// <summary>Sends a message to every connected page, in the name of the signed-in user (or "guest").</summary>
    /// <param name="text">The text.</param>
    /// <returns>The message as it was sent, with its number.</returns>
    public async Task<ChatMessage> Send(string text)
    {
        var user = Context.User;
        var author = user?.Identity?.IsAuthenticated == true ? user.Identity.Name : GuestAuthor;
        var message = state.NoteChatMessage(author, text);
        await Clients.All.Message(message);
        return message;
    }
}
