using System;
using System.Collections.Generic;
using System.Linq;
using ControlGallery.Api.Contracts;

namespace ControlGallery.Api.State;

/// <summary>
/// Everything the backend remembers, in one singleton service, so that a test that runs the backend inside its own
/// process can read it (and prepare it) through the backend's services, and a test against a running backend can
/// read it with <c>GET /api/test/state</c> and clear it with <c>POST /api/test/reset</c>. Every member is safe to use
/// from several requests at once. Nothing here survives a restart.
/// </summary>
public sealed class GalleryState
{
    private readonly object gate = new object();
    private readonly List<string> signIns = new List<string>();
    private readonly HashSet<string> signedIn = new HashSet<string>();
    private readonly List<ReceivedFile> uploads = new List<ReceivedFile>();
    private readonly List<FormSubmission> formPosts = new List<FormSubmission>();
    private readonly List<ChatMessage> chatMessages = new List<ChatMessage>();
    private readonly List<string> echoTexts = new List<string>();
    private readonly List<string> webSocketMessages = new List<string>();
    private int fastCount;
    private int headersCount;

    /// <summary>The user names of every successful sign-in, oldest first (a name appears once per sign-in).</summary>
    public IReadOnlyList<string> SignIns
    {
        get { lock (gate) { return signIns.ToList(); } }
    }

    /// <summary>The user names signed in now (signed in and not signed out since), sorted.</summary>
    public IReadOnlyList<string> SignedInUsers
    {
        get { lock (gate) { return signedIn.OrderBy(n => n, StringComparer.Ordinal).ToList(); } }
    }

    /// <summary>Every uploaded file, oldest first.</summary>
    public IReadOnlyList<ReceivedFile> Uploads
    {
        get { lock (gate) { return uploads.ToList(); } }
    }

    /// <summary>Every form post, oldest first.</summary>
    public IReadOnlyList<FormSubmission> FormPosts
    {
        get { lock (gate) { return formPosts.ToList(); } }
    }

    /// <summary>Every chat hub message, oldest first.</summary>
    public IReadOnlyList<ChatMessage> ChatMessages
    {
        get { lock (gate) { return chatMessages.ToList(); } }
    }

    /// <summary>The text of every echo request, oldest first.</summary>
    public IReadOnlyList<string> EchoTexts
    {
        get { lock (gate) { return echoTexts.ToList(); } }
    }

    /// <summary>Every text message the WebSocket echo endpoint received, oldest first.</summary>
    public IReadOnlyList<string> WebSocketMessages
    {
        get { lock (gate) { return webSocketMessages.ToList(); } }
    }

    /// <summary>How many times the fast JSON endpoint has been called.</summary>
    public int FastCount
    {
        get { lock (gate) { return fastCount; } }
    }

    /// <summary>Notes a successful sign-in.</summary>
    /// <param name="userName">The user name.</param>
    public void NoteSignIn(string userName)
    {
        lock (gate)
        {
            signIns.Add(userName);
            signedIn.Add(userName);
        }
    }

    /// <summary>Notes a sign-out.</summary>
    /// <param name="userName">The user name (null when nobody was signed in).</param>
    public void NoteSignOut(string userName)
    {
        if (userName == null)
        {
            return;
        }

        lock (gate)
        {
            signedIn.Remove(userName);
        }
    }

    /// <summary>Notes the uploaded files.</summary>
    /// <param name="files">The files as the backend saw them.</param>
    public void NoteUploads(IEnumerable<ReceivedFile> files)
    {
        lock (gate)
        {
            uploads.AddRange(files);
        }
    }

    /// <summary>Keeps a form post.</summary>
    /// <param name="submission">The post.</param>
    /// <returns>The post's number, from 1.</returns>
    public int NoteFormPost(FormSubmission submission)
    {
        lock (gate)
        {
            formPosts.Add(submission);
            return formPosts.Count;
        }
    }

