using System.Security.Cryptography;
using Microsoft.AspNetCore.WebUtilities;

namespace TalentBridge.Auth;

/// <summary>
/// The random cookie of the browser behind this tab's connection (D97). A copied session is given newer tokens only
/// in the browser that signed in: the page's own scripts cannot read the cookie, so a copy of the stored session is
/// not enough elsewhere. Read from the page request by App.razor and set once when the interactive part starts, like
/// <see cref="ClientAddress"/>. Never logged.
/// </summary>
public sealed class BrowserKey
{
    public const string CookieName = "tb-browser";

    public string? Value { get; private set; }

    /// <summary>Takes the first valid key and ignores later calls, so it cannot change during the connection.</summary>
    public void Set(string? key)
    {
        if (Value is null && IsKey(key))
            Value = key;
    }

    /// <summary>The key the browser sent, or a new one set on the answer. It ends when the browser closes.</summary>
    public static string ReadOrCreate(HttpContext context, bool secure)
    {
        if (context.Request.Cookies[CookieName] is { } sent && IsKey(sent))
            return sent;
        var key = NewKey();
        context.Response.Cookies.Append(CookieName, key, new CookieOptions
        {
            HttpOnly = true,
            SameSite = SameSiteMode.Lax,
            Secure = secure,
            Path = "/",
            IsEssential = true,
        });
        return key;
    }

    /// <summary>256 random bits, as text that fits a cookie.</summary>
    internal static string NewKey() => WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));

    private static bool IsKey(string? value) =>
        value is { Length: 43 } && value.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');
}
