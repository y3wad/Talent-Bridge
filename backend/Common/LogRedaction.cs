using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace backend.Common;

/// <summary>
/// Keeps tokens, emails and file paths out of the logs (D73). Every logger the app creates goes through
/// <see cref="RedactingLoggerFactory"/>, so this covers the backend's own messages, the framework's request logs
/// (whose URLs carry the SignalR <c>access_token</c>) and the text of every logged exception.
/// </summary>
public static partial class LogRedaction
{
    public const string Marker = "[redacted]";

    /// <summary>Wraps the app's logger factory so every log entry is redacted before any provider sees it.</summary>
    public static IServiceCollection AddTalentBridgeLogRedaction(this IServiceCollection services)
    {
        services.Replace(ServiceDescriptor.Singleton<ILoggerFactory>(sp => new RedactingLoggerFactory(new LoggerFactory(
            sp.GetServices<ILoggerProvider>(),
            sp.GetRequiredService<Microsoft.Extensions.Options.IOptionsMonitor<LoggerFilterOptions>>(),
            sp.GetService<Microsoft.Extensions.Options.IOptions<LoggerFactoryOptions>>(),
            sp.GetService<IExternalScopeProvider>()))));
        return services;
    }

    /// <summary>
    /// Time allowed to each pattern on one text. Every pattern is source-generated with it, so a crafted value
    /// cannot keep a request busy in its logging.
    /// </summary>
    public const int TimeoutMs = 100;

    /// <summary>
    /// Replaces secrets, emails and file paths in free text with <see cref="Marker"/>. If a pattern runs out of time
    /// the whole text becomes <see cref="Marker"/>: what could not be checked is never logged.
    /// </summary>
    public static string Redact(string? text)
    {
        if (string.IsNullOrEmpty(text))
            return text ?? "";
        try
        {
            return RedactAll(text);
        }
        catch (RegexMatchTimeoutException)
        {
            return Marker;
        }
    }

    private static string RedactAll(string text)
    {
        text = OtpAuthUri().Replace(text, Marker);
        text = SecretValue().Replace(text, m => m.Groups["name"].Value + m.Groups["sep"].Value + Marker);
        text = Bearer().Replace(text, "Bearer " + Marker);
        text = Jwt().Replace(text, Marker);
        text = Email().Replace(text, Marker);
        text = WindowsPath().Replace(text, Marker);
        text = UnixPath().Replace(text, Marker);
        text = ImageKey().Replace(text, Marker);
        text = Base32Secret().Replace(text, Marker);
        text = GroupedKey().Replace(text, Marker);
        text = RecoveryCode().Replace(text, Marker);
        text = LongRandom().Replace(text, Marker);
        return text;
    }

    /// <summary>
    /// The exception as <see cref="Exception.ToString"/> shows it, with every message (inner ones too) redacted.
    /// Type names and stack frames stay: they come from the code, not from the data.
    /// </summary>
    public static string Describe(Exception exception)
    {
        var text = new StringBuilder();
        Append(text, exception);
        return text.ToString();
    }

    private static void Append(StringBuilder text, Exception exception)
    {
        text.Append(exception.GetType().FullName).Append(": ").Append(Redact(exception.Message));
        var inners = exception is AggregateException aggregate ? aggregate.InnerExceptions : (IEnumerable<Exception>)
            (exception.InnerException is null ? [] : [exception.InnerException]);
        foreach (var inner in inners)
        {
            text.Append(Environment.NewLine).Append(" ---> ");
            Append(text, inner);
            text.Append(Environment.NewLine).Append("   --- End of inner exception stack trace ---");
        }
        if (exception.StackTrace is { } stack)
            text.Append(Environment.NewLine).Append(stack);
    }

    // access_token=..., "refreshToken": "...", password=... (query strings, JSON, form bodies, messages).
    [GeneratedRegex("""(?<name>\b(?:access_?token|refresh_?token|id_?token|token|password|new_?password|current_?password|secret|api_?key|code|recovery_?code|two_?factor_?token|otp)\b"?)(?<sep>\s*[=:]\s*"?)[^\s"&,;}]+""", RegexOptions.IgnoreCase, TimeoutMs)]
    private static partial Regex SecretValue();

    [GeneratedRegex(@"\bBearer\s+[A-Za-z0-9\-._~+/]*[A-Za-z0-9\-_~+/]=*", RegexOptions.IgnoreCase, TimeoutMs)] // a full stop after the token stays
    private static partial Regex Bearer();

    [GeneratedRegex(@"\beyJ[A-Za-z0-9_-]+\.[A-Za-z0-9_-]+\.[A-Za-z0-9_-]*", RegexOptions.None, TimeoutMs)]
    private static partial Regex Jwt();

    [GeneratedRegex(@"[A-Za-z0-9._%+\-]+@[A-Za-z0-9.\-]+\.[A-Za-z]{2,}", RegexOptions.None, TimeoutMs)]
    private static partial Regex Email();

    // C:\folder\file, C:/folder/file and \\server\share\file.
    [GeneratedRegex(@"(?:\b[A-Za-z]:[\\/]|\\\\[\w.$-]+\\)[^\s""'<>|*?]*", RegexOptions.None, TimeoutMs)]
    private static partial Regex WindowsPath();

