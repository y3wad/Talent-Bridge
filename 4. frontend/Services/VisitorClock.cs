namespace TalentBridge.Services;

/// <summary>
/// The visitor's own time (D100). The API's times are UTC and this server may run anywhere, so pages show every date,
/// and read every typed one, in the browser's time zone (Components/Shared/SessionGate.razor, js/app.js).
/// </summary>
public sealed class VisitorClock(TimeProvider time)
{
    /// <summary>Used when the browser gives no time zone, or one this server doesn't know.</summary>
    public const string DefaultZone = "Asia/Amman";

    private TimeZoneInfo zone = Find(DefaultZone) ?? TimeZoneInfo.Utc;

    public DateTime UtcNow => time.GetUtcNow().UtcDateTime;
    public DateTime Now => ToLocal(UtcNow);

    /// <summary>The name of the zone in the browser, such as "Asia/Amman".</summary>
    public void SetZone(string? name)
    {
        if (Find(name) is { } known)
            zone = known;
    }

    public DateTime ToLocal(DateTime utc) => TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), zone);

    /// <summary>A date and time that the visitor typed. A time that the clock change skips is taken an hour later.</summary>
    public DateTime ToUtc(DateTime local)
    {
        local = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);
        return TimeZoneInfo.ConvertTimeToUtc(zone.IsInvalidTime(local) ? local.AddHours(1) : local, zone);
    }

    private static TimeZoneInfo? Find(string? name) =>
        !string.IsNullOrWhiteSpace(name) && TimeZoneInfo.TryFindSystemTimeZoneById(name, out var found) ? found : null;
}
