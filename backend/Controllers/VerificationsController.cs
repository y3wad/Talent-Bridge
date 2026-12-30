using backend.Auth;
using backend.Common;
using backend.Models;
using backend.Verification;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace backend.Controllers;

/// <summary>Student ID proof applications for non-partner universities (flow 9) and their Admin review.</summary>
[ApiController]
[Authorize]
public class VerificationsController(VerificationService verifications, ViewerResolver viewers) : ViewerController(viewers)
{
    public const string ApplyRateLimitPolicy = "applications";

    /// <summary>
    /// Anyone: apply with a student ID image (JPEG, PNG or WebP, at most 5 MB). Partner universities' students register
    /// with their university email instead. The email address must be confirmed first (D100). The result is shown at login with the same email and password.
    /// </summary>
    [HttpPost("api/verifications")]
    [AllowAnonymous]
    [EnableRateLimiting(ApplyRateLimitPolicy)]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(VerificationLimits.MaxRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = VerificationLimits.MaxRequestBytes)]
    public async Task<IActionResult> Apply([FromForm] ApplyRequest request, CancellationToken ct) =>
        this.ToActionResult(await verifications.ApplyAsync(request, ct), r => StatusCode(StatusCodes.Status201Created, r));

    /// <summary>Admin: applications, filtered by status and method. Pending ones come oldest first.</summary>
    [HttpGet("api/verifications")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> List([FromQuery] VerificationStatus? status, [FromQuery] VerificationMethod? method, CancellationToken ct) =>
        Ok(await verifications.ListAsync(status, method, ct));

    /// <summary>Admin: one application, with the AI flag and the same email's other attempts.</summary>
    [HttpGet("api/verifications/{id:int}")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Get(int id, CancellationToken ct) =>
        this.ToActionResult(await verifications.GetAsync(id, ct), Ok);

    /// <summary>Admin: the ID image, while it is kept (it is deleted a set number of days after the decision).</summary>
    [HttpGet("api/verifications/{id:int}/proof")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Proof(int id, CancellationToken ct)
    {
        var result = await verifications.OpenProofAsync(id, ct);
        if (!result.Succeeded)
            return this.ToActionResult(result, _ => NoContent());
        Response.Headers.CacheControl = "no-store";
        return File(result.Value.Content, result.Value.ContentType);
    }

    /// <summary>
    /// Admin: approve (optionally linking a listed university instead of the chosen or typed one) or reject with a note.
    /// </summary>
    [HttpPut("api/verifications/{id:int}/review")]
    [Authorize(Roles = Roles.Admin)]
    public Task<IActionResult> Review(int id, ReviewRequest request, CancellationToken ct) =>
        WithViewer(async v => this.ToActionResult(await verifications.ReviewAsync(v, id, request, ct), Ok), ct);

    /// <summary>
    /// Admin: delete a rejected application permanently, with its ID image, for example when the person asks for it (D132). It
    /// cannot be undone. The person may apply again. 409 for an application that waits or was approved.
    /// </summary>
    [HttpDelete("api/verifications/{id:int}")]
    [Authorize(Roles = Roles.Admin)]
    public Task<IActionResult> Delete(int id, CancellationToken ct) =>
        WithViewer(async v => this.ToActionResult(await verifications.DeleteRejectedAsync(v, id, ct), _ => NoContent()), ct);
}
