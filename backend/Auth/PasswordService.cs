using Microsoft.AspNetCore.Identity;

namespace backend.Auth;

/// <summary>
/// Hashes and checks passwords with ASP.NET Core Identity's PasswordHasher (PBKDF2, salted).
/// Used for accounts and for pending applications, so it is not tied to one entity.
/// </summary>
public class PasswordService
{
    private static readonly object User = new();
    private readonly PasswordHasher<object> _hasher = new();

    public string Hash(string password) => _hasher.HashPassword(User, password);

    /// <summary>Checks a password. <paramref name="rehashNeeded"/> is true when the stored hash uses old settings.</summary>
    public bool Verify(string hash, string password, out bool rehashNeeded)
    {
        var result = _hasher.VerifyHashedPassword(User, hash, password);
        rehashNeeded = result == PasswordVerificationResult.SuccessRehashNeeded;
        return result != PasswordVerificationResult.Failed;
    }
}
