namespace backend.Common;

/// <summary>
/// Checks run once at startup outside Development (D85): a setting the app cannot work without stops the startup
/// with a message naming its environment variable; a setting left open on purpose for development is warned about.
/// </summary>
public static class StartupChecks
{
    /// <summary>
    /// Stops the startup unless <paramref name="path"/> names a folder the app can create and write to. The message
    /// names the setting and its environment variable, not the path (D73: paths stay out of logs and errors).
    /// </summary>
    public static void RequireWritableFolder(string? path, string setting, string reason)
    {
        var variable = setting.Replace(":", "__");
        if (string.IsNullOrWhiteSpace(path))
            throw new InvalidOperationException(
                $"{setting} is not set. Outside Development it must name a private folder {reason}. Set the {variable} environment variable.");
        try
        {
            var folder = Directory.CreateDirectory(Path.GetFullPath(path));
            var probe = Path.Combine(folder.FullName, $".write-check-{Guid.NewGuid():N}");
            File.WriteAllBytes(probe, [1]);
            File.Delete(probe);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            throw new InvalidOperationException(
                $"{setting} is not a folder the app can write to ({ex.GetType().Name}). Set the {variable} environment variable to a private folder {reason} that the app's account can write to.");
        }
    }

    /// <summary>Warns about the settings that are open in development and should be narrowed in production.</summary>
    public static void WarnAboutOpenSettings(IConfiguration configuration, ILogger logger)
    {
        if (string.Equals(configuration["AllowedHosts"]?.Trim(), "*", StringComparison.Ordinal) || string.IsNullOrWhiteSpace(configuration["AllowedHosts"]))
            logger.LogWarning("AllowedHosts is \"*\": requests naming any host are served. Set the AllowedHosts environment variable to the API's public host names (D74).");
        if (CorsSetup.ReadOrigins(configuration).Count == 0)
            logger.LogWarning("Cors:AllowedOrigins is empty: browsers cannot call the API from another origin, the frontend's included. Set Cors__AllowedOrigins__0 to the frontend's origin (D69).");
    }
}
