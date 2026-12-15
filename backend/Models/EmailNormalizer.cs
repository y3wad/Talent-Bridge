namespace backend.Models;

/// <summary>
/// Accounts.Email and Students.Email are primary keys and foreign keys in several tables,
/// so every email is trimmed and lowercased before it is checked or saved.
/// </summary>
public static class EmailNormalizer
{
    public static string Normalize(string email)
    {
        if (string.IsNullOrWhiteSpace(email))
            throw new ArgumentException("Email is required.", nameof(email));

        return email.Trim().ToLowerInvariant();
    }
}
