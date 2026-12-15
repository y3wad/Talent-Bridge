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
public class ChallengesController(ChallengeService challenges, RecommendationService recommendations, ViewerResolver viewers) : ControllerBase
{
    private const string Posters = Roles.Representative + "," + Roles.Evaluator;

    /// <summary>Browse, search and filter the challenges you may see (UC9, UC10). Admins use status=PendingReview for the manual check queue.</summary>
    [HttpGet]
    public Task<IActionResult> List([FromQuery] ChallengeQuery query, CancellationToken ct) =>
        WithViewer(async v => Ok(await challenges.ListAsync(v, query, ct)), ct);

    /// <summary>Challenges ranked for the signed-in student (UC11).</summary>
    [HttpGet("recommended")]
    [Authorize(Roles = Roles.Student)]
    public Task<IActionResult> Recommended(CancellationToken ct) =>
        WithViewer(async v => Ok(await recommendations.GetAsync(v, ct)), ct);

    [HttpGet("{id:guid}")]
    public Task<IActionResult> Get(Guid id, CancellationToken ct) =>
        WithViewer(async v => this.ToActionResult(await challenges.GetAsync(v, id, ct), Ok), ct);

    /// <summary>Post a challenge from the template (UC7). The response shows whether it is Open, Blocked (with reasons) or PendingReview.</summary>
    [HttpPost]
    [Authorize(Roles = Posters)]
    public Task<IActionResult> Create(ChallengeRequest request, CancellationToken ct) =>
        WithViewer(async v => this.ToActionResult(await challenges.CreateAsync(v, request, ct),
            created => CreatedAtAction(nameof(Get), new { id = created.Id }, created)), ct);

    /// <summary>Edit a challenge (UC8). Every edit is checked again.</summary>
    [HttpPut("{id:guid}")]
    [Authorize(Roles = Posters)]
    public Task<IActionResult> Update(Guid id, ChallengeRequest request, CancellationToken ct) =>
        WithViewer(async v => this.ToActionResult(await challenges.UpdateAsync(v, id, request, ct), Ok), ct);

    /// <summary>Close a challenge to new submissions (UC8).</summary>
    [HttpPost("{id:guid}/close")]
    [Authorize(Roles = Posters)]
    public Task<IActionResult> Close(Guid id, CancellationToken ct) =>
        WithViewer(async v => this.ToActionResult(await challenges.CloseAsync(v, id, ct), Ok), ct);

    /// <summary>Choose the challenge's categories, for example when the classifier was unsure.</summary>
    [HttpPut("{id:guid}/categories")]
    [Authorize(Roles = Posters)]
    public Task<IActionResult> SetCategories(Guid id, SetCategoriesRequest request, CancellationToken ct) =>
        WithViewer(async v => this.ToActionResult(await challenges.SetCategoriesAsync(v, id, request, ct), Ok), ct);

    /// <summary>Admin: open a challenge the AI blocked by mistake (UC35).</summary>
    [HttpPost("{id:guid}/unblock")]
    [Authorize(Roles = Roles.Admin)]
    public Task<IActionResult> Unblock(Guid id, CancellationToken ct) =>
        WithViewer(async v => this.ToActionResult(await challenges.UnblockAsync(v, id, ct), Ok), ct);

    /// <summary>Admin: open or block a PendingReview challenge by hand while the AI service is unavailable (UC35).</summary>
    [HttpPut("{id:guid}/manual-review")]
    [Authorize(Roles = Roles.Admin)]
    public Task<IActionResult> ManualReview(Guid id, ManualReviewRequest request, CancellationToken ct) =>
        WithViewer(async v => this.ToActionResult(await challenges.ManualReviewAsync(v, id, request, ct), Ok), ct);

    private async Task<IActionResult> WithViewer(Func<Viewer, Task<IActionResult>> action, CancellationToken ct)
    {
        var viewer = await viewers.ResolveAsync(User, ct);
        return viewer is null ? Problem(statusCode: 403, title: "This account has no profile.") : await action(viewer);
    }
}
