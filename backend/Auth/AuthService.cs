using backend.Data;
using backend.Models;
using backend.Organizations;
using backend.Support;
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
    /// <summary>No proof that the address was confirmed, or one for another address (D100).</summary>
    EmailNotConfirmed,
    EmailProofExpired,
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
public class AuthService(AppDbContext db, PasswordService passwords, TokenService tokens, TwoFactorTokens twoFactorTokens, TwoFactorPolicy twoFactor, EmailProofs emailProofs,
    TwoFactorResetRules twoFactorResets)
{
    // Checked when no account or application matches, so a wrong email takes about as long as a wrong password.
    private static readonly Lazy<string> DummyHash = new(() => new PasswordService().Hash(Guid.NewGuid().ToString()));

    /// <summary>Flow 1: a student of a partner university registers with a matching university email they have confirmed (D100).</summary>
    public async Task<AuthOutcome> RegisterStudentAsync(RegisterStudentRequest request, CancellationToken ct)
    {
        var email = EmailNormalizer.Normalize(request.Email);
        switch (await emailProofs.CheckAsync(request.EmailProof, email))
        {
            case EmailProofState.NotValid: return AuthOutcome.EmailNotConfirmed;
            case EmailProofState.Expired: return AuthOutcome.EmailProofExpired;
        }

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

        var found = await db.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Email == email, ct);
        if (found is null)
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

        if (!passwords.Verify(found.PasswordHash, request.Password, out var rehashNeeded))
            return AuthResult.Fail(AuthOutcome.InvalidCredentials);
        var rehashed = rehashNeeded ? passwords.Hash(request.Password) : null;

        // D94: from here on nobody else changes this account's sessions, and what was just checked is checked again.
        await using var locked = await AccountLock.TakeAsync(db, email, ct);
        if (locked is null || !IsStillThePassword(locked.Account, found.PasswordHash, request.Password))
            return AuthResult.Fail(AuthOutcome.InvalidCredentials);
        var account = locked.Account;
        if (!account.IsActive)
            return AuthResult.Fail(AuthOutcome.AccountDisabled);
        if (rehashed is not null && account.PasswordHash == found.PasswordHash)
            account.PasswordHash = rehashed;

        // D86: with 2FA on, or required but not set up, the password alone gives only a short-lived 2FA token.
        if (account.TwoFactorEnabled || twoFactor.IsRequired(account.Role))
        {
            await db.SaveChangesAsync(ct);
            await locked.CommitAsync(ct);
            var selfReset = account.TwoFactorEnabled ? await twoFactorResets.ForAsync(account, ct) : null; // D108
            var (outcome, purpose, step) = account.TwoFactorEnabled
                ? (AuthOutcome.TwoFactorRequired, TwoFactorTokens.Verify, "Required")
                : (AuthOutcome.TwoFactorSetupRequired, TwoFactorTokens.Setup, "SetupRequired");
            var (token, expiresAt) = twoFactorTokens.Create(account, purpose);
            return new AuthResult(outcome, TwoFactor: new TwoFactorChallengeResponse(step, token, expiresAt, account.Email, account.Role.ToString(), selfReset));
        }

        return new AuthResult(AuthOutcome.Success, await SignInAsync(locked, ct));
    }

    /// <summary>
    /// True when <paramref name="password"/>, checked against <paramref name="checkedHash"/> before the lock, is still
    /// the account's password. The hash can also change without the password (a rehash by another sign-in), so a
    /// different one is checked again.
    /// </summary>
    public bool IsStillThePassword(Account account, string checkedHash, string password) =>
        account.PasswordHash == checkedHash || passwords.Verify(account.PasswordHash, password, out _);

    /// <summary>Signs in an account that has passed every check: notes the time (D106) and starts its session.</summary>
    public async Task<TokenResponse> SignInAsync(AccountLock locked, CancellationToken ct)
    {
        // Accounts older than the column have no time yet, but their tokens show that they were here before.
        var email = locked.Account.Email;
        var first = locked.Account.LastSignInAt is null && !await db.RefreshTokens.AnyAsync(t => t.AccountEmail == email, ct);
        locked.Account.LastSignInAt = DateTime.UtcNow;
        return await StartSessionAsync(locked, ct) with { FirstSignIn = first };
    }

    /// <summary>
    /// Issues a new token pair, saves it with the caller's other changes, and commits. Asks for the lock so that no
    /// session starts without it (D94).
    /// </summary>
    public async Task<TokenResponse> StartSessionAsync(AccountLock locked, CancellationToken ct)
    {
        var (refreshToken, entity) = tokens.CreateRefreshToken(locked.Account.Email);
        db.RefreshTokens.Add(entity);
        await db.SaveChangesAsync(ct);
        await locked.CommitAsync(ct);
        return Pair(locked.Account, refreshToken, entity);
    }

    /// <summary>
    /// Flow 12: swaps a refresh token for a new pair. The old token is revoked (rotation). Using a swapped token again
    /// within a few seconds (another tab, a repeated request) gives the same successor with a new access token (D94);
    /// after that it revokes every token of the account, because the token may have been stolen.
    /// </summary>
    public async Task<AuthResult> RefreshAsync(string refreshToken, CancellationToken ct)
    {
        var hash = TokenService.HashRefreshToken(refreshToken);
        var email = await db.RefreshTokens.Where(t => t.TokenHash == hash).Select(t => t.AccountEmail).FirstOrDefaultAsync(ct);
        if (email is null)
            return AuthResult.Fail(AuthOutcome.InvalidCredentials);

        // The tokens are read only after the account's row is held, so a second refresh sees the first one's swap.
        await using var locked = await AccountLock.TakeAsync(db, email, ct);
        var stored = locked is null ? null
            : await db.RefreshTokens.Include(t => t.ReplacedByToken).FirstOrDefaultAsync(t => t.TokenHash == hash, ct);
        if (locked is null || stored is null)
            return AuthResult.Fail(AuthOutcome.InvalidCredentials);

        var now = DateTime.UtcNow;
        string? repeated = null;
        if (!stored.IsActive(now))
        {
            if (stored.ReplacedByTokenId is null)
                return AuthResult.Fail(AuthOutcome.InvalidCredentials); // signed out, ended or expired
            repeated = tokens.RepeatSuccessor(stored, refreshToken, now);
            if (repeated is null)
                return await EndEverySessionAsync(locked, AuthOutcome.InvalidCredentials, ct);
        }

        if (!locked.Account.IsActive)
            return await EndEverySessionAsync(locked, AuthOutcome.AccountDisabled, ct);

        // D86: sessions of a role that must use 2FA end until it is set up (for example right after the requirement).
        if (!locked.Account.TwoFactorEnabled && twoFactor.IsRequired(locked.Account.Role))
            return await EndEverySessionAsync(locked, AuthOutcome.TwoFactorSetupRequired, ct);

        if (repeated is not null)
            return new AuthResult(AuthOutcome.Success, Pair(locked.Account, repeated, stored.ReplacedByToken!));

        var (successor, entity) = tokens.CreateSuccessor(refreshToken, email);
        db.RefreshTokens.Add(entity);
        stored.Revoke(entity);
        await db.SaveChangesAsync(ct);
        await locked.CommitAsync(ct);
        return new AuthResult(AuthOutcome.Success, Pair(locked.Account, successor, entity));
    }

    private async Task<AuthResult> EndEverySessionAsync(AccountLock locked, AuthOutcome outcome, CancellationToken ct)
    {
        await RevokeAllAsync(locked, ct);
        await db.SaveChangesAsync(ct);
        await locked.CommitAsync(ct);
        return AuthResult.Fail(outcome);
    }

    /// <summary>Revokes one refresh token. Unknown or already revoked tokens are ignored.</summary>
    public async Task LogoutAsync(string refreshToken, CancellationToken ct)
    {
        var hash = TokenService.HashRefreshToken(refreshToken);
        var email = await db.RefreshTokens.Where(t => t.TokenHash == hash).Select(t => t.AccountEmail).FirstOrDefaultAsync(ct);
        if (email is null)
            return;
        await using var locked = await AccountLock.TakeAsync(db, email, ct);
        var stored = await db.RefreshTokens.FirstOrDefaultAsync(t => t.TokenHash == hash, ct);
        if (locked is null || stored is null || stored.RevokedAt is not null)
            return;
        stored.Revoke();
        await db.SaveChangesAsync(ct);
        await locked.CommitAsync(ct);
    }

    /// <summary>
    /// Revokes every active refresh token of an account (on disable, password change, 2FA reset and token reuse).
    /// Asks for the lock so that no refresh or sign-in slips past it (D94). The caller saves and commits.
    /// </summary>
    public async Task RevokeAllAsync(AccountLock locked, CancellationToken ct)
    {
        var email = locked.Account.Email;
        var active = await db.RefreshTokens.Where(t => t.AccountEmail == email && t.RevokedAt == null).ToListAsync(ct);
        foreach (var token in active)
            token.Revoke();
    }

    public async Task<MeResponse?> GetMeAsync(string email, CancellationToken ct)
    {
        var account = await db.Accounts.AsNoTracking()
            .Include(a => a.Admin).Include(a => a.Student!.Major!.College).Include(a => a.Representative).Include(a => a.Evaluator)
            .FirstOrDefaultAsync(a => a.Email == email, ct);
        if (account is null)
            return null;
        var major = account.Student?.Major;

        return account.Role switch
        {
            AccountRole.Admin => new MeResponse(account.Email, Roles.Admin, account.Admin?.Name, null, null),
            AccountRole.Student => new MeResponse(account.Email, Roles.Student, account.Student?.FullName,
                account.Student?.OrganizationId, account.Student?.ProfileSetupCompleted,
                major is null ? null : new MajorRef(major.Id, major.Name),
                major is null ? null : new CollegeRef(major.College.Id, major.College.Name),
                major is null && !await db.HasCheckedMajorAsync(email, ct)),
            AccountRole.Representative => new MeResponse(account.Email, Roles.Representative, account.Representative?.Name,
                account.Representative?.OrganizationId, null),
            AccountRole.Evaluator => new MeResponse(account.Email, Roles.Evaluator, account.Evaluator?.Name,
                account.Evaluator?.OrganizationId, null),
            _ => new MeResponse(account.Email, account.Role.ToString(), null, null, null)
        };
    }

    /// <summary>The answer for a refresh token, with a new access token.</summary>
    private TokenResponse Pair(Account account, string refreshToken, RefreshToken entity)
    {
        var (accessToken, accessExpiresAt) = tokens.CreateAccessToken(account);
        return new TokenResponse(accessToken, accessExpiresAt, refreshToken, entity.ExpiresAt, account.Email, account.Role.ToString());
    }
}
