using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.JSInterop;
using TalentBridge.Api;
using TalentBridge.Auth;

namespace frontend.Tests.Infrastructure;

/// <summary>
/// The backend's sessions, as strict as they can be: every refresh token works once, and a swapped token used again
/// ends every session of the account (D29, without the grace window of D94).
/// </summary>
public sealed class StrictBackend
{
    private readonly Lock gate = new();
    private readonly Dictionary<string, (string Email, bool Swapped, bool Revoked)> refreshTokens = [];
    private readonly Dictionary<string, string> accessTokens = [];
    private int issued;

    public ManualTime Time { get; } = new(new DateTimeOffset(2026, 12, 28, 10, 0, 0, TimeSpan.Zero));
    public FakeApi Api { get; } = new();

    /// <summary>How often a swapped token was used again.</summary>
    public int Alarms { get; private set; }

    /// <summary>Runs in the middle of a refresh, before its answer.</summary>
    public Action DuringRefresh { get; set; } = () => { };

    public HttpStatusCode? RefreshFailsWith { get; set; }

    /// <summary>The accounts that something was done as: a POST or PUT to api/actions.</summary>
    public List<string> Done { get; } = [];

    public StrictBackend()
    {
        Api.On("api/auth/login", r => Pair(Field(r, "email")))
           .On("api/auth/refresh", r => { DuringRefresh(); return Refresh(Field(r, "refreshToken")); })
           .On("api/auth/logout", r => { lock (gate) Revoke(Field(r, "refreshToken")); return new HttpResponseMessage(HttpStatusCode.NoContent); })
           .On("api/auth/password", r => Bearer(r) is { } email ? ChangePassword(email) : new HttpResponseMessage(HttpStatusCode.Unauthorized))
           .On("api/actions", r =>
           {
               if (Bearer(r) is not { } email)
                   return new HttpResponseMessage(HttpStatusCode.Unauthorized);
               Done.Add(email);
               return new HttpResponseMessage(HttpStatusCode.NoContent);
           })
           .On("api/auth/me", r => Bearer(r) is { } email
                ? FakeApi.Json(HttpStatusCode.OK, $$"""{"email":"{{email}}","role":"Student","name":"{{email}}","organizationId":1}""")
                : new HttpResponseMessage(HttpStatusCode.Unauthorized));
    }

    public int Calls(string path) { lock (Api.Seen) return Api.Seen.Count(s => s.Path == path); }

    /// <summary>Every token given out so far.</summary>
    public List<string> Issued { get { lock (gate) return [.. refreshTokens.Keys, .. accessTokens.Keys]; } }

    private HttpResponseMessage Refresh(string token)
    {
        lock (gate)
        {
            if (RefreshFailsWith is { } status)
                return FakeApi.Problem(status, "Not now.");
            if (!refreshTokens.TryGetValue(token, out var known) || known.Revoked && !known.Swapped)
                return FakeApi.Problem(HttpStatusCode.Unauthorized, "Invalid email or password.");
            if (known.Swapped)
            {
                Alarms++;
                RevokeAll(known.Email);
                return FakeApi.Problem(HttpStatusCode.Unauthorized, "Invalid email or password.");
            }
            refreshTokens[token] = known with { Swapped = true };
            return Pair(known.Email);
        }
    }

    private HttpResponseMessage ChangePassword(string email)
    {
        lock (gate)
        {
            RevokeAll(email);
            return Pair(email);
        }
    }

    private HttpResponseMessage Pair(string email)
    {
        lock (gate)
        {
            var (access, refresh) = ($"access-token-{++issued}", $"refresh-token-{issued}");
            refreshTokens[refresh] = (email, false, false);
            accessTokens[access] = email;
            return FakeApi.Json(HttpStatusCode.OK, FakeApi.Tokens(access, refresh, Time.Now.AddMinutes(15), email));
        }
    }

    private void RevokeAll(string email)
    {
        foreach (var token in refreshTokens.Where(t => t.Value.Email == email).Select(t => t.Key).ToList())
            Revoke(token);
    }

    private void Revoke(string token)
    {
        if (refreshTokens.TryGetValue(token, out var known))
            refreshTokens[token] = known with { Revoked = true };
    }

    private string? Bearer(SeenRequest request) { lock (gate) return accessTokens.GetValueOrDefault(request.Bearer ?? string.Empty); }

