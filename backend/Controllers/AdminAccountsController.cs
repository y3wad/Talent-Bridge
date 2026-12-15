using System.Security.Claims;
using backend.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace backend.Controllers;

/// <summary>Admin-only account tools: staff profiles (UC40) and disabling or enabling accounts (UC39).</summary>
[ApiController]
[Route("api/admin")]
[Authorize(Roles = Roles.Admin)]
public class AdminAccountsController(StaffService staff) : ControllerBase
{
    [HttpGet("staff")]
    public async Task<IActionResult> ListStaff(CancellationToken ct) => Ok(await staff.ListStaffAsync(ct));

    [HttpPost("staff")]
    public async Task<IActionResult> CreateStaff(CreateStaffRequest request, CancellationToken ct)
    {
        var (result, created) = await staff.CreateStaffAsync(request, ct);
        return result == AccountChange.Success
            ? StatusCode(StatusCodes.Status201Created, created)
            : Problem(statusCode: 409, title: "This email is already registered.");
    }

    [HttpPost("accounts/{email}/disable")]
    public Task<IActionResult> Disable(string email, CancellationToken ct) => SetActive(email, false, ct);

    [HttpPost("accounts/{email}/enable")]
    public Task<IActionResult> Enable(string email, CancellationToken ct) => SetActive(email, true, ct);

    private async Task<IActionResult> SetActive(string email, bool isActive, CancellationToken ct)
    {
        var (result, account) = await staff.SetActiveAsync(email, isActive, User.FindFirstValue(AuthClaims.Email)!, ct);
        return result switch
        {
            AccountChange.Success => Ok(account),
            AccountChange.NotFound => Problem(statusCode: 404, title: "Account not found."),
            AccountChange.SelfChange => Problem(statusCode: 400, title: "You cannot disable or enable your own account."),
            _ => Problem(statusCode: 409)
        };
    }
}
