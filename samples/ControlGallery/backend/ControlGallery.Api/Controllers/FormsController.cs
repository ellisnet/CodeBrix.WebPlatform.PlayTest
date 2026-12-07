using System.Collections.Generic;
using System.Globalization;
using CodeBrix.WebPlatform.Backend.Problems;
using ControlGallery.Api.Contracts;
using ControlGallery.Api.State;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace ControlGallery.Api.Controllers;

/// <summary>The forms page's submit: keeps the post and echoes every field back.</summary>
[ApiController]
[AllowAnonymous]
[Route("api/forms")]
public sealed class FormsController : ControllerBase
{
    /// <summary>
    /// The message of the backend's own check of the required field. The forms page shows the same text from its own
    /// check before posting (<c>FULL_NAME_REQUIRED</c> in frontend/src/pages/forms.rs); the two are kept equal by hand.
    /// </summary>
    public const string FullNameRequired = "Enter your full name.";

    private readonly GalleryState state;

    /// <summary>Creates the controller.</summary>
    /// <param name="state">The backend's state.</param>
    public FormsController(GalleryState state)
    {
        this.state = state;
    }

    /// <summary>Receives the form.</summary>
    /// <param name="submission">Every control of the form.</param>
    /// <returns>200 with the receipt; 400 validation_failed (field fullName) when the full name is blank.</returns>
    [HttpPost("submit")]
    [ProducesResponseType(typeof(FormReceipt), StatusCodes.Status200OK)]
    public IActionResult Submit([FromBody] FormSubmission submission)
    {
        if (submission == null || string.IsNullOrWhiteSpace(submission.FullName))
        {
            return new ApiProblemResult(ApiProblems.Validation("fullName", FullNameRequired));
        }

        var number = state.NoteFormPost(submission);
        var fields = new Dictionary<string, string>
        {
            ["fullName"] = submission.FullName ?? "",
            ["email"] = submission.Email ?? "",
            ["quantity"] = submission.Quantity ?? "",
            ["comments"] = submission.Comments ?? "",
            ["subscribe"] = submission.Subscribe ? "true" : "false",
            ["plan"] = submission.Plan ?? "",
            ["country"] = submission.Country ?? "",
            ["toppings"] = string.Join(",", submission.Toppings ?? new List<string>()),
            ["volume"] = submission.Volume.ToString(CultureInfo.InvariantCulture),
            ["date"] = submission.Date ?? "",
            ["time"] = submission.Time ?? "",
            ["colour"] = submission.Colour ?? "",
        };
        return Ok(new FormReceipt
        {
            Number = number,
            Summary = "Received #" + number.ToString(CultureInfo.InvariantCulture) + " from " + submission.FullName.Trim(),
            Fields = fields,
        });
    }
}