    private static string Field(SeenRequest request, string name) => JsonDocument.Parse(request.Body).RootElement.GetProperty(name).GetString()!;
}

/// <summary>One run of the frontend's server: its list of shared sessions, and everything it logged.</summary>
public sealed class FrontendServer(StrictBackend backend, int maxTabSessions = 100)
{
    private ClosedTabs? closedTabs;

    public StrictBackend Backend { get; } = backend;
    public TabSessions Sessions { get; } = new(Options.Create(new TabSessionOptions { MaxTabSessions = maxTabSessions }), backend.Time);
    public RecordingLogs Logs { get; } = new();

    /// <summary>Time passes, and the server looks for closed tabs (D109).</summary>
    public async Task PassAsync(TimeSpan time)
    {
        Backend.Time.Advance(time);
        await (closedTabs ??= new ClosedTabs(Sessions, new ServiceCollection().AddScoped(_ => OwnClient()).BuildServiceProvider()
            .GetRequiredService<IServiceScopeFactory>(), Backend.Time, Logs.For<ClosedTabs>())).EndUnusedAsync();
    }

    /// <summary>The API client that the server uses on its own, without a tab.</summary>
    private ApiClient OwnClient() => new(new HttpClient(Backend.Api, disposeHandler: false) { BaseAddress = new Uri("http://127.0.0.1:8080/") },
        new AuthSession(new MemorySessionStore(), Backend.Time, Sessions, new BrowserKey(), Logs.For<AuthSession>()), new ClientAddress(),
        Options.Create(new ApiOptions()), Backend.Time, Logs.For<ApiClient>());
}

/// <summary>A browser: its cookie.</summary>
public sealed class Browser
{
    public string Cookie { get; } = BrowserKey.NewKey();
}

/// <summary>A browser tab: its storage, and its connection to the server while it is open.</summary>
public sealed class Tab
{
    public FrontendServer Server { get; }
    public Browser Browser { get; }
    public FakeBrowserStorage Storage { get; }
    public AuthSession Session { get; }
    public ApiClient Api { get; }
    public SignInService SignIn { get; }

    /// <summary>Set when the tab was sent to sign in again.</summary>
    public bool SentToSignIn { get; private set; }

    /// <summary>The page load found another account than the tab showed before (D90).</summary>
    public bool Switched { get; private set; }

    private Tab(FrontendServer server, Browser browser, FakeBrowserStorage storage)
    {
        (Server, Browser, Storage) = (server, browser, storage);
        var key = new BrowserKey();
        key.Set(browser.Cookie);
        Session = new AuthSession(storage.Store, server.Backend.Time, server.Sessions, key, server.Logs.For<AuthSession>());
        Session.Expired += () => SentToSignIn = true;
        var http = new HttpClient(server.Backend.Api) { BaseAddress = new Uri("http://127.0.0.1:8080/") };
        var address = new ClientAddress();
        address.Set("203.0.113.7");
        Api = new ApiClient(http, Session, address, Options.Create(new ApiOptions()), server.Backend.Time, server.Logs.For<ApiClient>());
        SignIn = new SignInService(Api, Session);
    }

    /// <summary>Opens a page: the stored session, if any, signs back in.</summary>
    public static async Task<Tab> OpenAsync(FrontendServer server, Browser browser, FakeBrowserStorage? storage = null)
    {
        var tab = Loading(server, browser, storage ?? new FakeBrowserStorage());
        tab.Switched = await tab.SignIn.RestoreAsync();
        return tab;
    }

    /// <summary>A page before its stored session is read, for SessionGate.</summary>
    public static Tab Loading(FrontendServer server, Browser browser, FakeBrowserStorage storage) => new(server, browser, storage);

    /// <summary>A new tab, signed in.</summary>
    public static async Task<Tab> SignedInAsync(FrontendServer server, Browser browser, string email = "one@uni.example", bool remember = false)
    {
        var tab = await OpenAsync(server, browser);
        await tab.SignInAsync(email, remember);
        return tab;
    }

    public async Task SignInAsync(string email, bool remember = false) =>
        Assert.Equal(SignInStep.SignedIn, (await SignIn.SignInAsync(email, "password", remember)).Step);

    /// <summary>"Duplicate tab": the browser copies the session storage and opens the same page.</summary>
    public Task<Tab> DuplicateAsync(Browser? inBrowser = null) => OpenAsync(Server, inBrowser ?? Browser, Storage.Copy());

