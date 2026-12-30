using System.Net;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using TalentBridge.Api;
using TalentBridge.Auth;

namespace frontend.Tests.Infrastructure;

/// <summary>A clock the tests move by hand.</summary>
public sealed class ManualTime(DateTimeOffset start) : TimeProvider
{
    private readonly List<Alarm> alarms = [];

    public DateTimeOffset Now { get; private set; } = start;
    public override DateTimeOffset GetUtcNow() => Now;

    /// <summary>Moves the clock and rings what is due, once each.</summary>
    public void Advance(TimeSpan by)
    {
        Now += by;
        Alarm[] due;
        lock (alarms)
            due = [.. alarms.Where(a => a.Next <= Now)];
        foreach (var alarm in due)
            alarm.Ring();
    }

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        var alarm = new Alarm(this, () => callback(state));
        alarm.Change(dueTime, period);
        lock (alarms)
            alarms.Add(alarm);
        return alarm;
    }

    private sealed class Alarm(ManualTime time, Action ring) : ITimer
    {
        private TimeSpan every;
        public DateTimeOffset Next { get; private set; }

        public bool Change(TimeSpan dueTime, TimeSpan period)
        {
            (Next, every) = (time.Now + dueTime, period);
            return true;
        }

        public void Ring()
        {
            Next = time.Now + every;
            ring();
        }

        public void Dispose() { lock (time.alarms) time.alarms.Remove(this); }
        public ValueTask DisposeAsync() { Dispose(); return ValueTask.CompletedTask; }
    }
}

/// <summary>The browser's storage, in memory.</summary>
public sealed class MemorySessionStore : ISessionStore
{
    public StoredSession? Stored { get; set; }
    public Task<StoredSession?> LoadAsync() => Task.FromResult(Stored);
    public Task SaveAsync(StoredSession session, bool signIn = false) { Stored = session; return Task.CompletedTask; }
    public Task ClearAsync(bool remembered = true) { Stored = null; return Task.CompletedTask; }
    public Task<TabAccount?> LoadTabAccountAsync() => Task.FromResult<TabAccount?>(null);
    public Task SaveTabAccountAsync(TabAccount account) => Task.CompletedTask;
}

/// <summary>A started registration, in memory.</summary>
public sealed class MemoryTabStore<T> : ITabStore<T> where T : class, IKeptInTab
{
    public T? Stored { get; set; }
    public Task<T?> LoadAsync() => Task.FromResult(Stored);
    public Task SaveAsync(T started) { Stored = started; return Task.CompletedTask; }
    public Task ClearAsync() { Stored = null; return Task.CompletedTask; }
}

/// <summary>One request as the fake API saw it.</summary>
public sealed record SeenRequest(HttpMethod Method, string Path, string? ForwardedFor, string? Host, string? Bearer, string Body)
{
    public string Query { get; init; } = "";

    /// <summary>The parts of a multipart form, by name.</summary>
    public IReadOnlyDictionary<string, SeenPart> Form { get; init; } = new Dictionary<string, SeenPart>();
}

/// <summary>One part of a multipart form.</summary>
public sealed record SeenPart(byte[] Bytes, string? Type, string? FileName)
{
    public string Text => Encoding.UTF8.GetString(Bytes);
}

/// <summary>
/// The backend API, faked: answers each request with the function given for its path, and records what it saw
/// (path, X-Forwarded-For, Host, bearer token, body).
/// </summary>
public sealed class FakeApi : HttpMessageHandler
{
    private readonly Dictionary<string, Func<SeenRequest, CancellationToken, Task<HttpResponseMessage>>> routes = new(StringComparer.OrdinalIgnoreCase);
    public List<SeenRequest> Seen { get; } = [];
    public bool Unreachable { get; set; }

    public FakeApi On(string path, Func<SeenRequest, HttpResponseMessage> answer) => OnAsync(path, (request, _) => Task.FromResult(answer(request)));

    /// <summary>An answer that takes its time.</summary>
    public FakeApi OnAsync(string path, Func<SeenRequest, CancellationToken, Task<HttpResponseMessage>> answer)
    {
        routes[path] = answer;
        return this;
    }

