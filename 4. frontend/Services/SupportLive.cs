using System.Net;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.Options;
using TalentBridge.Api;
using TalentBridge.Auth;

namespace TalentBridge.Services;

/// <summary>
/// News about support conversations as they happen (D120). The events may come on any thread, so components answer them inside
/// their InvokeAsync. Whoever listens also reads from the API, which stays the source of what is shown.
/// </summary>
public interface ISupportLive
{
    /// <summary>The connection was lost, or never came about, and is being tried again.</summary>
    bool IsLost { get; }

    /// <summary><see cref="IsLost"/> changed.</summary>
    event Action? StateChanged;

    /// <summary>A new message in a conversation that was joined.</summary>
    event Action<MessageResponse>? MessageAdded;

    /// <summary>A conversation is new or has changed. The visitor may no longer be allowed to see it: a university's can move to another college.</summary>
    event Action<ThreadSummaryResponse>? ThreadChanged;

    /// <summary>Something may have been missed: the connection is there (again), or what the visitor may see has changed. Read it all again.</summary>
    event Action? Missed;

    /// <summary>Starts to listen, for as long as the tab is open and the account stays the same.</summary>
    void Open();

    /// <summary>Listens to a conversation's messages. When it returns on a working connection, no message is missed from then on.</summary>
    Task JoinAsync(int threadId);

    void Leave(int threadId);
}

/// <summary>
/// The connection to the API's support hub (/hubs/support), one per browser tab, held by this server: a browser never reaches the
/// API (D88). It carries the same user address, host name and token as every other call. It only listens: messages are sent
/// through <see cref="ApiClient"/>, so that they are protected against a change of the account (D90) and their errors are shown
/// like all others. A lost connection is tried again, for ever, with growing pauses.
/// </summary>
public sealed class SupportLive : ISupportLive, IAsyncDisposable
{
    public const string Path = "hubs/support";

    /// <summary>A connection that held this long was a good one: the pauses start over.</summary>
    private static readonly TimeSpan Settled = TimeSpan.FromSeconds(30);

    private readonly ApiClient api;
    private readonly AuthSession session;
    private readonly SignInService signIn;
    private readonly ClientAddress address;
    private readonly ApiOptions options;
    private readonly TimeProvider time;
    private readonly ILogger<SupportLive> logger;

    private readonly Lock gate = new();
    private readonly HashSet<int> joined = [];
    private HubConnection? connection;     // only while it works
    private CancellationTokenSource? stop; // of the connection that is kept up now
    private Task running = Task.CompletedTask;
    private string? account;
    private bool disposed;

    public SupportLive(ApiClient api, AuthSession session, SignInService signIn, ClientAddress address, IOptions<ApiOptions> options, TimeProvider time, ILogger<SupportLive> logger)
    {
        (this.api, this.session, this.signIn, this.address, this.options, this.time, this.logger) = (api, session, signIn, address, options.Value, time, logger);
        session.Changed += OnSessionChanged;
    }

    /// <summary>The pauses before the next try. The last one is repeated.</summary>
    internal TimeSpan[] Pauses { get; init; } = [.. new[] { 1, 2, 5, 10, 20, 30 }.Select(s => TimeSpan.FromSeconds(s))];

    public bool IsLost { get; private set; }

    public event Action? StateChanged;
    public event Action<MessageResponse>? MessageAdded;
    public event Action<ThreadSummaryResponse>? ThreadChanged;
    public event Action? Missed;

    public void Open()
    {
        lock (gate)
        {
            if (disposed || stop is not null || !session.IsSignedIn)
                return;
            account = session.Account!.Email;
            var stopped = (stop = new CancellationTokenSource()).Token;
            running = Task.Run(() => KeepUpAsync(stopped));
        }
    }

    public async Task JoinAsync(int threadId)
    {
        HubConnection? now;
        lock (gate)
        {
            joined.Add(threadId);
            now = connection;
        }
        if (now is not null)
            await JoinAsync(now, threadId);
    }

    public void Leave(int threadId)
    {
        HubConnection? now;
        lock (gate)
        {
            joined.Remove(threadId);
            now = connection;
        }
        if (now is not null)
            _ = QuietlyAsync(() => now.InvokeAsync("LeaveThread", threadId));
    }

    private Task JoinAsync(HubConnection hub, int threadId) => QuietlyAsync(() => hub.InvokeAsync("JoinThread", threadId));

    // The hub refuses a conversation that the account may not see. The page learns that from the API.
    private async Task QuietlyAsync(Func<Task> call)
    {
        try
        {
            await call();
        }
        catch (Exception ex)
        {
            logger.LogInformation("The support hub did not answer a call: {Error}", ex is HubException ? ex.Message : ex.GetType().Name);
        }
    }

