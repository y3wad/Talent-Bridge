using backend.Auth;
using backend.Common;
using backend.Organizations;
using backend.Students;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace backend.Controllers;

[ApiController]
[Route("api/students/me")]
[Authorize(Roles = Roles.Student)]
public class StudentsController(CollegeService colleges, StudentProfileService profiles, ViewerResolver viewers) : ViewerController(viewers)
{
    /// <summary>Student: the own profile, with the skills, which nobody else sees (D102).</summary>
    [HttpGet("profile")]
    public Task<IActionResult> Profile(CancellationToken ct) => WithViewer(async v => Ok(await profiles.GetAsync(v, ct)), ct);

    /// <summary>
    /// Student: replace the own skills, at most 20 (D102). Only names of <c>GET /api/skills</c> are accepted; a student cannot
    /// add new ones to that list.
    /// </summary>
    [HttpPut("skills")]
    public Task<IActionResult> SetSkills(StudentSkillsRequest request, CancellationToken ct) =>
        WithViewer(async v => this.ToActionResult(await profiles.SetSkillsAsync(v, request, ct), Ok), ct);

    /// <summary>
    /// Student: up to 12 skills to pick (D102): those that open challenges of the own field ask for, then common ones of the
    /// field.
    /// </summary>
    [HttpGet("skill-suggestions")]
    public Task<IActionResult> SkillSuggestions(CancellationToken ct) => WithViewer(async v => Ok(await profiles.SuggestAsync(v, ct)), ct);

    /// <summary>Student: end the setup walkthrough (D102). It needs at least one skill.</summary>
    [HttpPost("setup/finish")]
    public Task<IActionResult> FinishSetup(CancellationToken ct) =>
        WithViewer(async v => this.ToActionResult(await profiles.FinishSetupAsync(v, ct), Ok), ct);

    /// <summary>
    /// Student: pick a first major from their university's list; it places them in its college (D55). Later changes go
    /// through the college's representatives; ID-verified students get theirs from an Admin or the lead (D56).
    /// </summary>
    [HttpPut("major")]
    public Task<IActionResult> SetMajor(SetMajorRequest request, CancellationToken ct) =>
        WithViewer(async v => this.ToActionResult(await colleges.SetStudentMajorAsync(v, request.MajorId, ct), Ok), ct);
}
