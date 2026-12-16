using backend.Auth;
using backend.Common;
using backend.Models;
using backend.Organizations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace backend.Controllers;

/// <summary>
/// A university's colleges and majors, and its representatives' read-only student list (D22, D55).
/// </summary>
[ApiController]
[Authorize]
public class CollegesController(CollegeService colleges, MajorTransferService transfers, ViewerResolver viewers) : ViewerController(viewers)
{
    private const string Members = Roles.Representative + "," + Roles.Admin;

    /// <summary>Anyone: the university's colleges with their majors, for the registration form and the profile.</summary>
    [HttpGet("api/universities/{universityId:int}/colleges")]
    [AllowAnonymous]
    public async Task<IActionResult> List(int universityId, CancellationToken ct) =>
        this.ToActionResult(await colleges.ListAsync(universityId, ct), Ok);

    /// <summary>Admin or the university's lead: add a college.</summary>
    [HttpPost("api/universities/{universityId:int}/colleges")]
    [Authorize(Roles = Members)]
    public Task<IActionResult> Create(int universityId, CollegeNameRequest request, CancellationToken ct) =>
        WithViewer(async v => this.ToActionResult(await colleges.CreateCollegeAsync(v, universityId, request.Name, ct),
            r => StatusCode(StatusCodes.Status201Created, r)), ct);

    /// <summary>Admin or the university's lead: rename a college.</summary>
    [HttpPut("api/universities/{universityId:int}/colleges/{collegeId:int}")]
    [Authorize(Roles = Members)]
    public Task<IActionResult> Rename(int universityId, int collegeId, CollegeNameRequest request, CancellationToken ct) =>
        WithViewer(async v => this.ToActionResult(await colleges.RenameCollegeAsync(v, universityId, collegeId, request.Name, ct), Ok), ct);

    /// <summary>
    /// Admin or the university's lead: every student of the university (optionally one college's). A college
    /// representative: their college's students. Read-only, with each student's activity.
    /// </summary>
    [HttpGet("api/universities/{universityId:int}/students")]
    [Authorize(Roles = Members)]
    public Task<IActionResult> Students(int universityId, [FromQuery] int? collegeId, [FromQuery] string? search, CancellationToken ct) =>
        WithViewer(async v => this.ToActionResult(await colleges.ListStudentsAsync(v, universityId, collegeId, search, ct), Ok), ct);

    /// <summary>
    /// Change a student's major directly (D56): the lead or an Admin to any of the university's majors; a college
    /// representative, for their college's students, to another major of the same college.
    /// </summary>
    [HttpPut("api/universities/{universityId:int}/students/{email}/major")]
    [Authorize(Roles = Members)]
    public Task<IActionResult> ChangeStudentMajor(int universityId, string email, ChangeStudentMajorRequest request, CancellationToken ct) =>
        WithViewer(async v => this.ToActionResult(await transfers.ChangeMajorAsync(v, universityId, email, request.MajorId, ct), Ok), ct);

    /// <summary>A college representative: ask to move one of their students to a major in another college (D56).</summary>
    [HttpPost("api/universities/{universityId:int}/major-transfers")]
    [Authorize(Roles = Members)]
    public Task<IActionResult> RequestTransfer(int universityId, RequestMajorTransferRequest request, CancellationToken ct) =>
        WithViewer(async v => this.ToActionResult(await transfers.RequestAsync(v, universityId, request, ct),
            r => StatusCode(StatusCodes.Status201Created, r)), ct);

    /// <summary>The lead or an Admin: every transfer of the university. A college representative: their college's.</summary>
    [HttpGet("api/universities/{universityId:int}/major-transfers")]
    [Authorize(Roles = Members)]
    public Task<IActionResult> ListTransfers(int universityId, [FromQuery] MajorTransferStatus? status, CancellationToken ct) =>
        WithViewer(async v => this.ToActionResult(await transfers.ListAsync(v, universityId, status, ct), Ok), ct);

    /// <summary>The receiving college's representatives, the lead or an Admin: accept; the student moves.</summary>
    [HttpPut("api/universities/{universityId:int}/major-transfers/{id:int}/accept")]
    [Authorize(Roles = Members)]
    public Task<IActionResult> AcceptTransfer(int universityId, int id, CancellationToken ct) =>
        WithViewer(async v => this.ToActionResult(await transfers.AcceptAsync(v, universityId, id, ct), Ok), ct);

    /// <summary>The receiving college's representatives, the lead or an Admin: decline.</summary>
    [HttpPut("api/universities/{universityId:int}/major-transfers/{id:int}/decline")]
    [Authorize(Roles = Members)]
    public Task<IActionResult> DeclineTransfer(int universityId, int id, TransferNoteRequest request, CancellationToken ct) =>
        WithViewer(async v => this.ToActionResult(await transfers.DeclineAsync(v, universityId, id, request.Note, ct), Ok), ct);

    /// <summary>The requesting college's representatives, the lead or an Admin: cancel a pending request.</summary>
    [HttpPut("api/universities/{universityId:int}/major-transfers/{id:int}/cancel")]
    [Authorize(Roles = Members)]
    public Task<IActionResult> CancelTransfer(int universityId, int id, TransferNoteRequest request, CancellationToken ct) =>
        WithViewer(async v => this.ToActionResult(await transfers.CancelAsync(v, universityId, id, request.Note, ct), Ok), ct);

    /// <summary>The college's representatives, the university's lead or an Admin: add a major.</summary>
    [HttpPost("api/colleges/{collegeId:int}/majors")]
    [Authorize(Roles = Members)]
    public Task<IActionResult> AddMajor(int collegeId, MajorRequest request, CancellationToken ct) =>
        WithViewer(async v => this.ToActionResult(await colleges.CreateMajorAsync(v, collegeId, request, ct),
            r => StatusCode(StatusCodes.Status201Created, r)), ct);

    /// <summary>Rename a major or change its category link (same people as adding).</summary>
    [HttpPut("api/colleges/{collegeId:int}/majors/{majorId:int}")]
    [Authorize(Roles = Members)]
    public Task<IActionResult> UpdateMajor(int collegeId, int majorId, MajorRequest request, CancellationToken ct) =>
        WithViewer(async v => this.ToActionResult(await colleges.UpdateMajorAsync(v, collegeId, majorId, request, ct), Ok), ct);

    /// <summary>Remove a major that no student has (same people as adding).</summary>
    [HttpDelete("api/colleges/{collegeId:int}/majors/{majorId:int}")]
    [Authorize(Roles = Members)]
    public Task<IActionResult> DeleteMajor(int collegeId, int majorId, CancellationToken ct) =>
        WithViewer(async v => this.ToActionResult(await colleges.DeleteMajorAsync(v, collegeId, majorId, ct), _ => NoContent()), ct);
}
