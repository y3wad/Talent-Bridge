using backend.Auth;
using backend.Common;
using backend.Models;
using backend.Organizations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace backend.Controllers;

/// <summary>
/// Organizations and their representatives (UC33, D22, D55). Admins manage organizations and appoint a university's
/// lead representative; the lead adds its college representatives, moves them between colleges and disables them.
/// </summary>
[ApiController]
[Route("api/organizations")]
[Authorize]
public class OrganizationsController(OrganizationService organizations, ViewerResolver viewers) : ViewerController(viewers)
{
    private const string Members = Roles.Representative + "," + Roles.Admin;

    /// <summary>Admin: every company and university, by name, optionally of one type or matching a name.</summary>
    [HttpGet]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> List([FromQuery] OrganizationType? type, [FromQuery] string? search, CancellationToken ct) =>
        Ok(await organizations.ListAsync(type, search, ct));

    /// <summary>Admin (any) or representative (their own): the organization with its representatives and colleges.</summary>
    [HttpGet("{id:int}")]
    [Authorize(Roles = Members)]
    public Task<IActionResult> Get(int id, CancellationToken ct) =>
        WithViewer(async v => this.ToActionResult(await organizations.GetAsync(v, id, ct), Ok), ct);

    /// <summary>Admin: add a company or university.</summary>
    [HttpPost]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Create(CreateOrganizationRequest request, CancellationToken ct) =>
        this.ToActionResult(await organizations.CreateAsync(request, ct), r => StatusCode(StatusCodes.Status201Created, r));

    /// <summary>Admin: change an organization's name, city, partner flag or email domain.</summary>
    [HttpPut("{id:int}")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Update(int id, UpdateOrganizationRequest request, CancellationToken ct) =>
        this.ToActionResult(await organizations.UpdateAsync(id, request, ct), Ok);

    /// <summary>
    /// Admin: add any representative, including a university's lead. The university's lead: add a college
    /// representative.
    /// </summary>
    [HttpPost("{id:int}/representatives")]
    [Authorize(Roles = Members)]
    public Task<IActionResult> AddRepresentative(int id, CreateRepresentativeRequest request, CancellationToken ct) =>
        WithViewer(async v => this.ToActionResult(await organizations.AddRepresentativeAsync(v, id, request, ct),
            r => StatusCode(StatusCodes.Status201Created, r)), ct);

    /// <summary>Admin or the university's lead: move a college representative to another college.</summary>
    [HttpPut("{id:int}/representatives/{representativeId:int}/college")]
    [Authorize(Roles = Members)]
    public Task<IActionResult> SetCollege(int id, int representativeId, SetRepresentativeCollegeRequest request, CancellationToken ct) =>
        WithViewer(async v => this.ToActionResult(await organizations.SetCollegeAsync(v, id, representativeId, request.CollegeId, ct), Ok), ct);

    /// <summary>Admin, or the university's lead for its college representatives: disable or enable the account.</summary>
    [HttpPut("{id:int}/representatives/{representativeId:int}/active")]
    [Authorize(Roles = Members)]
    public Task<IActionResult> SetActive(int id, int representativeId, SetActiveRequest request, CancellationToken ct) =>
        WithViewer(async v => this.ToActionResult(await organizations.SetActiveAsync(v, id, representativeId, request.IsActive, ct), Ok), ct);

    /// <summary>Admin: make a representative the university's lead; the current lead moves to a college or is removed.</summary>
    [HttpPut("{id:int}/lead")]
    [Authorize(Roles = Roles.Admin)]
    public Task<IActionResult> AppointLead(int id, AppointLeadRequest request, CancellationToken ct) =>
        WithViewer(async v => this.ToActionResult(await organizations.AppointLeadAsync(v, id, request, ct), Ok), ct);
}
