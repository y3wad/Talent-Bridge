using System.Security.Claims;
using backend.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace backend.Controllers;

/// <summary>Admin-only account tools: staff profiles (UC40), the list of all accounts, disabling or enabling them (UC39), and archiving or deleting them (D130).</summary>
[ApiController]
[Route("api/admin")]
[Authorize(Roles = Roles.Admin)]
public class AdminAccountsController(StaffService staff, AccountArchiveService archive, TwoFactorService twoFactor) : ControllerBase
{
    /// <summary>Every Admin with the job title, by name. Disabled ones are in the list too, archived ones are not.</summary>
    [HttpGet("staff")]
    public async Task<IActionResult> ListStaff(CancellationToken ct) => Ok(await staff.ListStaffAsync(ct));

    /// <summary>Adds an Admin (UC40). The first sign-in with this password asks to set up two-factor authentication.</summary>
    [HttpPost("staff")]
    public async Task<IActionResult> CreateStaff(CreateStaffRequest request, CancellationToken ct)
    {
        var (result, created) = await staff.CreateStaffAsync(request, ct);
        return result == AccountChange.Success
            ? StatusCode(StatusCodes.Status201Created, created)
            : Problem(statusCode: 409, title: "This email is already registered.");
    }

    /// <summary>Changes an Admin's name and job title (D107), the own ones included. The email stays.</summary>
    [HttpPut("staff/{id:int}")]
    public async Task<IActionResult> UpdateStaff(int id, UpdateStaffRequest request, CancellationToken ct) =>
        await staff.UpdateStaffAsync(id, request, ct) is { } updated ? Ok(updated) : Problem(statusCode: 404, title: "Admin not found.");

    /// <summary>
    /// Every account, the newest first (D106). <c>search</c> looks in names and email addresses; <c>role</c>,
    /// <c>organizationId</c> and <c>active</c> narrow the list. <c>archived=true</c> lists the archived accounts, which are left
    /// out otherwise (D130). At most 50 on a page.
    /// </summary>
    [HttpGet("accounts")]
    public async Task<IActionResult> ListAccounts([FromQuery] AccountListQuery query, CancellationToken ct) =>
        Ok(await staff.ListAccountsAsync(query, ct));

    /// <summary>
    /// Disables an account (UC39): it is signed out everywhere at once and cannot sign in. Nothing is deleted. Not possible
    /// for your own account and the last Admin.
    /// </summary>
    [HttpPost("accounts/{email}/disable")]
    public Task<IActionResult> Disable(string email, CancellationToken ct) => SetActive(email, false, ct);

    /// <summary>Enables a disabled account again (UC39). Its owner signs in with the same password as before.</summary>
    [HttpPost("accounts/{email}/enable")]
    public Task<IActionResult> Enable(string email, CancellationToken ct) => SetActive(email, true, ct);

    /// <summary>
    /// Archives an account (D130): nobody can sign in with it, it is signed out everywhere at once, and no list shows it.
    /// Everything is kept, and shared work still shows the name. Not possible for your own account, the last Admin and a
    /// university's lead.
    /// </summary>
    [HttpPost("accounts/{email}/archive")]
    public async Task<IActionResult> Archive(string email, CancellationToken ct)
    {
        var (result, account) = await archive.ArchiveAsync(email, User.FindFirstValue(AuthClaims.Email)!, ct);
        return result == AccountChange.Success ? Ok(account) : Refuse(result, "You cannot archive or delete your own account.");
    }

    /// <summary>Restores an archived account (D130): it is in the lists again, and its owner signs in with the same password as before.</summary>
    [HttpPost("accounts/{email}/restore")]
    public async Task<IActionResult> Restore(string email, CancellationToken ct)
    {
        var (result, account) = await archive.RestoreAsync(email, ct);
        return result == AccountChange.Success ? Ok(account) : Refuse(result);
    }

    /// <summary>
    /// Deletes an account permanently, for when its owner asks for it (D130). This cannot be undone. The profile, the photo,
    /// the background, the skills, the notifications, the sessions and the ID application are removed. Work shared with
    /// others stays, with the name. Not possible for your own account, the last Admin and a university's lead.
    /// </summary>
    [HttpDelete("accounts/{email}")]
    public async Task<IActionResult> Delete(string email, CancellationToken ct)
    {
        var result = await archive.DeleteAsync(email, User.FindFirstValue(AuthClaims.Email)!, ct);
        return result == AccountChange.Success ? NoContent() : Refuse(result, "You cannot archive or delete your own account.");
    }

    /// <summary>
    /// Resets another account's two-factor authentication (D86): its secret and recovery codes are cleared, its
    /// sessions end, and the reset is recorded with the Admin and the time. A Representative's reset is confirmed
    /// with the organization's lead representative first (backend/Readme.md).
    /// </summary>
    [HttpPost("accounts/{email}/2fa/reset")]
    public async Task<IActionResult> ResetTwoFactor(string email, CancellationToken ct)
    {
        var outcome = await twoFactor.ResetByAdminAsync(User.FindFirstValue(AuthClaims.Email)!, email, ct);
        return outcome switch
        {
            TwoFactorOutcome.Success => NoContent(),
            TwoFactorOutcome.SelfReset => Problem(statusCode: 400, title: "You cannot reset your own two-factor authentication."),
            _ => Problem(statusCode: 404, title: "Account not found.")
        };
    }

    private async Task<IActionResult> SetActive(string email, bool isActive, CancellationToken ct)
    {
        var (result, account) = await staff.SetActiveAsync(email, isActive, User.FindFirstValue(AuthClaims.Email)!, ct);
        return result == AccountChange.Success ? Ok(account) : Refuse(result, "You cannot disable or enable your own account.");
    }

    private ObjectResult Refuse(AccountChange reason, string? ownAccount = null) => reason switch
    {
        AccountChange.SelfChange => Problem(statusCode: 400, title: ownAccount),
        AccountChange.Archived => Problem(statusCode: 409, title: "This account is archived. Restore it first."),
        AccountChange.LastAdmin => Problem(statusCode: 409, title: "This is the last Admin who can sign in. Add another Admin first."),
        AccountChange.UniversityLead => Problem(statusCode: 409, title: "This is the only lead of a university. Appoint another lead first."),
        _ => Problem(statusCode: 404, title: "Account not found.")
    };
}
