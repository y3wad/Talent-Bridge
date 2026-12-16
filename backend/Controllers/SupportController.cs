using backend.Auth;
using backend.Common;
using backend.Models;
using backend.Support;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace backend.Controllers;

/// <summary>
/// Support threads between representatives and TalentBridge staff (flow 11). Messages sent here are pushed through
/// the hub at /hubs/support exactly like messages sent through the hub.
/// </summary>
[ApiController]
[Route("api/support/threads")]
[Authorize]
public class SupportController(SupportService support, ViewerResolver viewers) : ViewerController(viewers)
{
    private const string Members = Roles.Representative + "," + Roles.Admin;

    /// <summary>Representative (for themself) or Admin (naming the representative): open a thread with its first message.</summary>
    [HttpPost]
    [Authorize(Roles = Members)]
    public Task<IActionResult> Open(OpenThreadRequest request, CancellationToken ct) =>
        WithViewer(async v => this.ToActionResult(await support.OpenAsync(v, request, ct), r => StatusCode(StatusCodes.Status201Created, r)), ct);

    /// <summary>
    /// Admins: every thread. Company representatives: their company's. A university's lead: all of its threads; its
    /// college representatives: their college's (D55). Most recent activity first.
    /// </summary>
    [HttpGet]
    [Authorize(Roles = Members)]
    public Task<IActionResult> List([FromQuery] SupportThreadStatus? status, CancellationToken ct) =>
        WithViewer(async v => Ok(await support.ListAsync(v, status, ct)), ct);

    /// <summary>One thread with all its messages (also how an offline client catches up).</summary>
    [HttpGet("{id:int}")]
    [Authorize(Roles = Members)]
    public Task<IActionResult> Get(int id, CancellationToken ct) =>
        WithViewer(async v => this.ToActionResult(await support.GetAsync(v, id, ct), Ok), ct);

    /// <summary>Send a message without the hub; it is pushed to the thread's group all the same.</summary>
    [HttpPost("{id:int}/messages")]
    [Authorize(Roles = Members)]
    public Task<IActionResult> Send(int id, SendMessageRequest request, CancellationToken ct) =>
        WithViewer(async v => this.ToActionResult(await support.AddMessageAsync(v, id, request.Body, ct), r => StatusCode(StatusCodes.Status201Created, r)), ct);

    /// <summary>Admin: take the thread, or give it to another Admin. Every Admin can still reply.</summary>
    [HttpPut("{id:int}/assign")]
    [Authorize(Roles = Roles.Admin)]
    public Task<IActionResult> Assign(int id, AssignThreadRequest request, CancellationToken ct) =>
        WithViewer(async v => this.ToActionResult(await support.AssignAsync(v, id, request.AdminId, ct), Ok), ct);

    /// <summary>Admin: close the thread; it becomes read-only.</summary>
    [HttpPut("{id:int}/close")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Close(int id, CancellationToken ct) =>
        this.ToActionResult(await support.CloseAsync(id, ct), Ok);

    /// <summary>Admin: reopen a closed thread, keeping its history.</summary>
    [HttpPut("{id:int}/reopen")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Reopen(int id, CancellationToken ct) =>
        this.ToActionResult(await support.ReopenAsync(id, ct), Ok);

    /// <summary>
    /// Move a university thread (D55): no college makes it university-wide (the college's representatives, the lead or
    /// an Admin); a college id moves it there (the lead or an Admin).
    /// </summary>
    [HttpPut("{id:int}/scope")]
    [Authorize(Roles = Members)]
    public Task<IActionResult> Move(int id, MoveThreadRequest request, CancellationToken ct) =>
        WithViewer(async v => this.ToActionResult(await support.MoveAsync(v, id, request.CollegeId, ct), Ok), ct);
}
