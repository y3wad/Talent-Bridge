using System.Security.Claims;
using backend.Auth;
using backend.Common;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace backend.Controllers;

/// <summary>
/// Two-factor authentication (D86): setting it up, signing in with a code or a recovery code, new recovery codes,
/// turning it off, and a reset by email for a student or an evaluator who lost everything (D108). Every code attempt is
/// limited per account and per IP address.
/// </summary>
[ApiController]
[Route("api/auth/2fa")]
public class TwoFactorController(TwoFactorService twoFactor, TwoFactorResetService resets, TwoFactorAttemptLimiter limits) : ControllerBase
{
    private const string PasswordChangedTitle = "Your password was changed. Sign in again.";
    private const string NormalOrTwoFactor = JwtBearerDefaults.AuthenticationScheme + "," + TwoFactorTokens.Scheme;

    private string Email => User.FindFirstValue(AuthClaims.Email)!;
    private string? Purpose => User.FindFirstValue(TwoFactorTokens.PurposeClaim);
    private string? PasswordStamp => User.FindFirstValue(TwoFactorTokens.PasswordClaim);
    private string Address => AuthRateLimitPolicies.ClientAddress(HttpContext)?.ToString() ?? "unknown";

    /// <summary>
    /// Whether 2FA is on, whether the role requires it, how many recovery codes are left, and whether to suggest it: to a
    /// Representative who has not turned it on and has not dismissed the suggestion (D123).
    /// </summary>
    [HttpGet]
    [Authorize]
    public async Task<IActionResult> Status(CancellationToken ct) =>
        await twoFactor.StatusAsync(Email, ct) is { } status ? Ok(status) : Unauthorized();

