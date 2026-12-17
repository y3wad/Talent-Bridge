using backend.Data;
using backend.Models;
using backend.Organizations;
using Microsoft.EntityFrameworkCore;

namespace backend.Auth;

public enum AuthOutcome
{
    Success,
    InvalidCredentials,
    AccountDisabled,
    ApplicationNotApproved,
    NotPartnerUniversity,
    EmailDomainMismatch,
    UniversityNotFound,
    MajorNotFound,
    EmailTaken,
    /// <summary>Correct password; a code is needed next (D86).</summary>
    TwoFactorRequired,
    /// <summary>Correct password for a role that must use 2FA but has not set it up (D86).</summary>
    TwoFactorSetupRequired
}

public record AuthResult(AuthOutcome Outcome, TokenResponse? Tokens = null, ApplicationStatusResponse? Application = null,
    TwoFactorChallengeResponse? TwoFactor = null)
{
    public static AuthResult Fail(AuthOutcome outcome) => new(outcome);
}

/// <summary>Registration, login, token refresh and logout (sequence flows 1, 2 and 12).</summary>
public class AuthService(AppDbContext db, PasswordService passwords, TokenService tokens, TwoFactorTokens twoFactorTokens, TwoFactorPolicy twoFactor)
{
    // Checked when no account or application matches, so a wrong email takes about as long as a wrong password.
    private static readonly Lazy<string> DummyHash = new(() => new PasswordService().Hash(Guid.NewGuid().ToString()));

