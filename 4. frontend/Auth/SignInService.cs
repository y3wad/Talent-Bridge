using System.Text.Json;
using TalentBridge.Api;

namespace TalentBridge.Auth;

/// <summary>What a sign-in step led to.</summary>
public enum SignInStep
{
    /// <summary>Signed in: go to <see cref="AccountInfo.HomePath"/>.</summary>
    SignedIn,
    /// <summary>A code from the authenticator app (or a recovery code) is needed.</summary>
    CodeRequired,
    /// <summary>The role requires two-factor authentication and it is not set up yet: show the QR code.</summary>
    SetupRequired,
    /// <summary>An ID applicant whose application is not approved: show its status.</summary>
    ApplicationPending,
    /// <summary>Failed: show <see cref="SignInResult.Error"/>.</summary>
    Failed,
}

public sealed record SignInResult(
    SignInStep Step,
    ApiError? Error = null,
    TwoFactorChallengeResponse? Challenge = null,
    ApplicationStatusResponse? Application = null)
{
    /// <summary>A student's first sign-in: the setup of the profile comes first (D102).</summary>
    public bool StartsSetup { get; init; }

    public static SignInResult Fail(ApiError error) => new(SignInStep.Failed, error);
}

/// <summary>
/// The sign-in flow (flow 2 and D86): the password, then, when needed, a code or the first-time setup of two-factor
/// authentication with a QR code and recovery codes. On success the tokens go to the session (D90) and the
/// account's scope is loaded for the navigation.
/// </summary>
public sealed class SignInService(ApiClient api, AuthSession session)
{
    /// <summary>The email that this tab has just used: registered, typed at the sign-in, or given a new password. The next page fills it in once.</summary>
    public string? NewEmail { get; set; }

    /// <summary>The sign-in step of somebody without the phone and the recovery codes, for the page that helps them (D108). It takes it once.</summary>
    public TwoFactorChallengeResponse? LostPhone { get; set; }

    public async Task<SignInResult> SignInAsync(string email, string password, bool remember, CancellationToken ct = default)
    {
        var response = await api.SendRawAsync(HttpMethod.Post, "api/auth/login", new { email, password }, ApiAuth.None, ct: ct);
        if (response.Status == 403 && TryRead<ApplicationStatusResponse>(response.Body, "submittedAt") is { } application)
            return new SignInResult(SignInStep.ApplicationPending, Application: application);
        if (response.Error is not null)
            return SignInResult.Fail(response.Error);

        if (TryRead<TwoFactorChallengeResponse>(response.Body, "twoFactor") is { } challenge)
            return new SignInResult(
                challenge.TwoFactor == TwoFactorKinds.SetupRequired ? SignInStep.SetupRequired : SignInStep.CodeRequired,
                Challenge: challenge);

        var tokens = JsonSerializer.Deserialize<TokenResponse>(response.Body, ApiClient.Json)!;
        return await CompleteAsync(tokens, remember, ct);
    }

    /// <summary>A code from the app, or one recovery code, with the two-factor token from <see cref="SignInAsync"/>.</summary>
    public async Task<SignInResult> VerifyAsync(TwoFactorChallengeResponse challenge, string? code, string? recoveryCode, bool remember, CancellationToken ct = default)
    {
        var result = await api.PostWithTokenAsync<TokenResponse>("api/auth/2fa/verify", challenge.TwoFactorToken,
            new { code = Clean(code), recoveryCode = Clean(recoveryCode) }, ct);
        return result.Succeeded ? await CompleteAsync(result.Value!, remember, ct) : SignInResult.Fail(result.Error!);
    }

    /// <summary>First-time setup: a new secret with its QR code (PNG, Base64) and the key to type in.</summary>
    public Task<ApiResult<TwoFactorSetupResponse>> BeginSetupAsync(TwoFactorChallengeResponse challenge, CancellationToken ct = default) =>
        api.PostWithTokenAsync<TwoFactorSetupResponse>("api/auth/2fa/setup", challenge.TwoFactorToken, null, ct);

    /// <summary>The first code turns 2FA on: the 10 recovery codes (shown once) and the tokens.</summary>
    public Task<ApiResult<TwoFactorEnabledResponse>> ConfirmSetupAsync(TwoFactorChallengeResponse challenge, string code, CancellationToken ct = default) =>
        api.PostWithTokenAsync<TwoFactorEnabledResponse>("api/auth/2fa/confirm", challenge.TwoFactorToken, new { code = Clean(code) }, ct);