    /// <summary>The suggestion to turn 2FA on is not shown to this account again (D123). Turning it on stays possible.</summary>
    [HttpPost("suggestion/dismiss")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DismissSuggestion(CancellationToken ct)
    {
        await twoFactor.DismissSuggestionAsync(Email, ct);
        return NoContent();
    }

    /// <summary>
    /// Starts setup: a new secret as an otpauth:// URI, a key to type in, and a QR code (PNG, Base64 in JSON).
    /// Takes the setup token from login (a role that requires 2FA; no body needed) or a normal access token with the
    /// account's password in the body (D87). A wrong password counts against the account's code limit.
    /// </summary>
    [HttpPost("setup")]
    [Authorize(AuthenticationSchemes = NormalOrTwoFactor)]
    public async Task<IActionResult> Setup([FromBody(EmptyBodyBehavior = Microsoft.AspNetCore.Mvc.ModelBinding.EmptyBodyBehavior.Allow)] TwoFactorSetupRequest? request, CancellationToken ct)
    {
        if (Purpose is not (null or TwoFactorTokens.Setup))
            return Forbid();
        var passwordRequired = Purpose is null; // the setup token comes straight from a checked password
        if (passwordRequired)
        {
            if (limits.Blocked(Email, Address) is { } blocked)
                return TooMany(blocked);
            limits.Attempt(Address);
        }
        var result = await twoFactor.BeginSetupAsync(Email, request?.Password, passwordRequired, ct);
        switch (result.Outcome)
        {
            case TwoFactorOutcome.Success:
                if (passwordRequired)
                    limits.Succeeded(Email);
                return Ok(result.Value);
            case TwoFactorOutcome.InvalidPassword:
                limits.Failed(Email);
                return Problem(statusCode: 400, title: "Enter your password to set up two-factor authentication.");
            case TwoFactorOutcome.AlreadyEnabled:
                return Problem(statusCode: 409, title: "Two-factor authentication is already on.");
            default:
                return Problem(statusCode: 403, title: "This account is disabled.");
        }
    }

    /// <summary>
    /// The first valid code turns 2FA on. Returns the 10 recovery codes, shown only this once, and, after a setup
    /// token from login, the normal tokens. A setup token stops working when the password changes (401, D94).
    /// </summary>
    [HttpPost("confirm")]
    [Authorize(AuthenticationSchemes = NormalOrTwoFactor)]
    public async Task<IActionResult> Confirm(TwoFactorCodeRequest request, CancellationToken ct)
    {
        if (Purpose is not (null or TwoFactorTokens.Setup))
            return Forbid();
        if (limits.Blocked(Email, Address) is { } blocked)
            return TooMany(blocked);
        limits.Attempt(Address);
        var result = await twoFactor.ConfirmAsync(Email, request.Code, PasswordStamp, ct);
        switch (result.Outcome)
        {
            case TwoFactorOutcome.Success:
                limits.Succeeded(Email);
                return Ok(result.Value);
            case TwoFactorOutcome.InvalidCode:
                limits.Failed(Email);
                return Problem(statusCode: 400, title: "The code is not valid or was already used.");
            case TwoFactorOutcome.AlreadyEnabled:
                return Problem(statusCode: 409, title: "Two-factor authentication is already on.");
            case TwoFactorOutcome.NotStarted:
                return Problem(statusCode: 409, title: "Start the setup first.");
            case TwoFactorOutcome.PasswordChanged:
                return Problem(statusCode: 401, title: PasswordChangedTitle);
            default:
                return Problem(statusCode: 403, title: "This account is disabled.");
        }
    }

    /// <summary>
    /// After a correct password: a code from the app, or one recovery code, for the normal tokens. Answers 401 when the
    /// password changed since it was checked; the code stays used (D94).
    /// </summary>
    [HttpPost("verify")]
    [Authorize(AuthenticationSchemes = TwoFactorTokens.Scheme)]
    public async Task<IActionResult> Verify(TwoFactorVerifyRequest request, CancellationToken ct)
    {
        if (Purpose != TwoFactorTokens.Verify)
            return Forbid();
        if (string.IsNullOrWhiteSpace(request.Code) == string.IsNullOrWhiteSpace(request.RecoveryCode))
            return Problem(statusCode: 400, title: "Send either a code or a recovery code.");
        if (limits.Blocked(Email, Address) is { } blocked)
            return TooMany(blocked);
        limits.Attempt(Address);
        var result = await twoFactor.VerifyAsync(Email, PasswordStamp, request.Code, string.IsNullOrWhiteSpace(request.RecoveryCode) ? null : request.RecoveryCode, ct);
        switch (result.Outcome)
        {
            case TwoFactorOutcome.Success:
                limits.Succeeded(Email);
                return Ok(result.Value);
            case TwoFactorOutcome.InvalidCode:
                limits.Failed(Email);
                return Problem(statusCode: 401, title: "The code is not valid or was already used.");
            case TwoFactorOutcome.NotEnabled:
                return Problem(statusCode: 409, title: "Two-factor authentication is not on for this account. Sign in again.");
            case TwoFactorOutcome.PasswordChanged:
                return Problem(statusCode: 401, title: PasswordChangedTitle);
            default:
                return Problem(statusCode: 403, title: "This account is disabled.");
        }
    }

    /// <summary>A new set of 10 recovery codes for a current code; the old set stops working.</summary>
    [HttpPost("recovery-codes")]
    [Authorize]
    public async Task<IActionResult> RecoveryCodes(TwoFactorCodeRequest request, CancellationToken ct)
    {
        if (limits.Blocked(Email, Address) is { } blocked)
            return TooMany(blocked);
        limits.Attempt(Address);
        var result = await twoFactor.RegenerateRecoveryCodesAsync(Email, request.Code, ct);
        switch (result.Outcome)
        {
            case TwoFactorOutcome.Success:
                limits.Succeeded(Email);
                return Ok(new RecoveryCodesResponse(result.Value!));
            case TwoFactorOutcome.InvalidCode:
                limits.Failed(Email);
                return Problem(statusCode: 400, title: "The code is not valid or was already used.");
            default:
                return Problem(statusCode: 409, title: "Two-factor authentication is not on.");
        }
    }

    /// <summary>Turns 2FA off with the password and a current code. Not allowed for a role that requires it.</summary>
    [HttpPost("disable")]
    [Authorize]
    public async Task<IActionResult> Disable(TwoFactorDisableRequest request, CancellationToken ct)
    {
        if (limits.Blocked(Email, Address) is { } blocked)
            return TooMany(blocked);
        limits.Attempt(Address);
        var outcome = await twoFactor.DisableAsync(Email, request.Password, request.Code, ct);
        switch (outcome)
        {
            case TwoFactorOutcome.Success:
                limits.Succeeded(Email);
                return NoContent();
            case TwoFactorOutcome.InvalidPasswordOrCode:
                limits.Failed(Email);
                return Problem(statusCode: 400, title: "The password or the code is not valid.");
            case TwoFactorOutcome.RequiredForRole:
                return Problem(statusCode: 409, title: "Two-factor authentication is required for your role and cannot be turned off.");
            default:
                return Problem(statusCode: 409, title: "Two-factor authentication is not on.");
        }
    }

    /// <summary>
    /// For a student or an evaluator who lost the phone and the recovery codes (D108): sends a code to the account's email
    /// address. Takes the token of the sign-in step, so the password was right. Refused (409) for the other roles, while a
    /// reset is already waiting, and for 7 days after a password reset by email.
    /// </summary>
    [HttpPost("reset")]
    [Authorize(AuthenticationSchemes = TwoFactorTokens.Scheme)]
    [EnableRateLimiting(AuthRateLimitPolicies.TwoFactorReset)]
    [ProducesResponseType<EmailCodeResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> SendResetCode(TwoFactorResetRequest request, CancellationToken ct) => Purpose != TwoFactorTokens.Verify
        ? Forbid()
        : this.ToActionResult(await resets.SendCodeAsync(Email, request.Language, AuthRateLimitPolicies.ClientAddress(HttpContext), ct), Ok);

    /// <summary>
    /// The code from the email (D108). Two-factor authentication is turned off 48 hours later, at the time in the answer. A
    /// second email goes out first, with that time and a link to cancel; if it cannot be sent, nothing is changed (503).
    /// </summary>
    [HttpPost("reset/confirm")]
    [AllowAnonymous]
    [EnableRateLimiting(AuthRateLimitPolicies.TwoFactorResetConfirm)]
    [ProducesResponseType<TwoFactorResetResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ConfirmReset(ConfirmTwoFactorResetRequest request, CancellationToken ct) =>
        this.ToActionResult(await resets.ConfirmAsync(request, ct), Ok);

    /// <summary>
    /// Cancels a reset that still waits, with the secret from the link in the email (D108). Cancelling it again answers the
    /// same; once two-factor authentication is off it is too late (409).
    /// </summary>
    [HttpPost("reset/cancel")]
    [AllowAnonymous]
    [EnableRateLimiting(AuthRateLimitPolicies.TwoFactorResetConfirm)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> CancelReset(CancelTwoFactorResetRequest request, CancellationToken ct) =>
        this.ToActionResult(await resets.CancelAsync(request.Token, ct), _ => NoContent());

    private ObjectResult TooMany((string Title, TimeSpan Wait) blocked)
    {
        RateLimitAnswers.SetRetryAfter(Response, blocked.Wait);
        return Problem(statusCode: StatusCodes.Status429TooManyRequests, title: blocked.Title + RateLimitAnswers.TryAgainIn(blocked.Wait));
    }
}
