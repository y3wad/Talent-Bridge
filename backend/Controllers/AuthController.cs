using System.Security.Claims;
using backend.Auth;
using backend.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace backend.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController(AuthService auth, AuthAttemptLimiter limits, PasswordChangeService passwordChange, TwoFactorAttemptLimiter twoFactorLimits,
    EmailCodeService emailCodes, PasswordResetService passwordReset) : ControllerBase
{
    /// <summary>
    /// Sends a 6-digit code to the email address a student wants to register or apply with (D100), in Arabic or
    /// English, and returns the attempt that the code belongs to. Refuses what registration would refuse: another
    /// domain than the partner university's, a partner's domain without that university, a registered address, or one
    /// with an application waiting. A new code cancels the last one. Limited per email, per address and for the whole site.
    /// </summary>
    [HttpPost("email-code")]
    [AllowAnonymous]
    [EnableRateLimiting(AuthRateLimitPolicies.EmailCode)]
    [ProducesResponseType<EmailCodeResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> SendEmailCode(EmailCodeRequest request, CancellationToken ct) =>
        this.ToActionResult(await emailCodes.SendAsync(request, AuthRateLimitPolicies.ClientAddress(HttpContext), ct), Ok);

    /// <summary>
    /// Swaps the code for a proof that the address was confirmed, valid for one hour, which registration and the ID
    /// application ask for (D100). The code works once, for 15 minutes, with its own attempt, and allows 5 wrong tries.
    /// </summary>
    [HttpPost("email-code/confirm")]
    [AllowAnonymous]
    [EnableRateLimiting(AuthRateLimitPolicies.EmailCodeConfirm)]
    [ProducesResponseType<EmailProofResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ConfirmEmailCode(ConfirmEmailCodeRequest request, CancellationToken ct) =>
        this.ToActionResult(await emailCodes.ConfirmAsync(request.AttemptId!.Value, request.Code, ct), Ok);

    /// <summary>
    /// Registers a student of a partner university (flow 1), with the proof that their university email was confirmed
    /// (D100). Others apply with an ID proof (flow 9).
    /// Limited per address and per email (D70).
    /// </summary>
    [HttpPost("register")]
    [AllowAnonymous]
    [EnableRateLimiting(AuthRateLimitPolicies.Register)]
    public async Task<IActionResult> Register(RegisterStudentRequest request, CancellationToken ct)
    {
        if (limits.TryRegister(request.Email) is { } wait)
            return TooMany("Too many registration attempts for this email. ", wait);
        var outcome = await auth.RegisterStudentAsync(request, ct);
        return outcome switch
        {
            AuthOutcome.Success => StatusCode(StatusCodes.Status201Created, new { email = request.Email.Trim().ToLowerInvariant() }),
            AuthOutcome.UniversityNotFound => Problem(statusCode: 400, title: RegistrationProblems.UniversityNotFound),
            AuthOutcome.MajorNotFound => Problem(statusCode: 400, title: "Major not found at this university."),
            AuthOutcome.NotPartnerUniversity => Problem(statusCode: 400, title: "This university is not a partner. Apply with student ID verification instead."),
            AuthOutcome.EmailDomainMismatch => Problem(statusCode: 400, title: RegistrationProblems.UniversityEmailNeeded),
            AuthOutcome.EmailTaken => Problem(statusCode: 409, title: RegistrationProblems.EmailTaken),
            AuthOutcome.EmailNotConfirmed => Problem(statusCode: 403, title: RegistrationProblems.EmailNotConfirmed),
            AuthOutcome.EmailProofExpired => Problem(statusCode: 403, title: RegistrationProblems.EmailProofExpired),
            _ => Problem(statusCode: 500)
        };
    }

    /// <summary>
    /// Logs in any role (flow 2). Returns an access token and a refresh token, or, with two-factor authentication on or
    /// required (D86), only a short-lived 2FA token for <c>/api/auth/2fa/verify</c> or the setup endpoints. Limited per address; failed attempts
    /// are limited per email and address, and slowed down per email across addresses (D82).
    /// </summary>
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting(AuthRateLimitPolicies.Login)]
    public async Task<IActionResult> Login(LoginRequest request, CancellationToken ct)
    {
        var address = AuthRateLimitPolicies.ClientAddress(HttpContext)?.ToString() ?? "unknown";
        if (limits.LoginBlocked(request.Email, address) is { } wait)
            return TooMany("Too many sign-in attempts for this account. ", wait);
        var delay = limits.LoginDelay(request.Email);
        if (delay > TimeSpan.Zero)
            await Task.Delay(delay, ct);

        var result = await auth.LoginAsync(request, ct);
        if (result.Outcome == AuthOutcome.InvalidCredentials)
            limits.LoginFailed(request.Email, address);
        else if (result.Outcome is AuthOutcome.Success or AuthOutcome.TwoFactorRequired or AuthOutcome.TwoFactorSetupRequired)
            limits.LoginSucceeded(request.Email, address); // the password was right
        return ToResponse(result);
    }

    /// <summary>
    /// Swaps a refresh token for a new pair; the old one stops working (flow 12). Sent again within a few seconds of
    /// the swap (two tabs, a repeated request), the old token gets the same new refresh token with a new access token;
    /// later it ends every session of the account (D94). Limited per address (D70).
    /// </summary>
    [HttpPost("refresh")]
    [AllowAnonymous]
    [EnableRateLimiting(AuthRateLimitPolicies.Refresh)]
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

    /// <summary>
    /// Changes the password (D92): the current one, a new one, and a code from the authenticator app when two-factor
    /// authentication is on. Every refresh token of the account is revoked; the answer is a new token pair for the
    /// caller. A wrong password or code is 400, not 401, so a client does not take it for an ended session. Limited per
    /// address; failures are limited per account, together with the two-factor codes.
    /// </summary>
    [HttpPost("password")]
    [Authorize]
    [EnableRateLimiting(AuthRateLimitPolicies.Password)]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest request, CancellationToken ct)
    {
        var email = User.FindFirstValue(AuthClaims.Email)!;
        if (twoFactorLimits.AccountBlocked(email) is { } wait)
            return TooMany("Too many wrong passwords or codes for this account. ", wait);
        var result = await passwordChange.ChangeAsync(email, request, ct);
        switch (result.Outcome)
        {
            case PasswordChangeOutcome.Success:
                twoFactorLimits.Succeeded(email);
                return Ok(result.Tokens);
            case PasswordChangeOutcome.SamePassword:
                return Problem(statusCode: 400, title: "The new password must be different from the current one.");
            case PasswordChangeOutcome.PersonalPassword:
                return Problem(statusCode: 400, title: NewPassword.Personal);
            case PasswordChangeOutcome.CodeMissing:
                return Problem(statusCode: 400, title: "Enter the code from your authenticator app.");
            case PasswordChangeOutcome.InvalidPassword:
                twoFactorLimits.Failed(email);
                return Problem(statusCode: 400, title: "The current password is not correct.");
            case PasswordChangeOutcome.InvalidPasswordOrCode:
                twoFactorLimits.Failed(email);
                return Problem(statusCode: 400, title: "The current password or the code is not valid.");
            default:
                return Problem(statusCode: 403, title: "This account is disabled.");
        }
    }

    /// <summary>
    /// Sends a 6-digit code for a forgotten password (D103), in Arabic or English, and returns the attempt that it belongs
    /// to. The answer is the same and takes the same time when the address has no active account; no email goes out then.
    /// Limited per email, per address and for the whole site, together with the codes of registration.
    /// </summary>
    [HttpPost("password-reset")]
    [AllowAnonymous]
    [EnableRateLimiting(AuthRateLimitPolicies.PasswordReset)]
    [ProducesResponseType<EmailCodeResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> SendPasswordCode(PasswordResetRequest request, CancellationToken ct) =>
        this.ToActionResult(await passwordReset.SendAsync(request, AuthRateLimitPolicies.ClientAddress(HttpContext), ct), Ok);

    /// <summary>
    /// Sets a new password with the code from the email (D103). The code works once, for 15 minutes, with its own attempt,
    /// and allows 5 wrong tries. Every session of the account ends; two-factor authentication stays on, so the next
    /// sign-in still asks for its code.
    /// </summary>
    [HttpPost("password-reset/confirm")]
    [AllowAnonymous]
    [EnableRateLimiting(AuthRateLimitPolicies.PasswordResetConfirm)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ConfirmPasswordReset(ConfirmPasswordResetRequest request, CancellationToken ct) =>
        this.ToActionResult(await passwordReset.ConfirmAsync(request, ct), email =>
        {
            // Whoever forgot the password has often used up the wrong tries: the new one works at once.
            limits.LoginSucceeded(email, AuthRateLimitPolicies.ClientAddress(HttpContext)?.ToString() ?? "unknown");
            return NoContent();
        });

    /// <summary>
    /// The logged-in account and its profile summary. A student also gets the major, its college, and whether they may
    /// still choose the major themselves (`mayChooseMajor`); for everyone else these are null.
    /// </summary>
    [HttpGet("me")]
    [Authorize]
    public async Task<IActionResult> Me(CancellationToken ct)
    {
        var email = User.FindFirstValue(AuthClaims.Email);
        var me = email is null ? null : await auth.GetMeAsync(email, ct);
        return me is null ? Unauthorized() : Ok(me);
    }

    private ObjectResult TooMany(string reason, TimeSpan wait)
    {
        RateLimitAnswers.SetRetryAfter(Response, wait);
        return Problem(statusCode: StatusCodes.Status429TooManyRequests, title: reason + RateLimitAnswers.TryAgainIn(wait));
    }

    private IActionResult ToResponse(AuthResult result) => result.Outcome switch
    {
        AuthOutcome.Success => Ok(result.Tokens),
        AuthOutcome.TwoFactorRequired or AuthOutcome.TwoFactorSetupRequired when result.TwoFactor is not null => Ok(result.TwoFactor),
        AuthOutcome.ApplicationNotApproved => StatusCode(StatusCodes.Status403Forbidden, result.Application),
        AuthOutcome.AccountDisabled => Problem(statusCode: 403, title: "This account is disabled."),
        AuthOutcome.TwoFactorSetupRequired => Problem(statusCode: 401, title: "Two-factor authentication must be set up. Sign in again."),
        _ => Problem(statusCode: 401, title: "Invalid email or password.")
    };
}
