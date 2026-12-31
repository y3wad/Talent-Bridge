using backend.Auth;
using backend.Challenges;
using backend.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace backend.Controllers;

/// <summary>Companies' requests to a university to run a challenge together, as the university sees them (D135, flow 22).</summary>
[ApiController]
[Route("api/challenges/{id:guid}/collaboration")]
[Authorize(Roles = Roles.Representative + "," + Roles.Admin)]
public class CollaborationsController(CollaborationService collaborations, ViewerResolver viewers) : ViewerController(viewers)
{
    /// <summary>The requests to your university, the newest first (UC68). Admins see those of every university; withoutLead=true leaves the ones that wait for an Admin.</summary>
    [HttpGet("/api/collaborations")]
    public Task<IActionResult> List([FromQuery] CollaborationQuery query, CancellationToken ct) =>
        WithViewer(async v => Ok(await collaborations.ListAsync(v, query, ct)), ct);

    /// <summary>
    /// The request about one challenge and, once it is accepted, the teams, which of them have submitted, and the winner (UC70).
    /// The lead and Admins see every team, a college's representative those whose leader studies there; the numbers and the winner are for all of them.
    /// </summary>
    [HttpGet]
    public Task<IActionResult> Get(Guid id, CancellationToken ct) =>
        WithViewer(async v => this.ToActionResult(await collaborations.GetAsync(v, id, ct), Ok), ct);

    /// <summary>
    /// The university's lead: accept a request, which opens the challenge to your students (UC69). It cannot be undone. An Admin
    /// answers only while the university has no active lead. 409 when the company has changed the challenge since you read it, or its deadline has passed.
    /// </summary>
    [HttpPost("accept")]
    public Task<IActionResult> Accept(Guid id, AcceptCollaborationRequest request, CancellationToken ct) =>
        WithViewer(async v => this.ToActionResult(await collaborations.AcceptAsync(v, id, request, ct), Ok), ct);

    /// <summary>The university's lead: decline a request with a reason, which the company reads (UC69). An Admin answers only while the university has no active lead.</summary>
    [HttpPost("decline")]
    public Task<IActionResult> Decline(Guid id, DeclineCollaborationRequest request, CancellationToken ct) =>
        WithViewer(async v => this.ToActionResult(await collaborations.DeclineAsync(v, id, request, ct), Ok), ct);
}
