using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using TalentBridge.Auth;

namespace TalentBridge.Api;

/// <summary>How a call is authenticated.</summary>
public enum ApiAuth
{
    /// <summary>No token (sign-in, registration, public lists).</summary>
    None,
    /// <summary>The session's access token, renewed when needed (the default for pages).</summary>
    Session,
}

/// <summary>The raw answer of a call, for the few answers that are not one JSON type (sign-in).</summary>
public sealed record ApiResponse(int Status, string Body, ApiError? Error);

/// <summary>
/// The one way pages call the backend API. On every request it sets the user's address in X-Forwarded-For (D88),
/// the API's public host name in Host, and, for signed-in calls, the access token, which it renews shortly before it
/// runs out and once more after a 401. Tabs that share a session renew it once (D97). When the refresh token is refused
/// the session ends (the user is sent to sign in). When another account signed in in this browser with "Remember me",
/// the call is cancelled, never sent as that account (D90). Errors come back as <see cref="ApiError"/> from the
/// ProblemDetails body (D72), with Retry-After for 429.
/// </summary>
public sealed class ApiClient(
    HttpClient http,
    AuthSession session,
    ClientAddress clientAddress,
    IOptions<ApiOptions> options,
    TimeProvider time,
    ILogger<ApiClient> logger)
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private enum RefreshResult { Refreshed, Refused, Unavailable }

    public Task<ApiResult<T>> GetAsync<T>(string path, ApiAuth auth = ApiAuth.Session, CancellationToken ct = default) =>
        SendJsonAsync<T>(HttpMethod.Get, path, null, auth, null, ct);

    public Task<ApiResult<T>> PostAsync<T>(string path, object? body = null, ApiAuth auth = ApiAuth.Session, CancellationToken ct = default) =>
        SendJsonAsync<T>(HttpMethod.Post, path, body, auth, null, ct);

    public Task<ApiResult<T>> PutAsync<T>(string path, object? body = null, CancellationToken ct = default) =>
        SendJsonAsync<T>(HttpMethod.Put, path, body, ApiAuth.Session, null, ct);

    /// <summary>A change that the API's AI checks before it answers (a challenge), with the longer time limit.</summary>
    public Task<ApiResult<T>> SendCheckedAsync<T>(HttpMethod method, string path, object body) =>
        SendJsonAsync<T>(method, path, body, ApiAuth.Session, null, CancellationToken.None, options.Value.UploadTimeoutSeconds);

    public Task<ApiResult<T>> DeleteAsync<T>(string path, CancellationToken ct = default) =>
        SendJsonAsync<T>(HttpMethod.Delete, path, null, ApiAuth.Session, null, ct);

    /// <summary>A call with a short-lived two-factor token from sign-in instead of the session (D86).</summary>
    public Task<ApiResult<T>> PostWithTokenAsync<T>(string path, string bearerToken, object? body = null, CancellationToken ct = default) =>
        SendJsonAsync<T>(HttpMethod.Post, path, body, ApiAuth.None, bearerToken, ct);

    /// <summary>A multipart form (the ID application with its image), with the longer time limit for files.</summary>
    public async Task<ApiResult<T>> PostFormAsync<T>(string path, MultipartFormDataContent form, ApiAuth auth = ApiAuth.None, CancellationToken ct = default)
    {
        var response = await SendAsync(HttpMethod.Post, path, () => form, auth, null, ct, options.Value.UploadTimeoutSeconds);
        return Read<T>(response);
    }

    /// <summary>The same for a signed-in user (a profile picture). The form is made again when the call has to be repeated with a new token.</summary>
    public async Task<ApiResult<T>> PutFormAsync<T>(string path, Func<MultipartFormDataContent> form, CancellationToken ct = default) =>
        Read<T>(await SendAsync(HttpMethod.Put, path, form, ApiAuth.Session, null, ct, options.Value.UploadTimeoutSeconds));

    /// <summary>A file (the ID image for Admins, a profile picture), with its content type.</summary>
    public async Task<ApiResult<(byte[] Content, string ContentType)>> GetFileAsync(string path, CancellationToken ct = default)
    {
        try
        {
            using var message = await SendMessageAsync(HttpMethod.Get, path, null, ApiAuth.Session, null, ct);
            if (message is null)
                return ApiResult<(byte[], string)>.Fail(await NotSentAsync(HttpMethod.Get));
            if (!message.IsSuccessStatusCode)
                return ApiResult<(byte[], string)>.Fail(ToError(message, await message.Content.ReadAsStringAsync(ct)));
            var bytes = await message.Content.ReadAsByteArrayAsync(ct);
            return ApiResult<(byte[], string)>.Ok((bytes, message.Content.Headers.ContentType?.MediaType ?? "application/octet-stream"));
        }
        catch (HttpRequestException ex)
        {
            logger.LogWarning("The API could not be reached: {Error}", ex.Message);
            return ApiResult<(byte[], string)>.Fail(ApiError.NotReachable(Now));
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning("The API did not answer in time.");
            return ApiResult<(byte[], string)>.Fail(ApiError.NotReachable(Now));
        }
    }

    /// <summary>Sends a JSON body and returns the raw answer (sign-in reads it itself).</summary>
    public Task<ApiResponse> SendRawAsync(HttpMethod method, string path, object? body, ApiAuth auth, string? bearerToken = null, CancellationToken ct = default) =>
        SendAsync(method, path, body is null ? null : () => JsonContent.Create(body, options: Json), auth, bearerToken, ct);

    /// <summary>Signs back in after a page load. No call is made when a tab that shares the session has a fresh token.</summary>
    public async Task<bool> RefreshSessionAsync(CancellationToken ct = default) =>
        await RefreshAsync(null, ct) == RefreshResult.Refreshed;

    /// <summary>
    /// A token that still works for a while, for the live connection to the API (Services/SupportLive.cs), or null without a session.
    /// <paramref name="refused"/> is one that the API did not accept: it is renewed although it has not run out.
    /// </summary>
    internal async Task<string?> AccessTokenAsync(string? refused = null, CancellationToken ct = default)
    {
        var tokens = session.Tokens;
        if (!session.IsFresh(tokens) || tokens!.AccessToken == refused)
            await RefreshAsync(tokens?.AccessToken, ct);
        return session.IsFresh(session.Tokens) ? session.Tokens!.AccessToken : null;
    }

    /// <summary>
    /// Signs out: the refresh token is revoked by the API and forgotten here, in the browser and in the tabs that share
    /// the session. It waits for a renewal in progress, so the newest token is the one revoked. When another account
    /// signed in in this browser, only this tab's own token is revoked and that account stays signed in.
    /// </summary>
    public async Task SignOutAsync(CancellationToken ct = default)
    {
        using var held = await session.LockTokensAsync(ct);
        var own = session.Tokens?.RefreshToken;
        var token = await session.CurrentRefreshTokenAsync() ?? own;
        if (token is not null)
            await SendRawAsync(HttpMethod.Post, "api/auth/logout", new { refreshToken = token }, ApiAuth.None, ct: ct);
        await session.EndAsync(held, expired: false);
    }

    /// <summary>
    /// Revokes the refresh token of a session that no tab has open any more (Auth/ClosedTabs.cs). False: the API could not
    /// do it now. This server asks on its own, so there is no user's address to pass on; the API does not limit sign-outs.
    /// </summary>
    internal async Task<bool> RevokeAsync(string refreshToken, CancellationToken ct)
    {
        try
        {
            using var message = await CallAsync(
                Build(HttpMethod.Post, "api/auth/logout", () => JsonContent.Create(new { refreshToken }, options: Json), null, forUser: false), null, ct);
            return message.StatusCode is < HttpStatusCode.InternalServerError and not HttpStatusCode.TooManyRequests;
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException && !ct.IsCancellationRequested)
        {
            return false;
        }
    }

    /// <summary>
    /// Changes the password (D92). The API then ends every session of the account and answers with a new pair for this
    /// one, so no tab may renew in the meantime; afterwards the tabs that share the session get the new pair.
    /// </summary>
    public async Task<ApiResult<NoContent>> ChangePasswordAsync(string currentPassword, string newPassword, string? code = null, CancellationToken ct = default)
    {
        using var held = await session.LockTokensAsync(ct);
        for (var retried = false; ; retried = true)
        {
            var tokens = session.Tokens;
            if (retried || !session.IsFresh(tokens))
                await RefreshHeldAsync(held, tokens?.AccessToken);
            if (session.Tokens?.AccessToken is not { } accessToken)
                return ApiResult<NoContent>.Fail(await NotSentAsync(HttpMethod.Post));

            var response = await SendRawAsync(HttpMethod.Post, "api/auth/password", new { currentPassword, newPassword, code }, ApiAuth.None, accessToken);
            if (response.Status == 401 && !retried)
                continue;
            if (response.Error is not null)
                return ApiResult<NoContent>.Fail(response.Error);
            await session.RenewAsync(held, JsonSerializer.Deserialize<TokenResponse>(response.Body, Json)!);
            return ApiResult<NoContent>.Ok(default);
        }
    }

    private async Task<ApiResult<T>> SendJsonAsync<T>(HttpMethod method, string path, object? body, ApiAuth auth, string? bearerToken, CancellationToken ct, int? seconds = null)
    {
        var response = await SendAsync(method, path, body is null ? null : () => JsonContent.Create(body, options: Json), auth, bearerToken, ct, seconds);
        return Read<T>(response);
    }

    private ApiResult<T> Read<T>(ApiResponse response)
    {
        if (response.Error is not null)
            return ApiResult<T>.Fail(response.Error);
        if (typeof(T) == typeof(NoContent) || string.IsNullOrWhiteSpace(response.Body))
            return ApiResult<T>.Ok(default);
        try
        {
            return ApiResult<T>.Ok(JsonSerializer.Deserialize<T>(response.Body, Json));
        }
        catch (JsonException ex)
        {
            logger.LogError("The API's answer could not be read as {Type}: {Error}", typeof(T).Name, ex.Message);
            return ApiResult<T>.Fail(new ApiError(500, "The answer could not be read.", null, NoErrors, null, Now));
        }
    }

    private async Task<ApiResponse> SendAsync(HttpMethod method, string path, Func<HttpContent>? content, ApiAuth auth, string? bearerToken, CancellationToken ct, int? seconds = null)
    {
        try
        {
            using var message = await SendMessageAsync(method, path, content, auth, bearerToken, ct, seconds);
            if (message is null)
                return new ApiResponse(401, string.Empty, await NotSentAsync(method));
            var body = await message.Content.ReadAsStringAsync(ct);
            return new ApiResponse((int)message.StatusCode, body, message.IsSuccessStatusCode ? null : ToError(message, body));
        }
        catch (HttpRequestException ex)
        {
            logger.LogWarning("The API could not be reached: {Error}", ex.Message);
            return new ApiResponse(ApiError.Unreachable, string.Empty, ApiError.NotReachable(Now));
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning("The API did not answer within {Seconds} seconds.", seconds ?? options.Value.TimeoutSeconds);
            return new ApiResponse(ApiError.Unreachable, string.Empty, ApiError.NotReachable(Now));
        }
    }

    /// <summary>Sends with the session's token, renewing it first when needed and once more after a 401. Null: no session.</summary>
    private async Task<HttpResponseMessage?> SendMessageAsync(HttpMethod method, string path, Func<HttpContent>? content, ApiAuth auth, string? bearerToken, CancellationToken ct, int? seconds = null)
    {
        if (auth == ApiAuth.None)
            return await CallAsync(Build(method, path, content, bearerToken), seconds, ct);

        var tokens = session.Tokens;
        if (!session.IsFresh(tokens) && await RefreshAsync(tokens?.AccessToken, ct) == RefreshResult.Refused)
            return null;
        if (session.Tokens?.AccessToken is not { } accessToken)
            return null;

        var response = await CallAsync(Build(method, path, content, accessToken), seconds, ct);
        if (response.StatusCode != HttpStatusCode.Unauthorized)
            return response;

        // The access token was refused (for example the signing key changed): renew once and try again.
        response.Dispose();
        return await RefreshAsync(accessToken, ct) == RefreshResult.Refreshed && session.Tokens?.AccessToken is { } renewed
            ? await CallAsync(Build(method, path, content, renewed), seconds, ct)
            : null;
    }

    /// <summary>One request, with its own time limit. The answer's body is read within it too.</summary>
    private async Task<HttpResponseMessage> CallAsync(HttpRequestMessage request, int? seconds, CancellationToken ct)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(TimeSpan.FromSeconds(Math.Max(1, seconds ?? options.Value.TimeoutSeconds)));
        return await http.SendAsync(request, limit.Token);
    }

    private async Task<RefreshResult> RefreshAsync(string? seenAccessToken, CancellationToken ct)
    {
        using var held = await session.LockTokensAsync(ct);
        return await RefreshHeldAsync(held, seenAccessToken);
    }

    /// <summary>
    /// One refresh at a time, with <see cref="AuthSession.LockTokensAsync"/> held: a caller that waited while another
    /// call or tab refreshed uses that new token (it differs from <paramref name="seenAccessToken"/>). A refused refresh
    /// token ends the session; a 429, a server error or an unreachable API keep it, so a short outage does not sign
    /// anyone out. Leaving the page does not cancel it: once the API has swapped the token, its answer must be kept.
    /// </summary>
    private async Task<RefreshResult> RefreshHeldAsync(HeldTokens held, string? seenAccessToken)
    {
        if (session.Tokens is { } tokens && session.IsFresh(tokens) && tokens.AccessToken != seenAccessToken)
            return RefreshResult.Refreshed;
        var refreshToken = await session.CurrentRefreshTokenAsync();
        if (refreshToken is null)
            return RefreshResult.Refused;

        var response = await SendRawAsync(HttpMethod.Post, "api/auth/refresh", new { refreshToken }, ApiAuth.None);
        if (response.Error is null)
        {
            await session.RenewAsync(held, JsonSerializer.Deserialize<TokenResponse>(response.Body, Json)!);
            return session.IsReplaced ? RefreshResult.Refused : RefreshResult.Refreshed;
        }
        if (response.Status is 400 or 401 or 403)
        {
            logger.LogInformation("The refresh token was refused ({Status}); the session ended.", response.Status);
            await session.EndAsync(held, expired: true);
            return RefreshResult.Refused;
        }
        return RefreshResult.Unavailable;
    }

    private HttpRequestMessage Build(HttpMethod method, string path, Func<HttpContent>? content, string? bearerToken, bool forUser = true)
    {
        var request = new HttpRequestMessage(method, path.TrimStart('/')) { Content = content?.Invoke() };
        if (!string.IsNullOrWhiteSpace(options.Value.Host))
            request.Headers.Host = options.Value.Host;

        // The user's address, never the browser's own header (D88). The backend believes it only from this server.
        request.Headers.Remove("X-Forwarded-For");
        if (clientAddress.Value is { } address)
            request.Headers.TryAddWithoutValidation("X-Forwarded-For", address);
        else if (forUser)
            logger.LogWarning("No client address for this connection: the API will count this call under the frontend server's address.");

        if (bearerToken is not null)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearerToken);
        return request;
    }

    private ApiError ToError(HttpResponseMessage message, string body)
    {
        string? title = null, traceId = null;
        var errors = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
        try
        {
            using var document = JsonDocument.Parse(body);
            var root = document.RootElement;
            if (root.ValueKind == JsonValueKind.Object)
            {
                if (root.TryGetProperty("title", out var t) && t.ValueKind == JsonValueKind.String)
                    title = t.GetString();
                if (root.TryGetProperty("traceId", out var id) && id.ValueKind == JsonValueKind.String)
                    traceId = id.GetString();
                if (root.TryGetProperty("errors", out var e) && e.ValueKind == JsonValueKind.Object)
                    foreach (var field in e.EnumerateObject())
                        errors[field.Name] = field.Value.ValueKind == JsonValueKind.Array
                            ? field.Value.EnumerateArray().Select(v => v.GetString() ?? string.Empty).ToArray()
                            : [field.Value.ToString()];
            }
        }
        catch (JsonException)
        {
            // Not a ProblemDetails body (for example a proxy's error page): the status alone is shown.
        }
        return new ApiError((int)message.StatusCode, title, traceId, errors, RetryAfter(message), Now);
    }

    private TimeSpan? RetryAfter(HttpResponseMessage message)
    {
        var header = message.Headers.RetryAfter;
        if (header?.Delta is { } delta)
            return delta;
        if (header?.Date is { } date)
            return date - time.GetUtcNow() is var wait && wait > TimeSpan.Zero ? wait : TimeSpan.Zero;
        return null;
    }

    /// <summary>The call was not sent: the session ended, or another account signed in in this browser.</summary>
    private async Task<ApiError> NotSentAsync(HttpMethod method)
    {
        if (session.IsReplaced && method != HttpMethod.Get)
            await session.NoteCancelledAsync();
        return new(401, session.IsReplaced ? ApiTitles.OtherAccount : ApiTitles.SessionEnded, null, NoErrors, null, Now);
    }

    private DateTime Now => time.GetUtcNow().UtcDateTime;

    private static readonly IReadOnlyDictionary<string, string[]> NoErrors = new Dictionary<string, string[]>();
}
