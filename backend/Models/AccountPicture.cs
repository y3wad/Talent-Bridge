namespace backend.Models;

/// <summary>The two pictures an account can have (D124).</summary>
public enum PictureKind
{
    /// <summary>The photo of the person, shown wherever the site already shows that person.</summary>
    Photo,
    /// <summary>The background of the own profile page. Only the owner and Admins see it.</summary>
    Background
}

/// <summary>
/// A picture that an account has now (D124); at most one of each <see cref="Kind"/>. A replaced or removed one leaves no
/// row and no file. The files are images that this server made; the uploaded file itself is never stored.
/// </summary>
public class AccountPicture
{
    private string _accountEmail = string.Empty;

    public int Id { get; set; }

    public string AccountEmail
    {
        get => _accountEmail;
        set => _accountEmail = EmailNormalizer.Normalize(value);
    }

    public PictureKind Kind { get; set; }

    /// <summary>The random name of its files (32 hex characters). Every upload gets a new one.</summary>
    public string Name { get; set; } = string.Empty;

    public DateTime UploadedAt { get; set; }

    public Account Account { get; set; } = null!;
}
