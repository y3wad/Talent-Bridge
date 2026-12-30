using backend.Auth;
using backend.Common;
using backend.JobOffers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace backend.Controllers;

/// <summary>Job offers: send, list, answer and withdraw (flow 7, D21, D51).</summary>
[ApiController]
[Route("api/job-offers")]
[Authorize]
public class JobOffersController(JobOfferService offers, ViewerResolver viewers) : ViewerController(viewers)
{
    private const string Company = Roles.Representative + "," + Roles.Evaluator;

    /// <summary>Company representative or evaluator: send an offer to one or more students, optionally attached to a win.</summary>
    [HttpPost]
    [Authorize(Roles = Company)]
    public Task<IActionResult> Send(SendJobOfferRequest request, CancellationToken ct) =>
        WithViewer(async v => this.ToActionResult(await offers.SendAsync(v, request, ct),
            created => CreatedAtAction(nameof(Get), new { id = created.Id }, created)), ct);

    /// <summary>Your company's offers with every recipient's answer; Admins see all offers.</summary>
    [HttpGet]
    [Authorize(Roles = Company + "," + Roles.Admin)]
    public Task<IActionResult> Sent(CancellationToken ct) =>
        WithViewer(async v => Ok(await offers.ListSentAsync(v, ct)), ct);

    /// <summary>One offer with every recipient's answer, for the company that sent it and for Admins. 404 for others.</summary>
    [HttpGet("{id:int}")]
    [Authorize(Roles = Company + "," + Roles.Admin)]
    public Task<IActionResult> Get(int id, CancellationToken ct) =>
        WithViewer(async v => this.ToActionResult(await offers.GetAsync(v, id, ct), Ok), ct);

    /// <summary>Student: offers you received, with your own answer.</summary>
    [HttpGet("received")]
    [Authorize(Roles = Roles.Student)]
    public Task<IActionResult> Received(CancellationToken ct) =>
        WithViewer(async v => Ok(await offers.ListReceivedAsync(v, ct)), ct);

    /// <summary>Student: accept or decline an offer you received.</summary>
    [HttpPut("{id:int}/response")]
    [Authorize(Roles = Roles.Student)]
    public Task<IActionResult> Respond(int id, RespondJobOfferRequest request, CancellationToken ct) =>
        WithViewer(async v => this.ToActionResult(await offers.RespondAsync(v, id, request.Accept!.Value, ct), Ok), ct);

    /// <summary>Company representative or Admin: withdraw an offer from everyone who has not answered.</summary>
    [HttpPost("{id:int}/withdraw")]
    [Authorize(Roles = Company + "," + Roles.Admin)]
    public Task<IActionResult> Withdraw(int id, CancellationToken ct) =>
        WithViewer(async v => this.ToActionResult(await offers.WithdrawAsync(v, id, ct), Ok), ct);
}
