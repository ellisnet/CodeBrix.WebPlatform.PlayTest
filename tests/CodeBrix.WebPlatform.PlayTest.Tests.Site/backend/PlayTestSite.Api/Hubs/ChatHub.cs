using System.Threading.Tasks;
using CodeBrix.WebPlatform.Core.Mapping;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using PlayTestSite.Api.Contracts;
using PlayTestSite.Api.State;

namespace PlayTestSite.Api.Hubs;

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
/// The chat hub of the network page: a page sends a message, every connected page (every browser context, signed in
/// or not) receives it. Open to everyone; the platform's backend checks the Origin of every request below /api/hubs.
/// </summary>
[WireHub("/api/hubs/chat")]
[AllowAnonymous]
[WireRequired]
public sealed class ChatHub : Hub<IChatClient>
{
    private readonly SiteState state;

    /// <summary>Creates the hub.</summary>
    /// <param name="state">The backend's state.</param>
    public ChatHub(SiteState state)
    {
        this.state = state;
    }

    /// <summary>Sends a message to every connected page.</summary>
    /// <param name="author">Who sends it.</param>
    /// <param name="text">The text.</param>
    /// <returns>The message as it was sent, with its number.</returns>
    public async Task<ChatMessage> Send(string author, string text)
    {
        var message = state.NoteChatMessage(author, text);
        await Clients.All.Message(message);
        return message;
    }
}
