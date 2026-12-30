using System.Net.Http.Headers;
using TalentBridge.Api;
using TalentBridge.Auth;

namespace TalentBridge.Services;

/// <summary>
/// The photo and the background of the account that is signed in (D124): shared by the menu and the profile page, so that a new
/// photo is in both at once.
/// </summary>
public sealed class OwnPictures(ApiClient api, AuthSession session, TimeProvider time)
{
    private static readonly AccountPicturesResponse None = new(null, null);
    private static readonly TimeSpan Fresh = TimeSpan.FromMinutes(50); // the tickets work for an hour at least

    private AccountPicturesResponse pictures = None;
    private string? account; // whose pictures they are
    private DateTimeOffset readAt;
    private Task? reading;

    public AccountPicturesResponse Now => session.Account is { } now && now.Email == account ? pictures : None;

    public event Action? Changed;

    /// <summary>Asks the API unless the answer is known. Without an answer the initials are shown.</summary>
    public Task LoadAsync()
    {
        if (session.Account is not { } asking || account == asking.Email && time.GetUtcNow() - readAt < Fresh)
            return Task.CompletedTask;
        return reading is { IsCompleted: false } ? reading : reading = ReadAsync(asking.Email);
    }

    private async Task ReadAsync(string email)
    {
        if ((await api.GetAsync<AccountPicturesResponse>(AccountPicturesResponse.Own)).Value is { } answer)
            Set(email, answer);
    }

    /// <summary>Uploads or replaces a picture. The API makes its own images from it and forgets the file.</summary>
    public Task<ApiError?> UploadAsync(PictureKind kind, byte[] image, string type) => TakeAsync(
        api.PutFormAsync<AccountPicturesResponse>($"{AccountPicturesResponse.Own}/{kind}", () =>
        {
            var file = new ByteArrayContent(image);
            file.Headers.ContentType = new MediaTypeHeaderValue(type);
            return new MultipartFormDataContent { { file, "Picture", "picture" } };
        }));

    public Task<ApiError?> RemoveAsync(PictureKind kind) => TakeAsync(api.DeleteAsync<AccountPicturesResponse>($"{AccountPicturesResponse.Own}/{kind}"));

    private async Task<ApiError?> TakeAsync(Task<ApiResult<AccountPicturesResponse>> call)
    {
        var asking = session.Account?.Email;
        var result = await call;
        if (result.Value is { } answer && asking is not null)
            Set(asking, answer);
        return result.Error;
    }

    private void Set(string email, AccountPicturesResponse answer)
    {
        (account, pictures, readAt) = (email, answer, time.GetUtcNow());
        Changed?.Invoke();
    }
}
