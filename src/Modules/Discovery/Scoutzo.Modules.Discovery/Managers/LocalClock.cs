namespace Scoutzo.Modules.Discovery.Managers;

/// <summary>The viewer's local time: from the browser's IANA zone when sent, otherwise a labelled per-country guess.</summary>
internal static class LocalClock
{
    /// <summary>Used when the browser didn't send a time zone. A guess, and responses say so.</summary>
    private static readonly Dictionary<string, string> DefaultTimeZones = new(StringComparer.OrdinalIgnoreCase)
    {
        ["IN"] = "Asia/Kolkata",
        ["US"] = "America/New_York",
    };

    public static TimeZoneInfo? FindTimeZone(string id) =>
        id.Length <= 64 && TimeZoneInfo.TryFindSystemTimeZoneById(id.Trim(), out var zone) ? zone : null;

    /// <summary>The requested zone if valid, else the country's default (<paramref name="fromBrowser"/> false), else UTC.</summary>
    public static TimeZoneInfo Resolve(string? requested, string country, out bool fromBrowser)
    {
        var zone = requested is null ? null : FindTimeZone(requested);
        fromBrowser = zone is not null;
        return zone ?? FindTimeZone(DefaultTimeZones.GetValueOrDefault(country, "UTC")) ?? TimeZoneInfo.Utc;
    }
}
