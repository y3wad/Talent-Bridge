using backend.Auth;
using backend.Challenges;
using backend.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace backend.Controllers;

/// <summary>Challenges: post, edit, close, browse, recommend, and Admin moderation (flows 3, 8, 10).</summary>
[ApiController]
[Route("api/challenges")]
[Authorize]
public class ChallengesController(ChallengeService challenges, RecommendationService recommendations, ViewerResolver viewers) : ViewerController(viewers)
{
    private const string Posters = Roles.Representative + "," + Roles.Evaluator;

    /// <summary>Admins manage every challenge but do not post (D62).</summary>
    private const string Managers = Posters + "," + Roles.Admin;

    /// <summary>Browse, search and filter the challenges you may see (UC9, UC10). Admins use status=PendingReview for the manual check queue.</summary>
    [HttpGet]
    public Task<IActionResult> List([FromQuery] ChallengeQuery query, CancellationToken ct) =>
        WithViewer(async v => Ok(await challenges.ListAsync(v, query, ct)), ct);

    /// <summary>Challenges ranked for the signed-in student (UC11).</summary>
    [HttpGet("recommended")]
    [Authorize(Roles = Roles.Student)]
    public Task<IActionResult> Recommended(CancellationToken ct) =>
        WithViewer(async v => Ok(await recommendations.GetAsync(v, ct)), ct);

    /// <summary>
    /// One challenge that you may see; 404 for any other. Students: open ones for their university, and those their team
    /// submitted to. The check of its text (moderation) is only shown to the organization that posted it and to Admins.
    /// </summary>
    [HttpGet("{id:guid}")]
    public Task<IActionResult> Get(Guid id, CancellationToken ct) =>
        WithViewer(async v => this.ToActionResult(await challenges.GetAsync(v, id, ct), Ok), ct);

    /// <summary>
    /// Post a challenge from the template (UC7). The response shows whether it is Open, Blocked (with reasons), PendingReview,
    /// or PendingUniversity: a company's challenge for one university opens when that university accepts (D135).
    /// </summary>
    [HttpPost]
    [Authorize(Roles = Posters)]
    public Task<IActionResult> Create(ChallengeRequest request, CancellationToken ct) =>
        WithViewer(async v => this.ToActionResult(await challenges.CreateAsync(v, request, ct),
            created => CreatedAtAction(nameof(Get), new { id = created.Id }, created)), ct);

    /// <summary>
    /// Edit a challenge (UC8). Every edit by the posting organization is checked again; an Admin edit opens it without checks, and Admins may also edit a closed challenge (D62).
    /// Neither replaces the university's answer (D135): another university gets a new request, and one that has accepted is told about the change.
    /// 409 when a company's challenge has teams and would go to other students.
    /// </summary>
    [HttpPut("{id:guid}")]
    [Authorize(Roles = Managers)]
    public Task<IActionResult> Update(Guid id, ChallengeRequest request, CancellationToken ct) =>
        WithViewer(async v => this.ToActionResult(await challenges.UpdateAsync(v, id, request, ct), Ok), ct);

    /// <summary>Close an open challenge to new submissions (UC8). The posting organization or an Admin (D62). 409 when it is not open: blocked, waiting for a review, or closed before (D118). When an Admin closes it, its representatives and its poster are told; before the deadline also the lead of a university that had accepted it (D136).</summary>
    [HttpPost("{id:guid}/close")]
    [Authorize(Roles = Managers)]
    public Task<IActionResult> Close(Guid id, CancellationToken ct) =>
        WithViewer(async v => this.ToActionResult(await challenges.CloseAsync(v, id, ct), Ok), ct);

    /// <summary>Give up a challenge that waits for a university or that it declined (UC71, D135). The posting organization or an Admin. It cannot be undone; an open challenge is closed instead. When an Admin withdraws it, its representatives and its poster are told (D136).</summary>
    [HttpPost("{id:guid}/withdraw")]
    [Authorize(Roles = Managers)]
    public Task<IActionResult> Withdraw(Guid id, CancellationToken ct) =>
        WithViewer(async v => this.ToActionResult(await challenges.WithdrawAsync(v, id, ct), Ok), ct);

    /// <summary>Choose the challenge's categories, for example when the classifier was unsure. The posting organization or an Admin (D62).</summary>
    [HttpPut("{id:guid}/categories")]
    [Authorize(Roles = Managers)]
    public Task<IActionResult> SetCategories(Guid id, SetCategoriesRequest request, CancellationToken ct) =>
        WithViewer(async v => this.ToActionResult(await challenges.SetCategoriesAsync(v, id, request, ct), Ok), ct);

    /// <summary>Admin: open a challenge the AI blocked by mistake (UC35). A company's challenge for one university goes to that university, unless it has accepted (D135).</summary>
    [HttpPost("{id:guid}/unblock")]
    [Authorize(Roles = Roles.Admin)]
    public Task<IActionResult> Unblock(Guid id, CancellationToken ct) =>
        WithViewer(async v => this.ToActionResult(await challenges.UnblockAsync(v, id, ct), Ok), ct);

    /// <summary>Admin: open or block a PendingReview challenge by hand while the AI service is unavailable (UC35). An approved challenge for one university goes to that university, unless it has accepted (D135).</summary>
    [HttpPut("{id:guid}/manual-review")]
    [Authorize(Roles = Roles.Admin)]
    public Task<IActionResult> ManualReview(Guid id, ManualReviewRequest request, CancellationToken ct) =>
        WithViewer(async v => this.ToActionResult(await challenges.ManualReviewAsync(v, id, request, ct), Ok), ct);
}