    public List<SeenRequest> Calls(string path) { lock (Seen) return Seen.Where(s => s.Path == path).ToList(); }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        if (Unreachable)
            throw new HttpRequestException("Connection refused");
        var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(ct);
        var seen = new SeenRequest(
            request.Method,
            request.RequestUri!.AbsolutePath.TrimStart('/'),
            request.Headers.TryGetValues("X-Forwarded-For", out var forwarded) ? string.Join(",", forwarded) : null,
            request.Headers.Host,
            request.Headers.Authorization?.Parameter,
            body)
        {
            Query = Uri.UnescapeDataString(request.RequestUri.Query),
            Form = await PartsAsync(request.Content as MultipartFormDataContent, ct),
        };
        lock (Seen)
            Seen.Add(seen);
        return routes.TryGetValue(seen.Path, out var answer)
            ? await answer(seen, ct)
            : new HttpResponseMessage(HttpStatusCode.NotFound);
    }

    private static async Task<IReadOnlyDictionary<string, SeenPart>> PartsAsync(MultipartFormDataContent? form, CancellationToken ct)
    {
        var parts = new Dictionary<string, SeenPart>();
        foreach (var part in form ?? [])
        {
            var about = part.Headers.ContentDisposition!;
            parts[about.Name!.Trim('"')] = new SeenPart(await part.ReadAsByteArrayAsync(ct), part.Headers.ContentType?.MediaType, about.FileName?.Trim('"'));
        }
        return parts;
    }

    public static HttpResponseMessage Json(HttpStatusCode status, string json) =>
        new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    public static HttpResponseMessage Problem(HttpStatusCode status, string title, string traceId = "00-trace-01") =>
        Json(status, $$"""{"type":"about:blank","title":"{{title}}","status":{{(int)status}},"traceId":"{{traceId}}"}""");

    public static string Tokens(string access, string refresh, DateTimeOffset accessExpires, string email = "s@uni.example") =>
        $$"""{"accessToken":"{{access}}","accessTokenExpiresAt":"{{accessExpires.UtcDateTime:O}}","refreshToken":"{{refresh}}","refreshTokenExpiresAt":"{{accessExpires.AddDays(14).UtcDateTime:O}}","email":"{{email}}","role":"Student"}""";
}

/// <summary>An API client wired to the fake API, with the session, the store, the clock and the user's address.</summary>
public sealed class ClientRig
{
    public ManualTime Time { get; } = new(new DateTimeOffset(2026, 12, 26, 10, 0, 0, TimeSpan.Zero));
    public FakeApi Api { get; } = new();
    public MemorySessionStore Store { get; }
    public ClientAddress Address { get; } = new();
    public AuthSession Session { get; }
    public ApiClient Client { get; }
    public ApiOptions Settings { get; }

    /// <param name="store">Another rig's store, for two tabs of one browser ("Remember me").</param>
    public ClientRig(string? userAddress = "203.0.113.7", string? host = "api.talentbridge.example", MemorySessionStore? store = null)
    {
        Store = store ?? new MemorySessionStore();
        Address.Set(userAddress);
        Session = new AuthSession(Store, Time, new TabSessions(Options.Create(new TabSessionOptions()), Time), new BrowserKey(), NullLogger<AuthSession>.Instance);
        var http = new HttpClient(Api) { BaseAddress = new Uri("http://127.0.0.1:8080/"), Timeout = Timeout.InfiniteTimeSpan };
        Settings = new ApiOptions { BaseUrl = "http://127.0.0.1:8080", Host = host };
        Client = new ApiClient(http, Session, Address, Options.Create(Settings), Time, NullLogger<ApiClient>.Instance);
    }

    /// <summary>A signed-in session whose access token runs out at <paramref name="expiresIn"/> from now.</summary>
    public async Task SignInAsync(string access = "access-1", string refresh = "refresh-1", TimeSpan? expiresIn = null, string name = "Student One",
        string email = "s@uni.example", string role = "Student", int organizationId = 1)
    {
        var expires = Time.Now + (expiresIn ?? TimeSpan.FromMinutes(15));
        await Session.SignInAsync(new TokenResponse(access, expires.UtcDateTime, refresh, expires.AddDays(14).UtcDateTime, email, role), remember: true);
        Session.SetAccount(new AccountInfo(email, role, name, role == "Admin" ? null : organizationId, null, null, false, null, null));
    }
}