    /// <summary>Keeps the tokens and loads the account; used after a password, a code or a finished setup.</summary>
    public async Task<SignInResult> CompleteAsync(TokenResponse tokens, bool remember, CancellationToken ct = default)
    {
        await session.SignInAsync(tokens, remember);
        var account = await LoadAccountAsync(ct);
        if (!account.Succeeded)
        {
            using var held = await session.LockTokensAsync(default);
            await session.EndAsync(held, expired: false);
            return SignInResult.Fail(account.Error!);
        }
        session.SetAccount(account.Value!);
        return new SignInResult(SignInStep.SignedIn) { StartsSetup = tokens.FirstSignIn && account.Value!.Role == Roles.Student };
    }

    /// <summary>
    /// After a page load: the stored refresh token signs back in, or the visitor stays signed out. True: the tab showed
    /// another account before (<see cref="AuthSession.Before"/>), so it has to open the home page of this one.
    /// </summary>
    public async Task<bool> RestoreAsync(CancellationToken ct = default)
    {
        if (session.IsSignedIn || !await session.ResumeAsync() || !await api.RefreshSessionAsync(ct))
            return false;
        var account = await LoadAccountAsync(ct);
        if (!account.Succeeded)
            return false;
        session.SetAccount(account.Value!);
        return await session.SwitchedAsync();
    }

    /// <summary>
    /// Reads the signed-in account's place again after the API told that it changed (D55, D120). Without an answer it stays as it was
    /// until the page is loaded again.
    /// </summary>
    internal async Task ReloadAccountAsync(CancellationToken ct = default)
    {
        var account = await LoadAccountAsync(ct);
        if (!ct.IsCancellationRequested && account.Value is { } now && session.Account is { } before
            && now != before && now.Email.Equals(before.Email, StringComparison.OrdinalIgnoreCase))
            session.SetAccount(now);
    }

    /// <summary>
    /// The account and, for a representative, its organization's type and their lead or college scope. An evaluator may not read
    /// the organization, only whether it is a university: those have a public list of colleges.
    /// </summary>
    public async Task<ApiResult<AccountInfo>> LoadAccountAsync(CancellationToken ct = default)
    {
        var me = await api.GetAsync<MeResponse>("api/auth/me", ct: ct);
        if (!me.Succeeded)
            return ApiResult<AccountInfo>.Fail(me.Error!);
        var m = me.Value!;
        var account = new AccountInfo(m.Email, m.Role, m.Name, m.OrganizationId, null, null, false, null, null);

        if (m.Role == Roles.Representative && m.OrganizationId is { } organizationId)
        {
            var organization = await api.GetAsync<OrganizationDetail>($"api/organizations/{organizationId}", ct: ct);
            if (!organization.Succeeded)
                return ApiResult<AccountInfo>.Fail(organization.Error!);
            var o = organization.Value!;
            var self = o.Representatives.FirstOrDefault(r => string.Equals(r.Email, m.Email, StringComparison.OrdinalIgnoreCase));
            account = account with
            {
                OrganizationName = o.Organization.Name,
                OrganizationType = o.Organization.Type,
                IsLead = self?.IsLead ?? false,
                CollegeId = self?.College?.Id,
                CollegeName = self?.College?.Name,
            };
        }
        else if (m.Role == Roles.Evaluator && m.OrganizationId is { } employer)
        {
            var colleges = await api.GetAsync<List<CollegeRef>>($"api/universities/{employer}/colleges", ApiAuth.None, ct);
            if (colleges.Error is { Status: not 404 } error)
                return ApiResult<AccountInfo>.Fail(error);
            account = account with { OrganizationType = colleges.Succeeded ? OrganizationTypes.University : OrganizationTypes.Company };
        }
        return ApiResult<AccountInfo>.Ok(account);
    }

    private static string? Clean(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Replace(" ", string.Empty).Trim();

    /// <summary>Reads the body as <typeparamref name="T"/> only when it has the property that marks that answer.</summary>
    private static T? TryRead<T>(string body, string marker) where T : class
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            return document.RootElement.ValueKind == JsonValueKind.Object && document.RootElement.TryGetProperty(marker, out _)
                ? document.RootElement.Deserialize<T>(ApiClient.Json)
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
