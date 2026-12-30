using backend.Auth;
using backend.Common;
using backend.Models;
using backend.Teams;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace backend.Controllers;

/// <summary>
/// Teams formed for one challenge: create, rename, invite, remove, leave (flow 4, UC12–UC14, D46), and representing a
/// university (D47).
/// </summary>
[ApiController]
[Route("api/teams")]
[Authorize]
public class TeamsController(TeamService teams, ViewerResolver viewers) : ViewerController(viewers)
{
    /// <summary>Form a team for a challenge you can browse. You become its leader. One team per student and challenge.</summary>
    [HttpPost("/api/challenges/{challengeId:guid}/teams")]
    [Authorize(Roles = Roles.Student)]
    public Task<IActionResult> Create(Guid challengeId, CreateTeamRequest request, CancellationToken ct) =>
        WithViewer(async v => this.ToActionResult(await teams.CreateAsync(v, challengeId, request, ct),
            team => CreatedAtAction(nameof(Get), new { id = team.Id }, team)), ct);

    /// <summary>The teams you are a member of, newest first. Filter by challenge to get your team for it.</summary>
    [HttpGet]
    [Authorize(Roles = Roles.Student)]
    public Task<IActionResult> Mine([FromQuery] Guid? challengeId, CancellationToken ct) =>
        WithViewer(async v => Ok(await teams.ListMineAsync(v, challengeId, ct)), ct);

    /// <summary>
    /// One team: members see their own teams, Admins any team, and representatives of the university a team asked to
    /// represent see that team.
    /// </summary>
    [HttpGet("{id:guid}")]
    [Authorize(Roles = Roles.Student + "," + Roles.Representative + "," + Roles.Admin)]
    public Task<IActionResult> Get(Guid id, CancellationToken ct) =>
        WithViewer(async v => this.ToActionResult(await teams.GetAsync(v, id, ct), Ok), ct);

    /// <summary>Leader: rename the team while it is forming.</summary>
    [HttpPut("{id:guid}")]
    [Authorize(Roles = Roles.Student)]
    public Task<IActionResult> Rename(Guid id, RenameTeamRequest request, CancellationToken ct) =>
        WithViewer(async v => this.ToActionResult(await teams.RenameAsync(v, id, request, ct), Ok), ct);

    /// <summary>Leader: invite a student by email while the team is forming. The student joins only by accepting.</summary>
    [HttpPost("{id:guid}/invitations")]
    [Authorize(Roles = Roles.Student)]
    public Task<IActionResult> Invite(Guid id, InviteRequest request, CancellationToken ct) =>
        WithViewer(async v => this.ToActionResult(await teams.InviteAsync(v, id, request, ct),
            invitation => StatusCode(StatusCodes.Status201Created, invitation)), ct);

    /// <summary>Leader: cancel a pending invitation.</summary>
    [HttpDelete("{id:guid}/invitations/{invitationId:int}")]
    [Authorize(Roles = Roles.Student)]
    public Task<IActionResult> CancelInvitation(Guid id, int invitationId, CancellationToken ct) =>
        WithViewer(async v => this.ToActionResult(await teams.CancelInvitationAsync(v, id, invitationId, ct), Ok), ct);

    /// <summary>Leader: remove a member while the team is forming.</summary>
    [HttpDelete("{id:guid}/members/{email}")]
    [Authorize(Roles = Roles.Student)]
    public Task<IActionResult> RemoveMember(Guid id, string email, CancellationToken ct) =>
        WithViewer(async v => this.ToActionResult(await teams.RemoveMemberAsync(v, id, email, ct), Ok), ct);

    /// <summary>Member: leave the team while it is forming. The leader cannot leave.</summary>
    [HttpPost("{id:guid}/leave")]
    [Authorize(Roles = Roles.Student)]
    public Task<IActionResult> Leave(Guid id, CancellationToken ct) =>
        WithViewer(async v => this.ToActionResult(await teams.LeaveAsync(v, id, ct), _ => NoContent()), ct);

    /// <summary>
    /// Leader: ask to represent your university. Every member must be from it; a representative of the university decides.
    /// </summary>
    [HttpPost("{id:guid}/representation")]
    [Authorize(Roles = Roles.Student)]
    public Task<IActionResult> RequestRepresentation(Guid id, CancellationToken ct) =>
        WithViewer(async v => this.ToActionResult(await teams.RequestRepresentationAsync(v, id, ct), Ok), ct);

    /// <summary>Leader: withdraw the request, or give up an approved representation, while the team is forming.</summary>
    [HttpDelete("{id:guid}/representation")]
    [Authorize(Roles = Roles.Student)]
    public Task<IActionResult> WithdrawRepresentation(Guid id, CancellationToken ct) =>
        WithViewer(async v => this.ToActionResult(await teams.WithdrawRepresentationAsync(v, id, ct), Ok), ct);

    /// <summary>The lead, or a representative of the college of the team leader's major (D66): approve a team's pending request to represent your university.</summary>
    [HttpPost("{id:guid}/representation/approve")]
    [Authorize(Roles = Roles.Representative)]
    public Task<IActionResult> ApproveRepresentation(Guid id, CancellationToken ct) =>
        WithViewer(async v => this.ToActionResult(await teams.DecideRepresentationAsync(v, id, approve: true, ct), Ok), ct);

    /// <summary>The lead, or a representative of the college of the team leader's major (D66): decline a team's pending request to represent your university.</summary>
    [HttpPost("{id:guid}/representation/decline")]
    [Authorize(Roles = Roles.Representative)]
    public Task<IActionResult> DeclineRepresentation(Guid id, CancellationToken ct) =>
        WithViewer(async v => this.ToActionResult(await teams.DecideRepresentationAsync(v, id, approve: false, ct), Ok), ct);

    /// <summary>The lead (all) or a college representative (their college's students, D66): teams asking to represent your university (pending unless a status is given).</summary>
    [HttpGet("/api/representation-requests")]
    [Authorize(Roles = Roles.Representative)]
    public Task<IActionResult> RepresentationRequests([FromQuery] RepresentationStatus? status, CancellationToken ct) =>
        WithViewer(async v => Ok(await teams.ListRepresentationRequestsAsync(v, status, ct)), ct);
}

/// <summary>Invitations sent to the signed-in student (D42).</summary>
[ApiController]
[Route("api/invitations")]
[Authorize(Roles = Roles.Student)]
public class InvitationsController(TeamService teams, ViewerResolver viewers) : ViewerController(viewers)
{
    /// <summary>Your pending invitations, each with the challenge the team is for.</summary>
    [HttpGet]
    public Task<IActionResult> Mine(CancellationToken ct) =>
        WithViewer(async v => Ok(await teams.ListMyInvitationsAsync(v, ct)), ct);

    /// <summary>Accept: you join the team. Returns the team.</summary>
    [HttpPost("{id:int}/accept")]
    public Task<IActionResult> Accept(int id, CancellationToken ct) =>
        WithViewer(async v => this.ToActionResult(await teams.AcceptAsync(v, id, ct), Ok), ct);

    /// <summary>Decline: you stay out of the team, and its leader is told.</summary>
    [HttpPost("{id:int}/decline")]
    public Task<IActionResult> Decline(int id, CancellationToken ct) =>
        WithViewer(async v => this.ToActionResult(await teams.DeclineAsync(v, id, ct), Ok), ct);
}
