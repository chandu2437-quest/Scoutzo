using System.Globalization;
using Scoutzo.Modules.Ingestion.Contracts;

namespace Scoutzo.Modules.Discovery.Managers;

/// <summary>Local-time arithmetic for composing plans: opening hours, rounding and formatting. Pure functions.</summary>
internal static class PlanClock
{
    private const int MinutesPerWeek = 7 * 24 * 60;

    /// <summary>
    /// Whether a place is open for the whole local slot, from its regular hours: true, false, or null when the provider gave
    /// no hours (unknown, never assumed open). Handles spans past midnight and across the end of the week.
    /// </summary>
    public static bool? OpenThroughout(IReadOnlyList<OpeningPeriod>? periods, DateTime start, DateTime end)
    {
        if (periods is not { Count: > 0 })
        {
            return null;
        }

        var s = MinuteOfWeek(start);
        var e = s + (int)Math.Round((end - start).TotalMinutes);
        foreach (var p in periods)
        {
            if (p.CloseDay is null || p.CloseTime is null)
            {
                return true; // open around the clock
            }

            var open = p.OpenDay * 1440 + Minutes(p.OpenTime);
            var close = p.CloseDay.Value * 1440 + Minutes(p.CloseTime);
            if (close <= open)
            {
                close += MinutesPerWeek; // e.g. Saturday 18:00 – Sunday 02:00 across the week's end
            }

            // The slot itself may cross the week's end; try it a week later too.
            if ((open <= s && e <= close) || (open <= s + MinutesPerWeek && e + MinutesPerWeek <= close))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Google lists hours Monday first ("Monday: 9:00 AM – 5:00 PM"); the line for a date's weekday.</summary>
    public static string? HoursOn(IReadOnlyList<string> weekdayHours, DateTime day) =>
        weekdayHours.Count == 7 ? weekdayHours[((int)day.DayOfWeek + 6) % 7] : null;

    public static DateTime RoundUp(DateTime value, int minutes)
    {
        var ticks = TimeSpan.FromMinutes(minutes).Ticks;
        return new DateTime((value.Ticks + ticks - 1) / ticks * ticks, value.Kind);
    }

    public static string Local(DateTime value) => value.ToString("yyyy-MM-dd'T'HH:mm", CultureInfo.InvariantCulture);

    public static TimeOnly? ParseTime(string? value) =>
        TimeOnly.TryParseExact(value, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var t) ? t : null;

    public static DateOnly? ParseDate(string? value) =>
        DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : null;

    /// <summary>The UTC instant of a local time; null when the time doesn't exist (a DST gap).</summary>
    public static DateTimeOffset? ToUtc(DateTime local, TimeZoneInfo zone)
    {
        var unspecified = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);
        if (zone.IsInvalidTime(unspecified))
        {
            return null;
        }

        // An ambiguous time (DST fall-back) takes the earlier instant: the plan stays on the safe side.
        var offset = zone.IsAmbiguousTime(unspecified) ? zone.GetAmbiguousTimeOffsets(unspecified).Max() : zone.GetUtcOffset(unspecified);
        return new DateTimeOffset(unspecified, offset).ToUniversalTime();
    }

    private static int MinuteOfWeek(DateTime t) => (int)t.DayOfWeek * 1440 + t.Hour * 60 + t.Minute;

    private static int Minutes(string hhmm) => int.Parse(hhmm[..2], CultureInfo.InvariantCulture) * 60 + int.Parse(hhmm[3..5], CultureInfo.InvariantCulture);
}
