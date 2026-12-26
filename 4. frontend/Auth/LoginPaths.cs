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
    /// cannot send the user to another site after signing in.
    /// </summary>
    public static string? SafeReturn(string? returnUrl)
    {
        if (string.IsNullOrWhiteSpace(returnUrl))
            return null;
        var path = returnUrl.Trim();
        return path.StartsWith('/') || path.StartsWith('\\') || path.Contains("://") || path.Contains(':') ? null : path;
    }
}
