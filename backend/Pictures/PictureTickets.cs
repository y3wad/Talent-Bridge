using System.Buffers.Text;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using backend.Auth;
using backend.Models;
using Microsoft.Extensions.Options;

namespace backend.Pictures;

/// <summary>
/// Who may see a picture (D124): whoever just got an answer that shows its owner. Such an answer carries a ticket, which
/// names the picture, ends after one to two hours and works only for the account the answer was for. So the rules about
/// who sees whom stay in one place, and a copied address is worth nothing to anybody else.
/// </summary>
public sealed class PictureTickets(IOptions<JwtOptions> jwt, TimeProvider time)
{
    public const int MaxLength = 120;

    private readonly byte[] _key = TokenService.DeriveKey(jwt.Value.SigningKey, "TalentBridge.PictureTicket.v1");

    /// <summary>The same ticket for a whole hour, so that a page which is read again need not fetch the picture again.</summary>
    public string Create(string viewerEmail, string name)
    {
        var ends = (time.GetUtcNow().ToUnixTimeSeconds() / 3600 + 2).ToString(CultureInfo.InvariantCulture);
        return $"{name}.{ends}.{Seal(viewerEmail, name, ends)}";
    }

    /// <summary>The name of the picture, or null when the ticket is not one for this viewer or has ended.</summary>
    public string? Read(string viewerEmail, string ticket)
    {
        if (ticket.Length > MaxLength || ticket.Split('.') is not [var name, var ends, var seal]
            || !CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(seal), Encoding.UTF8.GetBytes(Seal(viewerEmail, name, ends))))
            return null;
        return long.Parse(ends, CultureInfo.InvariantCulture) * 3600 > time.GetUtcNow().ToUnixTimeSeconds() ? name : null; // sealed, so it is a number
    }

    private string Seal(string viewerEmail, string name, string ends) => Base64Url.EncodeToString(
        HMACSHA256.HashData(_key, Encoding.UTF8.GetBytes($"{name}:{ends}:{EmailNormalizer.Normalize(viewerEmail)}")));
}
