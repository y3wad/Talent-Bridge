using System.Security.Claims;
using backend.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace backend.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController(AuthService auth) : ControllerBase
{
    /// <summary>Registers a student of a partner university (flow 1). Others apply with an ID proof (flow 9).</summary>
    [HttpPost("register")]
    [AllowAnonymous]
    public async Task<IActionResult> Register(RegisterStudentRequest request, CancellationToken ct)
    {
        var outcome = await auth.RegisterStudentAsync(request, ct);
        return outcome switch
        {
            AuthOutcome.Success => StatusCode(StatusCodes.Status201Created, new { email = request.Email.Trim().ToLowerInvariant() }),
            AuthOutcome.UniversityNotFound => Problem(statusCode: 400, title: "University not found."),
            AuthOutcome.MajorNotFound => Problem(statusCode: 400, title: "Major not found at this university."),
            AuthOutcome.NotPartnerUniversity => Problem(statusCode: 400, title: "This university is not a partner. Apply with student ID verification instead."),
            AuthOutcome.EmailDomainMismatch => Problem(statusCode: 400, title: "Use your university email address."),
            AuthOutcome.EmailTaken => Problem(statusCode: 409, title: "This email is already registered."),
            _ => Problem(statusCode: 500)
        };
    }

    /// <summary>Logs in any role (flow 2). Returns an access token and a refresh token.</summary>
    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<IActionResult> Login(LoginRequest request, CancellationToken ct) =>
        ToResponse(await auth.LoginAsync(request, ct));

    /// <summary>Swaps a refresh token for a new pair; the old one stops working (flow 12).</summary>
    [HttpPost("refresh")]
    [AllowAnonymous]
    public async Task<IActionResult> Refresh(RefreshRequest request, CancellationToken ct) =>
        ToResponse(await auth.RefreshAsync(request.RefreshToken, ct));

    /// <summary>Revokes the given refresh token. The access token expires on its own.</summary>
    [HttpPost("logout")]
    [AllowAnonymous]
    public async Task<IActionResult> Logout(RefreshRequest request, CancellationToken ct)
    {
        await auth.LogoutAsync(request.RefreshToken, ct);
        return NoContent();
    }

    /// <summary>The logged-in account and its profile summary.</summary>
    [HttpGet("me")]
    [Authorize]
    public async Task<IActionResult> Me(CancellationToken ct)
    {
        var email = User.FindFirstValue(AuthClaims.Email);
        var me = email is null ? null : await auth.GetMeAsync(email, ct);
        return me is null ? Unauthorized() : Ok(me);
    }

    private IActionResult ToResponse(AuthResult result) => result.Outcome switch
    {
        AuthOutcome.Success => Ok(result.Tokens),
        AuthOutcome.ApplicationNotApproved => StatusCode(StatusCodes.Status403Forbidden, result.Application),
        AuthOutcome.AccountDisabled => Problem(statusCode: 403, title: "This account is disabled."),
        _ => Problem(statusCode: 401, title: "Invalid email or password.")
    };
}
