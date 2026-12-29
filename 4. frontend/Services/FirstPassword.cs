using System.Security.Cryptography;

namespace TalentBridge.Services;

/// <summary>
/// A first password for somebody else's account: four groups of four, easy to read out and to type, without letters and
/// digits that look alike. Its owner changes it after the first sign-in.
/// </summary>
public static class FirstPassword
{
    private const string Letters = "abcdefghjkmnpqrstuvwxyz23456789";

    public static string Suggest() => string.Join('-', Enumerable.Range(0, 4).Select(_ => RandomNumberGenerator.GetString(Letters, 4)));
}
