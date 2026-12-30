using backend.Auth;
using backend.Email;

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

    /// <summary>
    /// Email (D100). Without it nobody can register, which is said here and to the student; the check is never skipped.
    /// A folder instead of a mail server is for development, and for a test site's invented addresses only.
    /// </summary>
    public static void CheckEmail(EmailOptions email, EmailCodeOptions codes, bool development, ILogger logger)
    {
        if (codes.KeptForCodes < 0 || codes.KeptForCodes >= codes.DailyTotal)
            throw new InvalidOperationException(
                "EmailCodes:KeptForCodes must be 0 or more and less than EmailCodes:DailyTotal; otherwise the emails with a decision would never go out. Set the EmailCodes__KeptForCodes environment variable (D104).");
        var toFolder = !string.IsNullOrWhiteSpace(email.Folder);
        if (!development && toFolder)
            throw new InvalidOperationException(
                "Email:Folder is for development only: it writes every email, with its code, to a file instead of sending it. Remove the Email__Folder environment variable and set the mail server.");
        if (!string.IsNullOrWhiteSpace(email.TestFolder))
        {
            RequireWritableFolder(email.TestFolder, "Email:TestFolder", "for the emails to invented addresses ending in .test, on a test site only");
            logger.LogWarning("Email:TestFolder is set: emails to addresses ending in .test are written to files, with their codes. Only for a test site (D100).");
        }
        if (toFolder)
            logger.LogInformation("Emails are written to the folder in Email:Folder instead of being sent.");
        else if (email.Missing() is { Count: > 0 } missing)
            logger.LogWarning("Email is not set up, so nobody can register or apply. Missing: {Settings} (D100).", string.Join(", ", missing));
    }
}
