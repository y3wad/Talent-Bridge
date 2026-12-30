using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using backend.Common;
using backend.Data;
using backend.Models;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using OtpNet;
using QRCoder;

namespace backend.Auth;

/// <summary>Two-factor authentication settings (D86), from the <c>TwoFactor</c> section.</summary>
public class TwoFactorOptions
{
    public const string SectionName = "TwoFactor";

    /// <summary>Comma-separated roles that must use 2FA: only Admins (D123). Empty means none (the test API).</summary>
    public string RequiredRoles { get; set; } = "Admin";

    /// <summary>Lifetime of the token that waits for a code after a correct password.</summary>
    public int PendingTokenMinutes { get; set; } = 5;

    /// <summary>Lifetime of the token that lets a required role set 2FA up after a correct password.</summary>
    public int SetupTokenMinutes { get; set; } = 15;

    /// <summary>The name authenticator apps show.</summary>
    public string Issuer { get; set; } = "TalentBridge";

    /// <summary>How long after its owner asked for it by email two-factor authentication is turned off (D108).</summary>
    public TimeSpan ResetWait { get; set; } = TimeSpan.FromHours(48);

    /// <summary>For how long after a password reset by email that cannot be asked for: the mailbox alone must not open both locks (D108).</summary>
    public TimeSpan NoResetAfterNewPassword { get; set; } = TimeSpan.FromDays(7);
}

/// <summary>Which roles must use 2FA, parsed once; a wrong role name stops the startup.</summary>
public sealed class TwoFactorPolicy
{
    public TwoFactorPolicy(IOptions<TwoFactorOptions> options)
    {
        var roles = new HashSet<AccountRole>();
        foreach (var entry in (options.Value.RequiredRoles ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!Enum.TryParse<AccountRole>(entry, ignoreCase: false, out var role) || !Enum.IsDefined(role) || int.TryParse(entry, out _))
                throw new InvalidOperationException(
                    $"{TwoFactorOptions.SectionName}:RequiredRoles entry \"{entry}\" is not a role. Use Admin, Representative, Evaluator or Student, separated by commas.");
            roles.Add(role);
        }
        RequiredRoles = roles;
        if (options.Value.ResetWait <= TimeSpan.Zero)
            throw new InvalidOperationException(
                $"{TwoFactorOptions.SectionName}:ResetWait must be longer than zero, for example 2.00:00:00 for 48 hours: the owner needs time to cancel a reset.");
    }

    public IReadOnlySet<AccountRole> RequiredRoles { get; }

    public bool IsRequired(AccountRole role) => RequiredRoles.Contains(role);
}

/// <summary>TOTP codes (RFC 6238: SHA-1, 6 digits, 30-second steps, one step either side) and setup data (D86).</summary>
public sealed class TotpService(IDataProtectionProvider dataProtection, TimeProvider time)
{
    private readonly IDataProtector _protector = dataProtection.CreateProtector("TalentBridge.TwoFactor.Secret.v1");

    /// <summary>A new 20-byte secret: its Base32 text for the user, and the encrypted form for the database.</summary>
    public (string Base32, string Protected) NewSecret()
    {
        var base32 = Base32Encoding.ToString(KeyGeneration.GenerateRandomKey(20));
        return (base32, _protector.Protect(base32));
    }

    /// <summary>The Base32 secret, or null if it cannot be decrypted (for example after the keys were lost).</summary>
    public string? Unprotect(string protectedSecret)
    {
        try { return _protector.Unprotect(protectedSecret); }
        catch (CryptographicException) { return null; }
    }

    /// <summary>The time step a valid code belongs to, or null if the code is not valid now.</summary>
    public long? Match(string base32, string? code)
    {
        code = code?.Trim().Replace(" ", "");
        if (code is not { Length: 6 } || !code.All(char.IsAsciiDigit))
            return null;
        var totp = new Totp(Base32Encoding.ToBytes(base32));
        return totp.VerifyTotp(time.GetUtcNow().UtcDateTime, code, out var step, new VerificationWindow(previous: 1, future: 1)) ? step : null;
    }

