using TalentBridge.Api;
using TalentBridge.Auth;

namespace TalentBridge.Services;

/// <summary>
/// The pictures of people (D124), one copy per page connection. The API gives them only to the account they were shown to, so the
/// server fetches them and writes them into the page: they have no address that anybody else could open. A small photo has 2 to 4 KB.
/// </summary>
public sealed class Photos(ApiClient api, AuthSession session)
{
    private const int Most = 200;
    private readonly Dictionary<string, Task<string?>> pictures = [];
    private readonly SemaphoreSlim few = new(4); // a long list asks for all of its photos at once
    private string? account; // whose pictures these are: the next account of this tab starts without them

    /// <summary>The picture as the address of an image, or null when it is gone or cannot be read now.</summary>
    public Task<string?> GetAsync(string ticket, bool large = false)
    {
        if (session.Account?.Email != account || pictures.Count >= Most)
        {
            pictures.Clear();
            account = session.Account?.Email;
        }
        var key = NameOf(ticket) + (large ? "+" : "");
        if (pictures.TryGetValue(key, out var known) && known is not { IsCompletedSuccessfully: true, Result: null })
            return known;
        return pictures[key] = ReadAsync(ticket, large);
    }

    /// <summary>The same for the same picture, although every hour brings another ticket for it.</summary>
    public static string? NameOf(string? ticket) => ticket?.Split('.')[0];

    private async Task<string?> ReadAsync(string ticket, bool large)
    {
        await few.WaitAsync();
        try
        {
            var answer = await api.GetFileAsync($"api/pictures/{ticket}?size={(large ? "Large" : "Small")}");
            return answer.Succeeded ? $"data:{answer.Value.ContentType};base64,{Convert.ToBase64String(answer.Value.Content)}" : null;
        }
        finally
        {
            few.Release();
        }
    }
}
