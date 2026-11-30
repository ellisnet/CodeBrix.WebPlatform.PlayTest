using System;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.Backend.Problems;
using CodeBrix.WebPlatform.Core.Mapping;
using ControlGallery.Api.State;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace ControlGallery.Api.Controllers;

/// <summary>
/// A plain WebSocket that echoes every text message back as "echo: &lt;text&gt;" (the network page opens it with
/// the browser's WebSocket, through web-sys). Not part of the generated code ([WireIgnore]): the platform generates
/// no client for a raw WebSocket. Like the hubs, it accepts only a page of this site (its Origin is checked).
/// </summary>
[ApiController]
[AllowAnonymous]
[WireIgnore]
[Route("api/ws")]
public sealed class WebSocketController : ControllerBase
{
    /// <summary>What the echo puts before every text it sends back.</summary>
    public const string EchoPrefix = "echo: ";

    private readonly GalleryState state;

    /// <summary>Creates the controller.</summary>
    /// <param name="state">The backend's state.</param>
    public WebSocketController(GalleryState state)
    {
        this.state = state;
    }

    /// <summary>The echo socket.</summary>
    /// <param name="cancellationToken">Ends the socket when the request ends.</param>
    /// <returns>Nothing; a request that is not a WebSocket request gets 400, another origin 403.</returns>
    [HttpGet("echo")]
    public async Task Echo(CancellationToken cancellationToken)
    {
        if (!HttpContext.WebSockets.IsWebSocketRequest)
        {
            await ApiProblemWriter.WriteAsync(HttpContext, ApiProblems.Validation("request", "Open this address as a WebSocket."));
            return;
        }

        var origin = Request.Headers.Origin.ToString();
        var own = Request.Scheme + "://" + Request.Host.Value;
        if (origin.Length > 0 && !string.Equals(origin, own, StringComparison.OrdinalIgnoreCase))
        {
            await ApiProblemWriter.WriteAsync(HttpContext, ApiProblems.ForbiddenOrigin());
            return;
        }

        using var socket = await HttpContext.WebSockets.AcceptWebSocketAsync();
        var buffer = new byte[16 * 1024];
        while (socket.State == WebSocketState.Open && !cancellationToken.IsCancellationRequested)
        {
            var text = new StringBuilder();
            WebSocketReceiveResult result;
            do
            {
                result = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), cancellationToken);
                if (result.MessageType == WebSocketMessageType.Close)
                {
                    await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "bye", cancellationToken);
                    return;
                }

                text.Append(Encoding.UTF8.GetString(buffer, 0, result.Count));
            }
            while (!result.EndOfMessage);

            var message = text.ToString();
            state.NoteWebSocketMessage(message);
            var answer = Encoding.UTF8.GetBytes(EchoPrefix + message);
            await socket.SendAsync(new ArraySegment<byte>(answer), WebSocketMessageType.Text, true, cancellationToken);
        }
    }
}