    public static string OtpAuthUri(string issuer, string email, string base32) =>
        $"otpauth://totp/{Uri.EscapeDataString(issuer)}:{Uri.EscapeDataString(email)}" +
        $"?secret={base32}&issuer={Uri.EscapeDataString(issuer)}&algorithm=SHA1&digits=6&period=30";

    public static byte[] QrCodePng(string uri)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(uri, QRCodeGenerator.ECCLevel.M);
        return new PngByteQRCode(data).GetGraphic(8);
    }

    /// <summary>The key in groups of four, for typing into an app by hand.</summary>
    public static string ManualKey(string base32) => string.Join(' ', base32.Chunk(4).Select(c => new string(c)));
}

/// <summary>One-time recovery codes: 16 characters from 32 symbols (80 bits), shown as XXXX-XXXX-XXXX-XXXX (D86).</summary>
public static class RecoveryCodes
{
    public const int Count = 10;
    private const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789"; // no 0, 1, I or O, which are easy to misread

    public static string New()
    {
        var chars = new char[16];
        for (var i = 0; i < chars.Length; i++)
            chars[i] = Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)];
        return string.Join('-', chars.Chunk(4).Select(c => new string(c)));
    }

    /// <summary>Upper case without spaces or dashes, or null if it cannot be a recovery code.</summary>
    public static string? Normalize(string? input)
    {
        var code = new string((input ?? "").Where(c => c is not (' ' or '-')).ToArray()).ToUpperInvariant();
        return code.Length == 16 && code.All(Alphabet.Contains) ? code : null;
    }

    public static string Hash(string normalized) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(normalized)));
}

/// <summary>
/// The short-lived tokens of the 2FA steps (D86): "verify" after a correct password with 2FA on, "setup" for a
/// required role without it. They have their own audience, so the rest of the API refuses them. Each carries a stamp of
/// the password it was given for, so it stops working when the password changes (D94).
/// </summary>
public sealed class TwoFactorTokens(IOptions<JwtOptions> jwt, IOptions<TwoFactorOptions> options)
{
    public const string Scheme = "TwoFactor";
    public const string PurposeClaim = "tfa";
    public const string Verify = "verify";
    public const string Setup = "setup";
    public const string PasswordClaim = "pws";

    private readonly byte[] _stampKey = TokenService.DeriveKey(jwt.Value.SigningKey, "TalentBridge.TwoFactor.PasswordStamp.v1");

    public static string Audience(string apiAudience) => apiAudience + ".two-factor";

    /// <summary>A value that changes with the password. Keyed: the token is readable, so it says nothing about the hash.</summary>
    public string PasswordStamp(string passwordHash) =>
        Base64UrlEncoder.Encode(HMACSHA256.HashData(_stampKey, Encoding.UTF8.GetBytes(passwordHash)));

    public (string Token, DateTime ExpiresAt) Create(Account account, string purpose)
    {
        var minutes = purpose == Setup ? options.Value.SetupTokenMinutes : options.Value.PendingTokenMinutes;
        var expiresAt = DateTime.UtcNow.AddMinutes(Math.Max(1, minutes));
        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = jwt.Value.Issuer,
            Audience = Audience(jwt.Value.Audience),
            Expires = expiresAt,
            Subject = new ClaimsIdentity(
            [
                new Claim(JwtRegisteredClaimNames.Sub, account.Email),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
                new Claim(PurposeClaim, purpose),
                new Claim(PasswordClaim, PasswordStamp(account.PasswordHash))
            ]),
            SigningCredentials = new SigningCredentials(TokenService.CreateSigningKey(jwt.Value.SigningKey), SecurityAlgorithms.HmacSha256)
        };
        return (new JsonWebTokenHandler().CreateToken(descriptor), expiresAt);
    }
}

/// <summary>
/// Limits on code attempts (D86): failures per account (a success resets them) and attempts per IP address, in the
/// bounded in-memory stores of D82.
/// </summary>
public sealed class TwoFactorAttemptLimiter(IOptions<AuthRateLimitOptions> options, TimeProvider? time = null)
{
    private readonly AuthRateLimitOptions _o = options.Value;
    private readonly RateLimitCounterStore _accountFailures = new(
        TimeSpan.FromMinutes(Math.Max(1, options.Value.TwoFactorFailureWindowMinutes)), options.Value.MaxTrackedKeys, time);
    private readonly RateLimitCounterStore _addressAttempts = new(
        TimeSpan.FromMinutes(Math.Max(1, options.Value.TwoFactorAddressWindowMinutes)), options.Value.MaxTrackedKeys, time);

