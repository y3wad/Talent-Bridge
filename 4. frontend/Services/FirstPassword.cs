using System.Security.Cryptography;
using TalentBridge.Data;

namespace TalentBridge.Services;

/// <summary>
/// A first password for somebody else's account: four groups of four, easy to read out and to type, without letters and
/// digits that look alike. Its owner changes it after the first sign-in.
/// </summary>
public static class FirstPassword
{
    private const string Letters = "abcdefghjkmnpqrstuvwxyzABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    /// <summary>One that keeps the password standard (D129): most do, and the others are drawn again.</summary>
    public static string Suggest()
    {
        while (true)
        {
            var password = string.Join('-', Enumerable.Range(0, 4).Select(_ => RandomNumberGenerator.GetString(Letters, 4)));
            if (PasswordStandard.Broken(password, null, null).Count == 0)
                return password;
        }
    }
}
