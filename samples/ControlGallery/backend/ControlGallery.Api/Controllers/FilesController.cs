using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using CodeBrix.WebPlatform.Backend.Problems;
using CodeBrix.WebPlatform.Core.Mapping;
using ControlGallery.Api.Contracts;
using ControlGallery.Api.State;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace ControlGallery.Api.Controllers;

/// <summary>
/// The files page's endpoints: an upload that echoes each file's name, size and SHA-256, a download the browser
/// saves (Content-Disposition: attachment), a plain file the page links with an <c>a download</c> attribute, and the
/// download a button starts after a delay.
/// </summary>
[ApiController]
[AllowAnonymous]
[Route("api/files")]
public sealed class FilesController : ControllerBase
{
    /// <summary>The file name the attachment download is saved under.</summary>
    public const string AttachmentFileName = "gallery-attachment.txt";

    /// <summary>The attachment's content.</summary>
    public const string AttachmentText = "Control Gallery attachment\nline 2\n";

    /// <summary>The file name the delayed download is saved under.</summary>
    public const string DelayedFileName = "gallery-delayed.txt";

    /// <summary>The delayed download's content.</summary>
    public const string DelayedText = "Control Gallery delayed download\n";

    /// <summary>The plain report's content (served without Content-Disposition).</summary>
    public const string ReportText = "name,value\nalpha,1\nbeta,2\n";

    private readonly GalleryState state;

    /// <summary>Creates the controller.</summary>
    /// <param name="state">The backend's state.</param>
    public FilesController(GalleryState state)
    {
        this.state = state;
    }

    /// <summary>Receives the files chosen in one input and answers what it saw of each.</summary>
    /// <param name="request">The files.</param>
    /// <returns>200 with name, size and SHA-256 per file; 400 when no file was sent.</returns>
    [HttpPost("upload")]
    [RequestSizeLimit(64 * 1024 * 1024)]
    [ProducesResponseType(typeof(UploadReceipt), StatusCodes.Status200OK)]
    public IActionResult Upload([FromBody] UploadRequest request)
    {
        if (request?.Files == null || request.Files.Count == 0)
        {
            return new ApiProblemResult(ApiProblems.Validation("files", "Choose at least one file."));
        }

        var received = new List<ReceivedFile>();
        foreach (var file in request.Files)
        {
            var bytes = file?.Content ?? Array.Empty<byte>();
            received.Add(new ReceivedFile
            {
                Name = file?.Name ?? "",
                Size = bytes.LongLength,
                Sha256 = Convert.ToHexStringLower(SHA256.HashData(bytes)),
            });
        }

        state.NoteUploads(received);
        return Ok(new UploadReceipt { Input = request.Input ?? "", Files = received });
    }

    /// <summary>A text file answered as an attachment (the browser downloads it as gallery-attachment.txt).</summary>
    /// <returns>200 text/plain with Content-Disposition: attachment.</returns>
    [HttpGet("attachment.txt")]
    [WireFile]
    public IActionResult Attachment()
    {
        Response.Headers.CacheControl = "no-store";
        return File(Encoding.UTF8.GetBytes(AttachmentText), "text/plain", AttachmentFileName);
    }

    /// <summary>The file a button downloads after a delay (saved as gallery-delayed.txt).</summary>
    /// <returns>200 text/plain with Content-Disposition: attachment.</returns>
    [HttpGet("delayed.txt")]
    [WireFile]
    public IActionResult Delayed()
    {
        Response.Headers.CacheControl = "no-store";
        return File(Encoding.UTF8.GetBytes(DelayedText), "text/plain", DelayedFileName);
    }

    /// <summary>A plain CSV file WITHOUT Content-Disposition; the page's link carries the download attribute.</summary>
    /// <returns>200 text/csv.</returns>
    [HttpGet("report.csv")]
    [WireFile]
    public IActionResult Report()
    {
        Response.Headers.CacheControl = "no-store";
        return File(Encoding.UTF8.GetBytes(ReportText), "text/csv");
    }
}