    /// <summary>The 429 title and wait when the account or the address is over its limit; otherwise null.</summary>
    public (string Title, TimeSpan Wait)? Blocked(string email, string address)
    {
        if (AccountBlocked(email) is { } accountWait)
            return ("Too many two-factor attempts for this account. ", accountWait);
        var (attempts, addressWait) = _addressAttempts.Peek(address);
        if (attempts >= Math.Max(1, _o.TwoFactorAttemptsPerIp))
            return ("Too many two-factor attempts from this network. ", addressWait);
        return null;
    }

    /// <summary>
    /// How long the account must wait, when its failures reached the limit; otherwise null. The password change (D92)
    /// counts its failures here too, so it gives no extra guesses at a code; its addresses have their own policy.
    /// </summary>
    public TimeSpan? AccountBlocked(string email)
    {
        var (failures, wait) = _accountFailures.Peek(EmailNormalizer.Normalize(email));
        return failures >= Math.Max(1, _o.TwoFactorFailuresPerAccount) ? wait : null;
    }

    public void Attempt(string address) => _addressAttempts.Increment(address);
    public void Failed(string email) => _accountFailures.Increment(EmailNormalizer.Normalize(email));
    public void Succeeded(string email) => _accountFailures.Reset(EmailNormalizer.Normalize(email));
}

public enum TwoFactorOutcome
{
    Success,
    NotFound,
    InvalidCode,
    InvalidPassword,
    InvalidPasswordOrCode,
    AlreadyEnabled,
    NotEnabled,
    NotStarted,
    RequiredForRole,
    SelfReset,
    AccountDisabled,
    /// <summary>The password changed after it was checked for this sign-in: sign in again (D94).</summary>
    PasswordChanged
}

public record TwoFactorResult<T>(TwoFactorOutcome Outcome, T? Value = default)
{
    public static TwoFactorResult<T> Fail(TwoFactorOutcome outcome) => new(outcome);
}

