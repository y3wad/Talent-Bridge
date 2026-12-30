using backend.Auth;
using backend.Common;
using backend.Models;
using backend.Submissions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace backend.Controllers;

/// <summary>Submissions: submit, edit, view, and the student's profile list (flow 5, UC15–UC16).</summary>
[ApiController]
[Authorize]
public class SubmissionsController(SubmissionService submissions, ViewerResolver viewers) : ViewerController(viewers)
{
    private const string Reviewers = Roles.Representative + "," + Roles.Evaluator + "," + Roles.Admin;

    /// <summary>Submit a solution link for one of your teams.</summary>
    [HttpPost("api/challenges/{challengeId:guid}/submissions")]
    [Authorize(Roles = Roles.Student)]
    public Task<IActionResult> Submit(Guid challengeId, SubmitRequest request, CancellationToken ct) =>
        WithViewer(async v => this.ToActionResult(await submissions.SubmitAsync(v, challengeId, request, ct),
            created => CreatedAtAction(nameof(Get), new { id = created.Id }, created)), ct);

    /// <summary>Posting organization and Admins: a challenge's submissions, optionally by status.</summary>
    [HttpGet("api/challenges/{challengeId:guid}/submissions")]
    [Authorize(Roles = Reviewers)]
    public Task<IActionResult> ListForChallenge(Guid challengeId, [FromQuery] SubmissionStatus? status, CancellationToken ct) =>
        WithViewer(async v => this.ToActionResult(await submissions.ListForChallengeAsync(v, challengeId, status, ct), Ok), ct);

    /// <summary>Your teams' submissions, won or not, including ended challenges (your profile).</summary>
    [HttpGet("api/submissions/mine")]
    [Authorize(Roles = Roles.Student)]
    public Task<IActionResult> Mine(CancellationToken ct) =>
        WithViewer(async v => Ok(await submissions.ListMineAsync(v, ct)), ct);

    /// <summary>One submission, for its team's members, the organization that posted the challenge, and Admins. 404 for others.</summary>
    [HttpGet("api/submissions/{id:int}")]
    public Task<IActionResult> Get(int id, CancellationToken ct) =>
        WithViewer(async v => this.ToActionResult(await submissions.GetAsync(v, id, ct), Ok), ct);

    /// <summary>Replace the solution link before the deadline, while the submission is still Submitted.</summary>
    [HttpPut("api/submissions/{id:int}")]
    [Authorize(Roles = Roles.Student)]
    public Task<IActionResult> Update(int id, UpdateSubmissionRequest request, CancellationToken ct) =>
        WithViewer(async v => this.ToActionResult(await submissions.UpdateAsync(v, id, request, ct), Ok), ct);
}
