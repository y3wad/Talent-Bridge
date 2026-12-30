using TalentBridge.Api;
using TalentBridge.Auth;

namespace TalentBridge.Services;

/// <summary>
/// How many notifications the account has not read yet (D104): shared by the bell in the top bar, which asks once a minute, and
/// the list, whose answers change it at once.
/// </summary>
public sealed class UnreadNotifications(ApiClient api, AuthSession session)
{
    private string? account; // whose number it is: the next account of this tab starts without one
    private int count;

    public int Count => session.Account is { } now && now.Email == account ? count : 0;

    public event Action? Changed;

    /// <summary>Without an answer the last number stays.</summary>
    public async Task LoadAsync()
    {
        if (session.Account is not { IsAdmin: false } asking) // an Admin has numbers in the sidebar instead (D113)
            return;
        if ((await api.GetAsync<UnreadNotificationsResponse>(UnreadNotificationsResponse.Path)).Value is { } answer)
            Set(asking.Email, answer.Unread);
    }

    /// <summary>One notification was opened.</summary>
    public Task ReadAsync(long id) => TakeAsync(api.PostAsync<UnreadNotificationsResponse>($"api/notifications/{id}/read"));

    /// <summary>Everything up to this one, so that a notification which came in the meantime stays unread.</summary>
    public Task<ApiError?> ReadUpToAsync(long id) => TakeAsync(api.PostAsync<UnreadNotificationsResponse>(UnreadNotificationsResponse.ReadPath, new { upToId = id }));

    private async Task<ApiError?> TakeAsync(Task<ApiResult<UnreadNotificationsResponse>> call)
    {
        var asking = session.Account?.Email;
        var result = await call;
        if (result.Value is { } answer)
            Set(asking, answer.Unread);
        return result.Error;
    }

    private void Set(string? email, int unread)
    {
        var before = Count;
        (account, count) = (email, unread);
        if (Count != before)
            Changed?.Invoke();
    }
}