    /// <summary>Keeps a chat message, giving it its number.</summary>
    /// <param name="author">Who sent it.</param>
    /// <param name="text">The text.</param>
    /// <returns>The message as it is sent to every page.</returns>
    public ChatMessage NoteChatMessage(string author, string text)
    {
        lock (gate)
        {
            var message = new ChatMessage { Number = chatMessages.Count + 1, Author = author ?? "", Text = text ?? "" };
            chatMessages.Add(message);
            return message;
        }
    }

    /// <summary>Keeps an echo request's text.</summary>
    /// <param name="text">The text.</param>
    /// <returns>How many echo requests there have been, this one included.</returns>
    public int NoteEcho(string text)
    {
        lock (gate)
        {
            echoTexts.Add(text ?? "");
            return echoTexts.Count;
        }
    }

    /// <summary>Keeps a text message the WebSocket endpoint received.</summary>
    /// <param name="text">The message.</param>
    public void NoteWebSocketMessage(string text)
    {
        lock (gate)
        {
            webSocketMessages.Add(text);
        }
    }

    /// <summary>Counts a call of the fast JSON endpoint.</summary>
    /// <returns>The count, this call included.</returns>
    public int NextFast()
    {
        lock (gate)
        {
            return ++fastCount;
        }
    }

    /// <summary>Counts a call of the headers endpoint.</summary>
    /// <returns>The count, this call included.</returns>
    public int NextHeaders()
    {
        lock (gate)
        {
            return ++headersCount;
        }
    }

    /// <summary>
    /// Forgets everything: sign-ins, uploads, form posts, chat and WebSocket messages, echo texts and the counters.
    /// A browser's session cookie stays valid (the cookie carries the session), but the user no longer appears in
    /// <see cref="SignedInUsers"/>.
    /// </summary>
    public void Reset()
    {
        lock (gate)
        {
            signIns.Clear();
            signedIn.Clear();
            uploads.Clear();
            formPosts.Clear();
            chatMessages.Clear();
            echoTexts.Clear();
            webSocketMessages.Clear();
            fastCount = 0;
            headersCount = 0;
        }
    }

    /// <summary>A copy of everything, for <c>GET /api/test/state</c>.</summary>
    /// <returns>The copy.</returns>
    public GalleryStateSnapshot Snapshot()
    {
        lock (gate)
        {
            return new GalleryStateSnapshot
            {
                SignIns = signIns.ToList(),
                SignedInUsers = signedIn.OrderBy(n => n, StringComparer.Ordinal).ToList(),
                Uploads = uploads.ToList(),
                FormPosts = formPosts.ToList(),
                ChatMessages = chatMessages.ToList(),
                EchoTexts = echoTexts.ToList(),
                WebSocketMessages = webSocketMessages.ToList(),
                FastCount = fastCount,
                HeadersCount = headersCount,
            };
        }
    }
}

/// <summary>A copy of <see cref="GalleryState"/> at one moment (the answer of <c>GET /api/test/state</c>).</summary>
public sealed class GalleryStateSnapshot
{
    /// <summary>See <see cref="GalleryState.SignIns"/>.</summary>
    public List<string> SignIns { get; set; }

    /// <summary>See <see cref="GalleryState.SignedInUsers"/>.</summary>
    public List<string> SignedInUsers { get; set; }

    /// <summary>See <see cref="GalleryState.Uploads"/>.</summary>
    public List<ReceivedFile> Uploads { get; set; }

    /// <summary>See <see cref="GalleryState.FormPosts"/>.</summary>
    public List<FormSubmission> FormPosts { get; set; }

    /// <summary>See <see cref="GalleryState.ChatMessages"/>.</summary>
    public List<ChatMessage> ChatMessages { get; set; }

    /// <summary>See <see cref="GalleryState.EchoTexts"/>.</summary>
    public List<string> EchoTexts { get; set; }

    /// <summary>See <see cref="GalleryState.WebSocketMessages"/>.</summary>
    public List<string> WebSocketMessages { get; set; }

    /// <summary>See <see cref="GalleryState.FastCount"/>.</summary>
    public int FastCount { get; set; }

    /// <summary>How many times the headers endpoint has been called.</summary>
    public int HeadersCount { get; set; }
}
