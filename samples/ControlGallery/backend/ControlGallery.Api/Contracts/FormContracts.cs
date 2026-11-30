using System.Collections.Generic;
using CodeBrix.WebPlatform.Core.Mapping;

namespace ControlGallery.Api.Contracts;

/// <summary>
/// What the forms page posts (<c>POST /api/forms/submit</c>): every control of the form, as the page read it. The
/// backend keeps it (<see cref="State.GalleryState.FormPosts"/>) and echoes it back.
/// </summary>
[WireRequired]
public sealed class FormSubmission
{
    /// <summary>The full name (the required field).</summary>
    public string FullName { get; set; }

    /// <summary>The email address.</summary>
    public string Email { get; set; }

    /// <summary>The number field, as typed.</summary>
    public string Quantity { get; set; }

    /// <summary>The multi-line comments.</summary>
    public string Comments { get; set; }

    /// <summary>The "subscribe" checkbox.</summary>
    public bool Subscribe { get; set; }

    /// <summary>The chosen radio button of the plan group ("" when none).</summary>
    public string Plan { get; set; }

    /// <summary>The single select (the country).</summary>
    public string Country { get; set; }

    /// <summary>The options chosen in the multiple select.</summary>
    public List<string> Toppings { get; set; }

    /// <summary>The range slider's value.</summary>
    public int Volume { get; set; }

    /// <summary>The date input, yyyy-MM-dd or "".</summary>
    public string Date { get; set; }

    /// <summary>The time input, HH:mm or "".</summary>
    public string Time { get; set; }

    /// <summary>The colour input, #rrggbb.</summary>
    public string Colour { get; set; }
}

/// <summary>The backend's answer to a form post.</summary>
[WireRequired]
public sealed class FormReceipt
{
    /// <summary>The post's number since the start (or the last reset), from 1.</summary>
    public int Number { get; set; }

    /// <summary>A one-line summary the page shows ("Received #1 from Ada Lovelace").</summary>
    public string Summary { get; set; }

    /// <summary>Every field as the backend received it, by camelCase name, as text.</summary>
    public Dictionary<string, string> Fields { get; set; }
}
