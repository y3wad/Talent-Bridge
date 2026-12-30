using System.Security.Claims;
using backend.Auth;
using backend.Common;
using backend.Models;
using backend.Pictures;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace backend.Controllers;

/// <summary>The photo and the background of every account (D124).</summary>
[ApiController]
[Authorize]
public class PicturesController(PictureService pictures) : ControllerBase
{
    private string Email => User.FindFirstValue(AuthClaims.Email)!;

    /// <summary>Your own photo and background.</summary>
    [HttpGet("api/account/pictures")]
    public async Task<ActionResult<AccountPicturesResponse>> Mine(CancellationToken ct) => await pictures.GetAsync(Email, Email, ct);

    /// <summary>
    /// Upload your photo or background, or replace it: a JPEG, PNG or WebP image of at most 5 MB. The server makes its own
    /// images from it and keeps neither the file nor what is stored in it, such as the location. At most 10 uploads an hour.
    /// </summary>
    [HttpPut("api/account/pictures/{kind}")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(PictureLimits.MaxRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = PictureLimits.MaxRequestBytes)]
    public async Task<IActionResult> Upload(PictureKind kind, [FromForm] PictureUploadRequest request, CancellationToken ct) =>
        this.ToActionResult(await pictures.UploadAsync(Email, kind, request.Picture!, ct), Ok);

    /// <summary>Remove your photo or background. The initials are shown instead of a photo.</summary>
    [HttpDelete("api/account/pictures/{kind}")]
    public async Task<ActionResult<AccountPicturesResponse>> Remove(PictureKind kind, CancellationToken ct) => await pictures.RemoveAsync(Email, kind, ct);

    /// <summary>
    /// A picture in WebP. The ticket comes with an answer that shows the person; it works for one to two hours, and only
    /// for the account that got it.
    /// </summary>
    [HttpGet("api/pictures/{ticket}")]
    public async Task<IActionResult> Read(string ticket, [FromQuery] PictureSize size, CancellationToken ct)
    {
        var result = await pictures.ReadAsync(Email, ticket, size, ct);
        Response.Headers.CacheControl = "no-store";
        return this.ToActionResult(result, image => File(image, PictureConverter.ContentType));
    }

    /// <summary>Admin: the photo and background of any account.</summary>
    [HttpGet("api/admin/accounts/{email}/pictures")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> OfAccount(string email, CancellationToken ct) =>
        this.ToActionResult(await pictures.GetForAdminAsync(Email, email, ct), Ok);

    /// <summary>Admin: remove an account's photo or background, for example an unsuitable one. Its owner gets a notification.</summary>
    [HttpDelete("api/admin/accounts/{email}/pictures/{kind}")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> RemoveOfAccount(string email, PictureKind kind, CancellationToken ct) =>
        this.ToActionResult(await pictures.RemoveByAdminAsync(Email, email, kind, ct), Ok);
}