/// <summary>Setup, codes, recovery codes, turning off and resets of two-factor authentication (D86).</summary>
public class TwoFactorService(
    AppDbContext db, TotpService totp, AuthService auth, PasswordService passwords, TwoFactorPolicy policy, TwoFactorTokens twoFactorTokens,
    TwoFactorResetRules resets, IOptions<TwoFactorOptions> options, TimeProvider time, ILogger<TwoFactorService> logger)
{
    private DateTime Now => time.GetUtcNow().UtcDateTime;

    public async Task<TwoFactorStatusResponse?> StatusAsync(string email, CancellationToken ct)
    {
        var account = await db.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Email == email, ct);
        if (account is null)
            return null;
        var left = await db.TwoFactorRecoveryCodes.CountAsync(c => c.AccountEmail == email && c.UsedAt == null, ct);
        var required = policy.IsRequired(account.Role);
        // Representatives control the data of their organization, so it is suggested to them until it is on (D123).
        var suggested = account is { Role: AccountRole.Representative, TwoFactorEnabled: false, TwoFactorSuggestionDismissedAt: null } && !required;
        return new TwoFactorStatusResponse(account.TwoFactorEnabled, required, account.TwoFactorEnabled ? left : 0, suggested);
    }

    /// <summary>The suggestion is not shown again to this account, on any device (D123).</summary>
    public async Task DismissSuggestionAsync(string email, CancellationToken ct)
    {
        var now = Now;
        await db.Accounts.Where(a => a.Email == email && a.TwoFactorSuggestionDismissedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.TwoFactorSuggestionDismissedAt, now), ct);
    }

    /// <summary>
    /// Starts setup with a new secret; starting again replaces a secret that was never confirmed. With a normal
    /// access token the password is checked too (<paramref name="password"/> not null, D87), so a stolen access
    /// token alone cannot turn 2FA on and lock the owner out; the setup token from login needs none.
    /// </summary>
    public async Task<TwoFactorResult<TwoFactorSetupResponse>> BeginSetupAsync(string email, string? password, bool passwordRequired, CancellationToken ct)
    {
        var account = await db.Accounts.FirstOrDefaultAsync(a => a.Email == email, ct);
        if (account is null || !account.IsActive)
            return TwoFactorResult<TwoFactorSetupResponse>.Fail(TwoFactorOutcome.AccountDisabled);
        if (account.TwoFactorEnabled)
            return TwoFactorResult<TwoFactorSetupResponse>.Fail(TwoFactorOutcome.AlreadyEnabled);
        if (passwordRequired && (string.IsNullOrEmpty(password) || !passwords.Verify(account.PasswordHash, password, out _)))
            return TwoFactorResult<TwoFactorSetupResponse>.Fail(TwoFactorOutcome.InvalidPassword);

        var (base32, protectedSecret) = totp.NewSecret();
        account.TwoFactorSecret = protectedSecret;
        account.TwoFactorLastTimeStep = null;
        await db.SaveChangesAsync(ct);

        var issuer = options.Value.Issuer;
        var uri = TotpService.OtpAuthUri(issuer, account.Email, base32);
        return new(TwoFactorOutcome.Success, new TwoFactorSetupResponse(
            uri, TotpService.ManualKey(base32), TotpService.QrCodePng(uri), issuer, account.Email));
    }

    /// <summary>
    /// The first valid code turns 2FA on and returns the recovery codes. After a setup token from login
    /// (<paramref name="passwordStamp"/> not null) it also signs the account in, in the same transaction.
    /// </summary>
    public async Task<TwoFactorResult<TwoFactorEnabledResponse>> ConfirmAsync(string email, string code, string? passwordStamp, CancellationToken ct)
    {
        var found = await db.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Email == email, ct);
        if (found is null || !found.IsActive)
            return TwoFactorResult<TwoFactorEnabledResponse>.Fail(TwoFactorOutcome.AccountDisabled);
        if (found.TwoFactorEnabled)
            return TwoFactorResult<TwoFactorEnabledResponse>.Fail(TwoFactorOutcome.AlreadyEnabled);
        if (found.TwoFactorSecret is null)
            return TwoFactorResult<TwoFactorEnabledResponse>.Fail(TwoFactorOutcome.NotStarted);
        // Used up before the lock and saved on its own, so a refusal below cannot make the code usable again.
        if (!await UseCodeAsync(found, code, ct))
            return TwoFactorResult<TwoFactorEnabledResponse>.Fail(TwoFactorOutcome.InvalidCode);

        await using var locked = await AccountLock.TakeAsync(db, email, ct);
        if (locked is null || !locked.Account.IsActive)
            return TwoFactorResult<TwoFactorEnabledResponse>.Fail(TwoFactorOutcome.AccountDisabled);
        var account = locked.Account;
        if (passwordStamp is not null && passwordStamp != twoFactorTokens.PasswordStamp(account.PasswordHash))
            return TwoFactorResult<TwoFactorEnabledResponse>.Fail(TwoFactorOutcome.PasswordChanged);
        if (account.TwoFactorEnabled)
            return TwoFactorResult<TwoFactorEnabledResponse>.Fail(TwoFactorOutcome.AlreadyEnabled);
        if (account.TwoFactorSecret != found.TwoFactorSecret) // the setup was started again: the code is of the old secret
            return TwoFactorResult<TwoFactorEnabledResponse>.Fail(TwoFactorOutcome.InvalidCode);

        account.TwoFactorEnabledAt = Now;
        var codes = await ReplaceRecoveryCodesAsync(account.Email, ct);
        Record(account.Email, TwoFactorEventKind.Enabled);
        TokenResponse? tokens = null;
        if (passwordStamp is not null)
            tokens = await auth.SignInAsync(locked, ct);
        else
        {
            await db.SaveChangesAsync(ct);
            await locked.CommitAsync(ct);
        }
        logger.LogInformation("Two-factor authentication was turned on for account {AccountRef}.", AuthAttemptLimiter.AccountRef(account.Email));
        return new(TwoFactorOutcome.Success, new TwoFactorEnabledResponse(codes, tokens));
    }

    /// <summary>
    /// Checks a code or a recovery code after a correct password, then signs the account in, unless the password
    /// changed since it was checked (<paramref name="passwordStamp"/>, from the token of the first step, D94).
    /// </summary>
    public async Task<TwoFactorResult<TokenResponse>> VerifyAsync(string email, string? passwordStamp, string? code, string? recoveryCode, CancellationToken ct)
    {
        var found = await db.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Email == email, ct);
        if (found is null || !found.IsActive)
            return TwoFactorResult<TokenResponse>.Fail(TwoFactorOutcome.AccountDisabled);
        if (!found.TwoFactorEnabled)
            return TwoFactorResult<TokenResponse>.Fail(TwoFactorOutcome.NotEnabled);

        // Used up before the lock and saved on its own, so a refusal below cannot make the code usable again.
        var valid = recoveryCode is not null
            ? await UseRecoveryCodeAsync(found.Email, recoveryCode, ct)
            : await UseCodeAsync(found, code, ct);
        if (!valid)
            return TwoFactorResult<TokenResponse>.Fail(TwoFactorOutcome.InvalidCode);

        await using var locked = await AccountLock.TakeAsync(db, email, ct);
        if (locked is null || !locked.Account.IsActive)
            return TwoFactorResult<TokenResponse>.Fail(TwoFactorOutcome.AccountDisabled);
        if (passwordStamp != twoFactorTokens.PasswordStamp(locked.Account.PasswordHash))
            return TwoFactorResult<TokenResponse>.Fail(TwoFactorOutcome.PasswordChanged);
        if (locked.Account.TwoFactorSecret != found.TwoFactorSecret) // turned off or reset meanwhile
            return TwoFactorResult<TokenResponse>.Fail(TwoFactorOutcome.NotEnabled);
        return new(TwoFactorOutcome.Success, await auth.SignInAsync(locked, ct));
    }

    /// <summary>A new set of recovery codes, for a current code; the old set stops working.</summary>
    public async Task<TwoFactorResult<IReadOnlyList<string>>> RegenerateRecoveryCodesAsync(string email, string code, CancellationToken ct)
    {
        var account = await db.Accounts.FirstOrDefaultAsync(a => a.Email == email, ct);
        if (account is null || !account.TwoFactorEnabled)
            return TwoFactorResult<IReadOnlyList<string>>.Fail(TwoFactorOutcome.NotEnabled);
        if (!await UseCodeAsync(account, code, ct))
            return TwoFactorResult<IReadOnlyList<string>>.Fail(TwoFactorOutcome.InvalidCode);

        var codes = await ReplaceRecoveryCodesAsync(account.Email, ct);
        Record(account.Email, TwoFactorEventKind.RecoveryCodesReplaced);
        await db.SaveChangesAsync(ct);
        return new(TwoFactorOutcome.Success, codes);
    }

    /// <summary>Turns 2FA off with the password and a current code; refused for a role that requires it.</summary>
    public async Task<TwoFactorOutcome> DisableAsync(string email, string password, string code, CancellationToken ct)
    {
        var account = await db.Accounts.FirstOrDefaultAsync(a => a.Email == email, ct);
        if (account is null || !account.TwoFactorEnabled)
            return TwoFactorOutcome.NotEnabled;
        if (policy.IsRequired(account.Role))
            return TwoFactorOutcome.RequiredForRole;
        // Both are checked every time, so the answer does not say which one was wrong.
        var passwordOk = passwords.Verify(account.PasswordHash, password, out _);
        var codeOk = await UseCodeAsync(account, code, ct);
        if (!passwordOk || !codeOk)
            return TwoFactorOutcome.InvalidPasswordOrCode;

        await ClearAsync(account, ct);
        Record(account.Email, TwoFactorEventKind.Disabled);
        await db.SaveChangesAsync(ct);
        logger.LogInformation("Two-factor authentication was turned off for account {AccountRef}.", AuthAttemptLimiter.AccountRef(account.Email));
        return TwoFactorOutcome.Success;
    }

    /// <summary>An Admin resets another account's 2FA: secret and recovery codes cleared, sessions ended, recorded.</summary>
    public async Task<TwoFactorOutcome> ResetByAdminAsync(string adminEmail, string targetEmail, CancellationToken ct)
    {
        var admin = EmailNormalizer.Normalize(adminEmail);
        string target;
        try { target = EmailNormalizer.Normalize(targetEmail); }
        catch (ArgumentException) { return TwoFactorOutcome.NotFound; }
        if (target == admin)
            return TwoFactorOutcome.SelfReset;
        if (!await ResetAsync(target, TwoFactorEventKind.ResetByAdmin, admin, ct))
            return TwoFactorOutcome.NotFound;
        logger.LogWarning("Two-factor authentication of account {AccountRef} was reset by Admin {AdminRef}; its sessions were ended.",
            AuthAttemptLimiter.AccountRef(target), AuthAttemptLimiter.AccountRef(admin));
        return TwoFactorOutcome.Success;
    }

    /// <summary>The break-glass reset from a shell on the server (D86), for a locked-out last Admin.</summary>
    public async Task<TwoFactorOutcome> ResetByServerCommandAsync(string targetEmail, CancellationToken ct)
    {
        string target;
        try { target = EmailNormalizer.Normalize(targetEmail); }
        catch (ArgumentException) { return TwoFactorOutcome.NotFound; }
        if (!await ResetAsync(target, TwoFactorEventKind.ResetByServerCommand, null, ct))
            return TwoFactorOutcome.NotFound;
        logger.LogWarning("Two-factor authentication of account {AccountRef} was reset by the server command; its sessions were ended.",
            AuthAttemptLimiter.AccountRef(target));
        return TwoFactorOutcome.Success;
    }

    /// <summary>
    /// The time of a reset by the owner has come (D108). False when it was cancelled at the last moment, or the account was
    /// disabled meanwhile, which ends the request.
    /// </summary>
    public async Task<bool> FinishResetByOwnerAsync(string email, int resetId, CancellationToken ct)
    {
        if (!await ResetAsync(email, TwoFactorEventKind.ResetByOwner, null, ct, resetId))
            return false;
        logger.LogWarning("Two-factor authentication of account {AccountRef} was turned off: its owner asked for it by email and nobody cancelled it. Its sessions were ended.",
            AuthAttemptLimiter.AccountRef(email));
        return true;
    }

    /// <summary>False when no account has the email, or when the owner's request (<paramref name="ownReset"/>) no longer waits.</summary>
    private async Task<bool> ResetAsync(string email, TwoFactorEventKind kind, string? adminEmail, CancellationToken ct, int? ownReset = null)
    {
        await using var locked = await AccountLock.TakeAsync(db, email, ct);
        if (locked is null || locked.Account.DeletedAt is not null) // only a name is left (D130)
            return false;
        if (ownReset is { } id && !(locked.Account.IsActive && await resets.FinishAsync(id, ct)))
        {
            await resets.CancelWaitingAsync(email, ct); // only for a disabled account: its owner cannot sign in to cancel it
            await db.SaveChangesAsync(ct);
            await locked.CommitAsync(ct);
            return false;
        }
        await ClearAsync(locked.Account, ct);
        await auth.RevokeAllAsync(locked, ct);
        Record(email, kind, adminEmail);
        await db.SaveChangesAsync(ct);
        await locked.CommitAsync(ct);
        return true;
    }

    private async Task ClearAsync(Account account, CancellationToken ct)
    {
        account.TwoFactorSecret = null;
        account.TwoFactorEnabledAt = null;
        account.TwoFactorLastTimeStep = null;
        db.TwoFactorRecoveryCodes.RemoveRange(await db.TwoFactorRecoveryCodes.Where(c => c.AccountEmail == account.Email).ToListAsync(ct));
        await resets.CancelWaitingAsync(account.Email, ct); // or it would turn off what is set up next
    }

    /// <summary>
    /// Accepts a code only for a time step later than the last one used (replay protection). The check and the
    /// update are one statement, so two requests with the same code cannot both pass.
    /// </summary>
    public async Task<bool> UseCodeAsync(Account account, string? code, CancellationToken ct)
    {
        if (account.TwoFactorSecret is null)
            return false;
        var base32 = totp.Unprotect(account.TwoFactorSecret);
        if (base32 is null)
        {
            logger.LogError("The two-factor secret of account {AccountRef} cannot be decrypted; the Data Protection keys may be missing (DataProtection:KeysPath).",
                AuthAttemptLimiter.AccountRef(account.Email));
            return false;
        }
        if (totp.Match(base32, code) is not { } step)
            return false;
        var updated = await db.Accounts
            .Where(a => a.Email == account.Email && (a.TwoFactorLastTimeStep == null || a.TwoFactorLastTimeStep < step))
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.TwoFactorLastTimeStep, step), ct);
        if (updated != 1)
            return false;
        await CancelResetAsync(account.Email, ct);
        return true;
    }

    /// <summary>Whoever has a valid code or recovery code has not lost them, so a reset by email that still waits ends (D108).</summary>
    private async Task CancelResetAsync(string email, CancellationToken ct)
    {
        if (!await resets.CancelWaitingAsync(email, ct))
            return;
        await db.SaveChangesAsync(ct);
        logger.LogInformation("The two-factor reset of account {AccountRef} was cancelled by a valid code.", AuthAttemptLimiter.AccountRef(email));
    }

    private async Task<bool> UseRecoveryCodeAsync(string email, string recoveryCode, CancellationToken ct)
    {
        if (RecoveryCodes.Normalize(recoveryCode) is not { } normalized)
            return false;
        var hash = RecoveryCodes.Hash(normalized);
        var used = await db.TwoFactorRecoveryCodes
            .Where(c => c.AccountEmail == email && c.CodeHash == hash && c.UsedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.UsedAt, Now), ct);
        if (used != 1)
            return false;
        Record(email, TwoFactorEventKind.RecoveryCodeUsed);
        await db.SaveChangesAsync(ct);
        await CancelResetAsync(email, ct);
        var left = await db.TwoFactorRecoveryCodes.CountAsync(c => c.AccountEmail == email && c.UsedAt == null, ct);
        logger.LogWarning("A recovery code was used to sign in to account {AccountRef}; {Left} left.", AuthAttemptLimiter.AccountRef(email), left);
        return true;
    }

    private async Task<IReadOnlyList<string>> ReplaceRecoveryCodesAsync(string email, CancellationToken ct)
    {
        db.TwoFactorRecoveryCodes.RemoveRange(await db.TwoFactorRecoveryCodes.Where(c => c.AccountEmail == email).ToListAsync(ct));
        var codes = Enumerable.Range(0, RecoveryCodes.Count).Select(_ => RecoveryCodes.New()).ToList();
        foreach (var code in codes)
            db.TwoFactorRecoveryCodes.Add(new TwoFactorRecoveryCode
            {
                AccountEmail = email,
                CodeHash = RecoveryCodes.Hash(RecoveryCodes.Normalize(code)!),
                CreatedAt = Now
            });
        return codes;
    }

    private void Record(string email, TwoFactorEventKind kind, string? adminEmail = null) =>
        db.TwoFactorEvents.Add(new TwoFactorEvent { AccountEmail = email, Kind = kind, ByAdminEmail = adminEmail, At = Now });
}

/// <summary>The break-glass command (D86): <c>dotnet backend.dll reset-2fa &lt;email&gt;</c> in a shell on the server.</summary>
public static class TwoFactorCommand
{
    public const string Name = "reset-2fa";

    public static async Task<int> RunAsync(IServiceProvider services, string[] args, TextWriter output)
    {
        if (args.Length != 2 || string.IsNullOrWhiteSpace(args[1]))
        {
            await output.WriteLineAsync($"Usage: dotnet backend.dll {Name} <email>");
            return 2;
        }
        using var scope = services.CreateScope();
        var outcome = await scope.ServiceProvider.GetRequiredService<TwoFactorService>().ResetByServerCommandAsync(args[1], CancellationToken.None);
        if (outcome != TwoFactorOutcome.Success)
        {
            await output.WriteLineAsync("No account has that email. Nothing was changed.");
            return 1;
        }
        await output.WriteLineAsync("Two-factor authentication was reset for that account and its sessions were ended. " +
                                    "It must set up two-factor authentication again at its next sign-in.");
        return 0;
    }
}
