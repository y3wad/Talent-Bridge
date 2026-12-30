namespace TalentBridge.Api;

// The backend's answers about profile pictures (backend/Pictures, D124).

/// <summary>The two pictures of an account, as in the API's addresses.</summary>
public enum PictureKind { Photo, Background }

/// <summary>
/// An account's pictures. Each is a ticket for GET api/pictures/{ticket}, which works one to two hours and only for the account
/// that got it. The part before its first dot stays the same as long as the picture does.
/// </summary>
public sealed record AccountPicturesResponse(string? Photo, string? Background)
{
    public const string Own = "api/account/pictures";

    public string? Of(PictureKind kind) => kind == PictureKind.Photo ? Photo : Background;
}
