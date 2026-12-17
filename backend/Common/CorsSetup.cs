namespace backend.Common;

/// <summary>
/// Cross-origin access (D69): only the origins listed in <c>Cors:AllowedOrigins</c> may call the API and the support
/// hub from a browser, with credentials (the SignalR client sends them). No wildcard; with no origin listed, no
/// cross-origin call is allowed. A wrong entry stops the startup, so a typo cannot silently open or close the API.
/// </summary>
public static class CorsSetup
{
    public const string SectionName = "Cors:AllowedOrigins";
    public const string PolicyName = "TalentBridgeClients";

    public static IServiceCollection AddTalentBridgeCors(this IServiceCollection services, IConfiguration configuration)
    {
        var origins = ReadOrigins(configuration);
        return services.AddCors(options => options.AddPolicy(PolicyName, policy =>
        {
            if (origins.Count == 0)
                return; // no origin allowed: the policy adds no CORS headers
            policy.WithOrigins([.. origins])
                .AllowAnyMethod()
                .AllowAnyHeader()
                .AllowCredentials();
        }));
    }

    /// <summary>The configured origins, checked and normalized ("https://app.example", no trailing slash).</summary>
    public static IReadOnlyList<string> ReadOrigins(IConfiguration configuration)
    {
        var entries = configuration.GetSection(SectionName).Get<string[]>() ?? [];
        var origins = new List<string>();
        foreach (var raw in entries)
        {
            var entry = raw?.Trim() ?? string.Empty;
            if (entry.Length == 0)
                continue;
            if (entry.Contains('*'))
                throw new InvalidOperationException(
                    $"{SectionName} must list exact origins; a wildcard (\"{entry}\") is not allowed.");
            if (!Uri.TryCreate(entry, UriKind.Absolute, out var uri)
                || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp)
                || uri.PathAndQuery != "/" || !string.IsNullOrEmpty(uri.Fragment) || !string.IsNullOrEmpty(uri.UserInfo))
                throw new InvalidOperationException(
                    $"{SectionName} entry \"{entry}\" is not an origin. Use the scheme, host and optional port only, for example https://app.talentbridge.example.");
            origins.Add(uri.GetLeftPart(UriPartial.Authority));
        }
        return origins.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }
}