    // Absolute paths under the usual Linux and macOS roots (a container keeps its files under /app or /data).
    // Request paths such as /api/challenges are left alone: they say which endpoint failed.
    [GeneratedRegex(@"(?<![\w.:/])/(?:app|data|home|root|srv|opt|mnt|tmp|var|usr|etc|Users|private)(?:/[^\s""'<>|]*)?", RegexOptions.None, TimeoutMs)]
    private static partial Regex UnixPath();

    // A whole otpauth:// URI (D86): it holds the 2FA secret and the account, URL-encoded.
    [GeneratedRegex(@"otpauth://[^\s""'<>]*", RegexOptions.IgnoreCase, TimeoutMs)]
    private static partial Regex OtpAuthUri();

    // A Base32 2FA secret (D86; 32 characters for 20 bytes): 26 or more of A-Z and 2-7 in a row.
    [GeneratedRegex(@"\b[A-Z2-7]{26,}=*\b", RegexOptions.None, TimeoutMs)]
    private static partial Regex Base32Secret();

    // The same secret as shown for typing in by hand: eight groups of four.
    [GeneratedRegex(@"\b(?:[A-Z2-7]{4} ){7}[A-Z2-7]{4}\b", RegexOptions.None, TimeoutMs)]
    private static partial Regex GroupedKey();

    // Recovery codes (D86): XXXX-XXXX-XXXX-XXXX, or the 16 characters without dashes.
    [GeneratedRegex(@"\b(?:[A-HJ-NP-Z2-9]{4}-){3}[A-HJ-NP-Z2-9]{4}\b|\b[A-HJ-NP-Z2-9]{16}\b", RegexOptions.None, TimeoutMs)]
    private static partial Regex RecoveryCode();

    // Stored ID image keys: 32 hex characters and the image extension (D11).
    [GeneratedRegex(@"\b[0-9a-fA-F]{32}\.(?:jpg|png|webp)\b", RegexOptions.IgnoreCase, TimeoutMs)]
    private static partial Regex ImageKey();

    // Refresh tokens, keys and other long random values: 40 or more base64 characters mixing upper case, lower case
    // and digits. Request paths (lower case) and GUIDs (hex) stay: they say what failed and are not secrets.
    [GeneratedRegex(@"(?<![A-Za-z0-9+/_-])(?=[A-Za-z0-9+/_-]*[A-Z])(?=[A-Za-z0-9+/_-]*[a-z])(?=[A-Za-z0-9+/_-]*[0-9])[A-Za-z0-9+/_-]{40,}={0,2}", RegexOptions.None, TimeoutMs)]
    private static partial Regex LongRandom();
}

/// <summary>Hands out loggers that redact every entry before the real providers see it (D73).</summary>
public sealed class RedactingLoggerFactory(ILoggerFactory inner) : ILoggerFactory
{
    public ILogger CreateLogger(string categoryName) => new RedactingLogger(inner.CreateLogger(categoryName));
    public void AddProvider(ILoggerProvider provider) => inner.AddProvider(provider);
    public void Dispose() => inner.Dispose();

    private sealed class RedactingLogger(ILogger inner) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => inner.BeginScope(state);
        public bool IsEnabled(LogLevel logLevel) => inner.IsEnabled(logLevel);

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (!inner.IsEnabled(logLevel))
                return;
            var message = LogRedaction.Redact(formatter(state, null));
            var values = state is IEnumerable<KeyValuePair<string, object?>> pairs
                ? pairs.Select(p => new KeyValuePair<string, object?>(p.Key,
                    p.Key == "{OriginalFormat}" || IsPlain(p.Value) ? p.Value : LogRedaction.Redact(p.Value!.ToString()))).ToList()
                : [];
            var redacted = exception is null ? null : new RedactedException(exception);
            inner.Log(logLevel, eventId, new RedactedState(message, values), redacted, static (s, _) => s.Message);
        }
    }

    // Numbers, dates, ids and the like cannot hold text; anything else (strings, and structs such as the request's
    // QueryString) is redacted as text.
    private static bool IsPlain(object? value) =>
        value is null or bool or byte or short or int or long or float or double or decimal or Guid or DateTime or DateTimeOffset or TimeSpan or Enum;

    /// <summary>The entry's structured values, redacted, for providers that write them out one by one.</summary>
    private sealed class RedactedState(string message, List<KeyValuePair<string, object?>> values) : IReadOnlyList<KeyValuePair<string, object?>>
    {
        public string Message { get; } = message;
        public KeyValuePair<string, object?> this[int index] => values[index];
        public int Count => values.Count;
        public IEnumerator<KeyValuePair<string, object?>> GetEnumerator() => values.GetEnumerator();
        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
        public override string ToString() => Message;
    }
}

/// <summary>Stands in for a logged exception: same type name and stack frames, messages redacted (D73).</summary>
public sealed class RedactedException(Exception original) : Exception(LogRedaction.Redact(original.Message))
{
    private readonly string _text = LogRedaction.Describe(original);

    /// <summary>The full name of the original exception's type.</summary>
    public string OriginalType { get; } = original.GetType().FullName ?? original.GetType().Name;

    public override string? StackTrace => original.StackTrace;
    public override string ToString() => _text;
}
