using System.Globalization;
using Scoutzo.Modules.Ingestion.Contracts;

namespace Scoutzo.Modules.Travel.Managers;

/// <summary>Local-time arithmetic for itineraries: opening hours, rounding, formatting. Pure functions.</summary>
internal static class TripClock
{
    private const int MinutesPerWeek = 7 * 24 * 60;

    /// <summary>
    /// Whether a place is open for the whole local slot by its regular hours: true, false, or null when the provider gave
    /// no hours (unknown, never assumed open). Handles spans past midnight and across the end of the week.
    /// </summary>
    public static bool? OpenThroughout(IReadOnlyList<OpeningPeriod>? periods, DateTime start, DateTime end)
    {
        if (periods is not { Count: > 0 })
        {
            return null;
        }

        var s = (int)start.DayOfWeek * 1440 + start.Hour * 60 + start.Minute;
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
                close += MinutesPerWeek;
            }

            if ((open <= s && e <= close) || (open <= s + MinutesPerWeek && e + MinutesPerWeek <= close))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The provider's hours line for a date's weekday (it lists Monday first); null when it has none.</summary>
    public static string? HoursOn(IReadOnlyList<string> weekdayHours, DateTime day) =>
        weekdayHours.Count == 7 ? weekdayHours[((int)day.DayOfWeek + 6) % 7] : null;

    public static DateTime RoundUp(DateTime value, int minutes)
    {
        var ticks = TimeSpan.FromMinutes(minutes).Ticks;
        return new DateTime((value.Ticks + ticks - 1) / ticks * ticks, value.Kind);
    }

    public static DateTime Later(DateTime a, DateTime b) => a > b ? a : b;

    /// <summary>"7:05 pm".</summary>
    public static string Clock(DateTime t) => t.ToString("h:mm tt", CultureInfo.InvariantCulture).ToLowerInvariant();

    public static string Duration(int minutes) =>
        minutes < 60 ? $"{minutes} min" : minutes % 60 == 0 ? $"{minutes / 60} h" : $"{minutes / 60} h {minutes % 60} min";

    private static int Minutes(string hhmm) =>
        int.Parse(hhmm.AsSpan(0, 2), CultureInfo.InvariantCulture) * 60 + int.Parse(hhmm.AsSpan(3, 2), CultureInfo.InvariantCulture);
}