    /// <summary>Flow 1: a student of a partner university registers with a matching university email.</summary>
    public async Task<AuthOutcome> RegisterStudentAsync(RegisterStudentRequest request, CancellationToken ct)
    {
        var email = EmailNormalizer.Normalize(request.Email);

        var university = await db.Organizations.FirstOrDefaultAsync(
            o => o.Id == request.OrganizationId && o.Type == OrganizationType.University, ct);
        if (university is null)
            return AuthOutcome.UniversityNotFound;
        if (!university.IsPartner || string.IsNullOrWhiteSpace(university.EmailDomain))
            return AuthOutcome.NotPartnerUniversity;
        if (!email.EndsWith("@" + university.EmailDomain.Trim().ToLowerInvariant(), StringComparison.Ordinal))
            return AuthOutcome.EmailDomainMismatch;
        if (request.MajorId is int majorId && !await db.Majors.AnyAsync(m => m.Id == majorId && m.College.UniversityId == university.Id, ct))
            return AuthOutcome.MajorNotFound;
        if (await db.Accounts.AnyAsync(a => a.Email == email, ct))
            return AuthOutcome.EmailTaken;

        var fullName = NameText.Clean(request.FullName); // spaces collapsed, as for other names (D68)
        db.Accounts.Add(new Account
        {
            Email = email,
            PasswordHash = passwords.Hash(request.Password),
            Role = AccountRole.Student,
            IsActive = true
        });
        db.Students.Add(new Student
        {
            Email = email,
            OrganizationId = university.Id,
            FullName = fullName,
            MajorId = request.MajorId,
            ProfileSetupCompleted = false
        });
        db.StudentVerifications.Add(StudentVerification.VerifiedByEmailDomain(email, fullName, university.Id));

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // Registered by a parallel request between the check above and this save.
            if (await db.Accounts.AsNoTracking().AnyAsync(a => a.Email == email, ct))
                return AuthOutcome.EmailTaken;
            throw;
        }
        return AuthOutcome.Success;
    }

    /// <summary>Flow 2: login for every role, plus the application status for applicants with no account yet.</summary>
    public async Task<AuthResult> LoginAsync(LoginRequest request, CancellationToken ct)
    {
        string email;
        try { email = EmailNormalizer.Normalize(request.Email); }
        catch (ArgumentException) { return AuthResult.Fail(AuthOutcome.InvalidCredentials); }

        var account = await db.Accounts.FirstOrDefaultAsync(a => a.Email == email, ct);
        if (account is null)
        {
            var application = await db.StudentVerifications
                .Where(v => v.Email == email && v.PasswordHash != null)
                .OrderByDescending(v => v.SubmittedAt)
                .FirstOrDefaultAsync(ct);

            if (application is not null && passwords.Verify(application.PasswordHash!, request.Password, out _))
                return new AuthResult(AuthOutcome.ApplicationNotApproved, Application: new ApplicationStatusResponse(
                    application.Status.ToString(), application.ReviewNote, application.SubmittedAt));

            if (application is null)
                passwords.Verify(DummyHash.Value, request.Password, out _);
            return AuthResult.Fail(AuthOutcome.InvalidCredentials);
        }

        if (!passwords.Verify(account.PasswordHash, request.Password, out var rehashNeeded))
            return AuthResult.Fail(AuthOutcome.InvalidCredentials);
        if (!account.IsActive)
            return AuthResult.Fail(AuthOutcome.AccountDisabled);

        if (rehashNeeded)
            account.PasswordHash = passwords.Hash(request.Password);

        // D86: with 2FA on, or required but not set up, the password alone gives only a short-lived 2FA token.
        if (account.TwoFactorEnabled || twoFactor.IsRequired(account.Role))
        {
            await db.SaveChangesAsync(ct);
            var (outcome, purpose, step) = account.TwoFactorEnabled
                ? (AuthOutcome.TwoFactorRequired, TwoFactorTokens.Verify, "Required")
                : (AuthOutcome.TwoFactorSetupRequired, TwoFactorTokens.Setup, "SetupRequired");
            var (token, expiresAt) = twoFactorTokens.Create(account, purpose);
            return new AuthResult(outcome, TwoFactor: new TwoFactorChallengeResponse(step, token, expiresAt, account.Email, account.Role.ToString()));
        }

        return new AuthResult(AuthOutcome.Success, await SignInAsync(account, ct));
    }

    /// <summary>Issues and saves a new token pair for an account that has passed every check.</summary>
    public async Task<TokenResponse> SignInAsync(Account account, CancellationToken ct)
    {
        var response = IssueTokens(account);
        await db.SaveChangesAsync(ct);
        return response;
    }

    /// <summary>
    /// Flow 12: swaps a refresh token for a new pair. The old token is revoked (rotation).
    /// Reusing a token that was already rotated revokes every token of the account, because it may have been stolen.
    /// </summary>
    public async Task<AuthResult> RefreshAsync(string refreshToken, CancellationToken ct)
    {
        var hash = TokenService.HashRefreshToken(refreshToken);
        var stored = await db.RefreshTokens.Include(t => t.Account).FirstOrDefaultAsync(t => t.TokenHash == hash, ct);
        if (stored is null)
            return AuthResult.Fail(AuthOutcome.InvalidCredentials);

        var now = DateTime.UtcNow;
        if (!stored.IsActive(now))
        {
            if (stored.ReplacedByTokenId is not null)
            {
                await RevokeAllAsync(stored.AccountEmail, ct);
                await db.SaveChangesAsync(ct);
            }
            return AuthResult.Fail(AuthOutcome.InvalidCredentials);
        }

        if (!stored.Account.IsActive)
        {
            await RevokeAllAsync(stored.AccountEmail, ct);
            await db.SaveChangesAsync(ct);
            return AuthResult.Fail(AuthOutcome.AccountDisabled);
        }

        // D86: sessions of a role that must use 2FA end until it is set up (for example right after the requirement).
        if (!stored.Account.TwoFactorEnabled && twoFactor.IsRequired(stored.Account.Role))
        {
            await RevokeAllAsync(stored.AccountEmail, ct);
            await db.SaveChangesAsync(ct);
            return AuthResult.Fail(AuthOutcome.TwoFactorSetupRequired);
        }

        var response = IssueTokens(stored.Account, out var replacement);
        stored.Revoke(replacement);
        await db.SaveChangesAsync(ct);
        return new AuthResult(AuthOutcome.Success, response);
    }

    /// <summary>Revokes one refresh token. Unknown or already revoked tokens are ignored.</summary>
    public async Task LogoutAsync(string refreshToken, CancellationToken ct)
    {
        var hash = TokenService.HashRefreshToken(refreshToken);
        var stored = await db.RefreshTokens.FirstOrDefaultAsync(t => t.TokenHash == hash, ct);
        if (stored is null || stored.RevokedAt is not null)
            return;
        stored.Revoke();
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Revokes every active refresh token of an account (used on disable and on token reuse). Caller saves.</summary>
    public async Task RevokeAllAsync(string accountEmail, CancellationToken ct)
    {
        var email = EmailNormalizer.Normalize(accountEmail);
        var active = await db.RefreshTokens.Where(t => t.AccountEmail == email && t.RevokedAt == null).ToListAsync(ct);
        foreach (var token in active)
            token.Revoke();
    }

    public async Task<MeResponse?> GetMeAsync(string email, CancellationToken ct)
    {
        var account = await db.Accounts.AsNoTracking()
            .Include(a => a.Admin).Include(a => a.Student).Include(a => a.Representative).Include(a => a.Evaluator)
            .FirstOrDefaultAsync(a => a.Email == email, ct);
        if (account is null)
            return null;

        return account.Role switch
        {
            AccountRole.Admin => new MeResponse(account.Email, Roles.Admin, account.Admin?.Name, null, null),
            AccountRole.Student => new MeResponse(account.Email, Roles.Student, account.Student?.FullName,
                account.Student?.OrganizationId, account.Student?.ProfileSetupCompleted),
            AccountRole.Representative => new MeResponse(account.Email, Roles.Representative, account.Representative?.Name,
                account.Representative?.OrganizationId, null),
            AccountRole.Evaluator => new MeResponse(account.Email, Roles.Evaluator, account.Evaluator?.Name,
                account.Evaluator?.OrganizationId, null),
            _ => new MeResponse(account.Email, account.Role.ToString(), null, null, null)
        };
    }

    private TokenResponse IssueTokens(Account account) => IssueTokens(account, out _);

    private TokenResponse IssueTokens(Account account, out RefreshToken refreshEntity)
    {
        var (accessToken, accessExpiresAt) = tokens.CreateAccessToken(account);
        var (refreshToken, entity) = tokens.CreateRefreshToken(account.Email);
        db.RefreshTokens.Add(entity);
        refreshEntity = entity;
        return new TokenResponse(accessToken, accessExpiresAt, refreshToken, entity.ExpiresAt, account.Email, account.Role.ToString());
    }
}
