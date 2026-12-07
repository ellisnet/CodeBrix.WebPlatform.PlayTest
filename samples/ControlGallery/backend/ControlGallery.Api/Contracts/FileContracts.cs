using System.Collections.Generic;
using CodeBrix.WebPlatform.Core.Mapping;

namespace ControlGallery.Api.Contracts;

/// <summary>One file the files page uploads: its name, its content type and its bytes (base64 in the JSON).</summary>
[WireRequired]
public sealed class UploadFile
{
    /// <summary>The file's name as the browser gave it.</summary>
    public string Name { get; set; }

    /// <summary>The content type the browser gave ("" when it gave none).</summary>
    public string ContentType { get; set; }

    /// <summary>The file's bytes.</summary>
    public byte[] Content { get; set; }
}

/// <summary>What the files page posts (<c>POST /api/files/upload</c>): the files chosen in one input.</summary>
[WireRequired]
public sealed class UploadRequest
{
    /// <summary>
    /// Which input the files came from: "single", "multiple", or "button" (the hidden input whose chooser a button
    /// opens from code).
    /// </summary>
    public string Input { get; set; }

    /// <summary>The files.</summary>
    public List<UploadFile> Files { get; set; }
}

/// <summary>What the backend saw of one uploaded file.</summary>
[WireRequired]
public sealed class ReceivedFile
{
    /// <summary>The file's name.</summary>
    public string Name { get; set; }

    /// <summary>The number of bytes received.</summary>
    public long Size { get; set; }

    /// <summary>The SHA-256 of the bytes, lowercase hexadecimal.</summary>
    public string Sha256 { get; set; }
}

/// <summary>The backend's answer to an upload.</summary>
[WireRequired]
public sealed class UploadReceipt
{
    /// <summary>Which input the files came from.</summary>
    public string Input { get; set; }

    /// <summary>Each file, in the order sent.</summary>
    public List<ReceivedFile> Files { get; set; }
}
