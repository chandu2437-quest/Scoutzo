namespace Scoutzo.Modules.Plans.Managers;

/// <summary>Local wall-clock times ↔ instants for a plan's IANA time zone, including daylight-saving edge cases.</summary>
internal static class PlanTime
{
    public static TimeZoneInfo? FindZone(string? id) =>
        !string.IsNullOrWhiteSpace(id) && id.Length <= 64 && TimeZoneInfo.TryFindSystemTimeZoneById(id.Trim(), out var zone) ? zone : null;

    /// <summary>
    /// The instant for a local time. Fails for a time sent with an offset (plans take local times) and for a time that
    /// doesn't exist because clocks jump forward. An ambiguous time (clocks fall back) keeps <paramref name="keep"/> when that
    /// is one of its two instants (a choice made when scheduling survives later saves), otherwise it resolves to standard time
    /// (the later one) and validation asks the person to choose.
    /// </summary>
    public static (DateTimeOffset? Utc, string? Error) ToUtc(DateTime local, TimeZoneInfo zone, DateTimeOffset? keep = null)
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

        if (keep is { } kept && Occurrences(trimmed, zone) is { } both && (kept == both.Earlier || kept == both.Later))
        {
            return (kept, null);
        }

        return (new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(trimmed, zone), TimeSpan.Zero), null);
    }

    /// <summary>
    /// The two instants of a local time that happens twice (clocks go back), with their UTC offsets; null for any other time.
    /// </summary>
    public static (DateTimeOffset Earlier, DateTimeOffset Later, TimeSpan EarlierOffset, TimeSpan LaterOffset)? Occurrences(DateTime local, TimeZoneInfo zone)
    {
        var trimmed = Trim(local);
        if (!zone.IsAmbiguousTime(trimmed))
        {
            return null;
        }

        var offsets = zone.GetAmbiguousTimeOffsets(trimmed);
        var first = offsets.Max();
        var second = offsets.Min();
        var wall = new DateTimeOffset(trimmed, TimeSpan.Zero);
        return (wall - first, wall - second, first, second);
    }

    public static DateTime Trim(DateTime local) =>
        new(local.Year, local.Month, local.Day, local.Hour, local.Minute, 0, DateTimeKind.Unspecified);

    /// <summary>Today's date in a time zone.</summary>
    public static DateOnly Today(TimeZoneInfo zone, DateTimeOffset now) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, zone).DateTime);
}
