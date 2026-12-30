namespace TalentBridge.Auth;

/// <summary>Links to the sign-in page that bring the user back afterwards.</summary>
public static class LoginPaths
{
    public static string ForReturn(string returnPath, bool expired)
    {
        var path = returnPath.Split('#')[0];
        var query = new List<string>();
        if (!string.IsNullOrEmpty(path) && !path.StartsWith("login", StringComparison.OrdinalIgnoreCase))
            query.Add("returnUrl=" + Uri.EscapeDataString(path));
        if (expired)
            query.Add("expired=1");
        return query.Count == 0 ? "login" : "login?" + string.Join('&', query);
    }

    /// <summary>
    /// A return path from the query string, kept only when it is a page of this site (a relative path), so a link
    /// cannot send the user to another site after signing in. Browsers skip control characters at the start of an address
    /// and read "\" as "/", so neither may be anywhere in it (D125).
    /// </summary>
    public static string? SafeReturn(string? returnUrl)
    {
        if (string.IsNullOrWhiteSpace(returnUrl))
            return null;
        var path = returnUrl.Trim();
        return path.StartsWith('/') || path.Any(c => c is ':' or '\\' || char.IsControl(c)) ? null : path;
    }
}
