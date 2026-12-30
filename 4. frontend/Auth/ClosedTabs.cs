using TalentBridge.Api;

namespace TalentBridge.Auth;

/// <summary>
/// Ends sign-ins without "Remember me" whose tabs were closed, or that nobody used for 8 hours (D109). Opening a closed tab
/// again (Ctrl+Shift+T) brings back what it had stored; by then the API no longer takes that token.
/// </summary>
public sealed class ClosedTabs(TabSessions sessions, IServiceScopeFactory scopes, TimeProvider time, ILogger<ClosedTabs> logger) : BackgroundService
{
    /// <summary>Where a page says that it closes (js/app.js, "watchSession"). The body is its key.</summary>
    public const string Path = "/tab-closed";

    private static readonly TimeSpan LookEvery = TimeSpan.FromSeconds(5);

    private readonly List<string> toRevoke = [];

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(LookEvery, time);
        while (await timer.WaitForNextTickAsync(stoppingToken))
            try
            {
                await EndUnusedAsync(stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(ex, "The sign-ins of closed tabs could not be ended; it is tried again.");
            }
    }

    /// <summary>
    /// The session ends here first, so an opened tab stays signed out also while the API cannot be reached. The API is asked
    /// again until it has revoked the token.
    /// </summary>
    internal async Task EndUnusedAsync(CancellationToken ct = default)
    {
        toRevoke.AddRange(sessions.EndUnused());
        if (toRevoke.Count == 0)
            return;
        await using var scope = scopes.CreateAsyncScope();
        var api = scope.ServiceProvider.GetRequiredService<ApiClient>();
        var revoked = 0;
        while (toRevoke.Count > 0 && await api.RevokeAsync(toRevoke[^1], ct))
        {
            toRevoke.RemoveAt(toRevoke.Count - 1);
            revoked++;
        }
        if (revoked > 0)
            logger.LogInformation("{Count} sign-ins without \"Remember me\" ended: their tabs were closed, or not used for a long time.", revoked);
    }

    /// <summary>The page's last words. Always the same answer, which nobody reads.</summary>
    public static async Task<IResult> ReceiveAsync(HttpContext context, TabSessions sessions)
    {
        var body = new char[64]; // a key has 43
        using var reader = new StreamReader(context.Request.Body);
        var length = await reader.ReadBlockAsync(body, context.RequestAborted);
        sessions.Close(new string(body, 0, length), context.Request.Cookies[BrowserKey.CookieName]);
        return Results.NoContent();
    }
}
