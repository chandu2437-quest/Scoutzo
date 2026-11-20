namespace BingeRadar.Modules.Plans.Application;

/// <summary>Local wall-clock times ↔ instants for a plan's IANA time zone, including daylight-saving edge cases.</summary>
internal static class PlanTime
{
    public static TimeZoneInfo? FindZone(string? id) =>
        !string.IsNullOrWhiteSpace(id) && id.Length <= 64 && TimeZoneInfo.TryFindSystemTimeZoneById(id.Trim(), out var zone) ? zone : null;

    /// <summary>
    /// The instant for a local time. Fails for a time sent with an offset (plans take local times) and for a time that
    /// doesn't exist because clocks jump forward. An ambiguous time (clocks fall back) resolves to standard time.
    /// </summary>
    public static (DateTimeOffset? Utc, string? Error) ToUtc(DateTime local, TimeZoneInfo zone)
    {
        if (local.Kind != DateTimeKind.Unspecified)
        {
            return (null, "Send the local time without a time zone offset, e.g. 2026-11-21T19:30:00.");
        }

        var trimmed = new DateTime(local.Year, local.Month, local.Day, local.Hour, local.Minute, 0, DateTimeKind.Unspecified);
        if (zone.IsInvalidTime(trimmed))
        {
            return (null, $"{trimmed:HH:mm} doesn't exist on {trimmed:d MMM} in {zone.Id} (the clocks change). Pick another time.");
        }

        return (new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(trimmed, zone), TimeSpan.Zero), null);
    }

    public static DateTime Trim(DateTime local) =>
        new(local.Year, local.Month, local.Day, local.Hour, local.Minute, 0, DateTimeKind.Unspecified);

    /// <summary>Today's date in a time zone.</summary>
    public static DateOnly Today(TimeZoneInfo zone, DateTimeOffset now) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, zone).DateTime);
}
