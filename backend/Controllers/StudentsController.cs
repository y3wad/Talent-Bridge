using backend.Auth;
using backend.Common;
using backend.Organizations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace backend.Controllers;

[ApiController]
[Route("api/students/me")]
[Authorize(Roles = Roles.Student)]
public class StudentsController(CollegeService colleges, ViewerResolver viewers) : ViewerController(viewers)
{
    /// <summary>
    /// Student: pick a first major from their university's list; it places them in its college (D55). Later changes go
    /// through the college's representatives; ID-verified students get theirs from an Admin or the lead (D56).
    /// </summary>
    [HttpPut("major")]
    public Task<IActionResult> SetMajor(SetMajorRequest request, CancellationToken ct) =>
        WithViewer(async v => this.ToActionResult(await colleges.SetStudentMajorAsync(v, request.MajorId, ct), Ok), ct);
}