    /// <summary>The connection ends without a word: the tab sleeps, or the browser crashed. Its storage stays as it was.</summary>
    public Tab Sleep() { Session.Dispose(); return this; }

    /// <summary>The tab is closed: its page says so (D109), and its connection ends. Either can come first.</summary>
    public Tab Close(bool disconnectedFirst = false)
    {
        if (disconnectedFirst)
            Session.Dispose();
        Server.Sessions.Close(Session.PageKey, Browser.Cookie);
        Session.Dispose();
        return this;
    }

    /// <summary>The page loads again in the same tab, perhaps after a restart of the server. For the page it is like closing.</summary>
    public Task<Tab> ReloadAsync(FrontendServer? server = null)
    {
        (server ?? Server).Sessions.Close(Session.PageKey, Browser.Cookie);
        Session.Dispose();
        return OpenAsync(server ?? Server, Browser, Storage);
    }

    /// <summary>"Reopen closed tab" (Ctrl+Shift+T): the browser brings the tab back with its session storage.</summary>
    public Task<Tab> ReopenAsync(FrontendServer? server = null) => OpenAsync(server ?? Server, Browser, Storage);

    /// <summary>A call from a page, as the account that the tab is signed in with.</summary>
    public async Task<string?> WhoAmIAsync() => (await Api.GetAsync<MeResponse>("api/auth/me")).Value?.Email;

    /// <summary>The user sends something. Null: it was carried out (see <see cref="StrictBackend.Done"/>).</summary>
    public async Task<string?> ActAsync() => (await Api.PostAsync<NoContent>("api/actions", new { text = "from the page" })).Error?.Title;

    public string? RefreshToken => Session.Tokens?.RefreshToken;
    public StoredSession? Stored => Storage.Store.LoadAsync().Result;
}

/// <summary>The browser's storage behind the real <see cref="BrowserSessionStore"/>: session storage per tab, local storage shared.</summary>
public sealed class FakeBrowserStorage : IJSRuntime
{
    private static readonly IDataProtectionProvider Keys = new EphemeralDataProtectionProvider();
    private readonly Dictionary<string, string> tab;
    private readonly Dictionary<string, string> local;

    public ISessionStore Store { get; }

    /// <summary>The tab is asleep: nothing reaches its browser.</summary>
    public bool Unreachable { get; set; }

    public FakeBrowserStorage(Dictionary<string, string>? sharedLocal = null) : this([], sharedLocal ?? []) { }

    private FakeBrowserStorage(Dictionary<string, string> tab, Dictionary<string, string> local)
    {
        (this.tab, this.local) = (tab, local);
        Store = new BrowserSessionStore(
            new(this, Keys), new(this, Keys), Microsoft.Extensions.Logging.Abstractions.NullLogger<BrowserSessionStore>.Instance);
    }

    /// <summary>What "duplicate tab" and window.open do: the copy starts with the same session storage.</summary>
    public FakeBrowserStorage Copy() => new(new Dictionary<string, string>(tab), local);

    /// <summary>Another tab of the same browser, opened from the address bar.</summary>
    public FakeBrowserStorage NewTab() => new([], local);

    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
    {
        if (Unreachable)
            throw new JSDisconnectedException("The tab is asleep.");
        var storage = identifier.StartsWith("sessionStorage.", StringComparison.Ordinal) ? tab : local;
        var key = (string)args![0]!;
        object? answer = null;
        switch (identifier.Split('.')[1])
        {
            case "getItem": answer = storage.GetValueOrDefault(key); break;
            case "setItem": storage[key] = (string)args[1]!; break;
            case "removeItem": storage.Remove(key); break;
            default: throw new NotSupportedException(identifier);
        }
        return ValueTask.FromResult((TValue)answer!);
    }

    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken ct, object?[]? args) => InvokeAsync<TValue>(identifier, args);
}

/// <summary>Everything that was logged, at every level.</summary>
public sealed class RecordingLogs
{
    private readonly List<string> lines = [];
    public string All { get { lock (lines) return string.Join('\n', lines); } }
    public ILogger<T> For<T>() => new Logger<T>(this);

    private sealed class Logger<T>(RecordingLogs logs) : ILogger<T>
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel level) => true;
        public void Log<TState>(LogLevel level, EventId id, TState state, Exception? error, Func<TState, Exception?, string> format)
        {
            lock (logs.lines)
                logs.lines.Add($"{level} {format(state, error)} {error}");
        }
    }
}