    /// <summary>Connects, waits until the connection is lost, and starts again.</summary>
    private async Task KeepUpAsync(CancellationToken stopped)
    {
        string? used = null, refused = null; // the last token, and the one that the API did not accept
        for (var failed = 0; !stopped.IsCancellationRequested; failed++)
        {
            try
            {
                var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                await using var hub = Build(async () => used = await TokenAsync(refused, stopped), stopped);
                hub.Closed += _ => { closed.TrySetResult(); return Task.CompletedTask; };
                await hub.StartAsync(stopped);

                var since = time.GetUtcNow();
                if (!TakeUp(hub, stopped))
                    return;
                await JoinAllAsync(hub);
                SetLost(false);
                Missed?.Invoke();
                await closed.Task.WaitAsync(stopped);
                if (time.GetUtcNow() - since >= Settled)
                    failed = 0;
                logger.LogInformation("The connection to the support hub was lost.");
            }
            catch (Exception ex) when (!stopped.IsCancellationRequested)
            {
                refused = ex is HttpRequestException { StatusCode: HttpStatusCode.Unauthorized } ? used : null;
                logger.LogWarning("The support hub could not be reached: {Error}", ex.Message);
            }
            catch
            {
                return;
            }
            if (!TakeUp(null, stopped))
                return;
            SetLost(true);
            // Not all tabs at the same moment when the API was restarted.
            var pause = Pauses[Math.Min(failed, Pauses.Length - 1)] * (1 + Random.Shared.NextDouble() / 2);
            try { await Task.Delay(pause, stopped); }
            catch (OperationCanceledException) { return; }
        }
    }

    /// <summary>False: this account's time is over, and the field may already hold the connection of the next one.</summary>
    private bool TakeUp(HubConnection? hub, CancellationToken stopped)
    {
        lock (gate)
        {
            if (!stopped.IsCancellationRequested)
                connection = hub;
            return !stopped.IsCancellationRequested;
        }
    }

    private async Task JoinAllAsync(HubConnection hub)
    {
        int[] threads;
        lock (gate)
            threads = [.. joined];
        foreach (var id in threads)
            await JoinAsync(hub, id);
    }

    // On the tab's own connection, like every other renewal: it may have to ask the browser for the newest token.
    private async Task<string> TokenAsync(string? refused, CancellationToken stopped)
    {
        string? token = null;
        await session.RunOnTab(async () => token = await api.AccessTokenAsync(refused, stopped));
        return token ?? throw new InvalidOperationException("There is no access token now.");
    }

    private HubConnection Build(Func<Task<string?>> token, CancellationToken stopped)
    {
        var hub = new HubConnectionBuilder()
            .WithUrl(new Uri(new Uri(options.BaseUrl.TrimEnd('/') + "/"), Path), http =>
            {
                http.AccessTokenProvider = token; // sent as a header, never in the address
                if (!string.IsNullOrWhiteSpace(options.Host))
                    http.Headers["Host"] = options.Host;
                if (address.Value is { } user)
                    http.Headers["X-Forwarded-For"] = user;
            })
            .AddJsonProtocol(json => json.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter()))
            .Build();
        hub.On<MessageResponse>("MessageAdded", message => { if (!stopped.IsCancellationRequested) MessageAdded?.Invoke(message); });
        foreach (var name in new[] { "ThreadUpdated", "ThreadListChanged", "ThreadOpened" })
            hub.On<ThreadSummaryResponse>(name, thread => { if (!stopped.IsCancellationRequested) ThreadChanged?.Invoke(thread); });
        hub.On("AccessChanged", () => AccessChangedAsync(hub, stopped));
        return hub;
    }

    /// <summary>
    /// The account belongs to another college now, or it became or stopped being the lead (D55). The whole site goes by the
    /// account's place, so it is read again first.
    /// </summary>
    private async Task AccessChangedAsync(HubConnection hub, CancellationToken stopped)
    {
        await session.RunOnTab(() => signIn.ReloadAccountAsync(stopped));
        if (stopped.IsCancellationRequested)
            return;
        await JoinAllAsync(hub);
        Missed?.Invoke();
    }

    private void SetLost(bool lost)
    {
        if (IsLost == lost)
            return;
        IsLost = lost;
        StateChanged?.Invoke();
    }

    /// <summary>The account signed out, or it is another one now: nothing may reach it any more.</summary>
    private void OnSessionChanged()
    {
        if (account is not null && (!session.IsSignedIn || session.Account!.Email != account))
            Close();
    }

    private Task Close()
    {
        lock (gate)
        {
            stop?.Cancel();
            (stop, connection, account) = (null, null, null);
            joined.Clear();
            IsLost = false;
            return running;
        }
    }

    public async ValueTask DisposeAsync()
    {
        session.Changed -= OnSessionChanged;
        disposed = true;
        try { await Close().WaitAsync(TimeSpan.FromSeconds(5)); }
        catch (TimeoutException) { } // it ends by itself
    }
}
