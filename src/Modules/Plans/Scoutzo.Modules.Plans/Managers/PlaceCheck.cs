using System.Globalization;
using Scoutzo.Modules.Ingestion.Contracts;
using Scoutzo.Modules.Plans.BusinessObjects;

namespace Scoutzo.Modules.Plans.Managers;

/// <summary>
/// "Changed since you planned": a saved step at a place, checked against what the places provider reports now (closed for
/// good, closed for now, or closed at the step's time by its regular hours). Pure: the facts come from the plan view's live
/// lookup or the reminder's, never stored. Holiday hours aren't known, so a pass is not a promise and the wording says
/// "regular hours". Only upcoming timed steps are checked; unknown hours report nothing (never assumed closed).
/// </summary>
internal static class PlaceCheck
{
    private const int MinutesPerWeek = 7 * 24 * 60;

    public static PlanStepCheck? Check(PlanItemRecord item, PlanPlaceFacts? facts, DateTimeOffset now)
    {
        if (facts is null || item.PlaceName is null)
        {
            return null;
        }

        switch (facts.BusinessStatus)
        {
            case PlaceBusinessStatus.ClosedPermanently:
                return new PlanStepCheck(PlanStepCheck.ClosedPermanently, $"Google Maps lists {item.PlaceName} as permanently closed.");
            case PlaceBusinessStatus.ClosedTemporarily:
                return new PlanStepCheck(PlanStepCheck.ClosedTemporarily, $"Google Maps lists {item.PlaceName} as temporarily closed.");
        }

        if (item.StartsAtLocal is not { } start || item.StartsAtUtc is not { } startUtc || startUtc <= now)
        {
            return null;
        }

        var end = item.EndsAtLocal ?? start.AddMinutes(item.DurationMinutes ?? 0);
        if (end <= start)
        {
            end = start.AddMinutes(1); // a step with only a start: open when you arrive
        }

        if (OpenThroughout(facts.Periods, start, end) != false)
        {
            return null;
        }

        var hours = HoursOn(facts.WeekdayHours, start);
        return new PlanStepCheck(PlanStepCheck.ClosedAtTime,
            $"{item.PlaceName} isn't open for {Clock(start)}–{Clock(end)} on {start.ToString("dddd", CultureInfo.InvariantCulture)} by its regular hours"
            + (hours is null ? "." : $" ({hours})."));
    }

    /// <summary>
    /// Whether a place is open for the whole local slot by its regular hours: true, false, or null without hours. The same rule
    /// as Discovery's composer (<c>PlanClock.OpenThroughout</c>), kept here because modules share contracts, not logic.
    /// </summary>
    internal static bool? OpenThroughout(IReadOnlyList<OpeningPeriod>? periods, DateTime start, DateTime end)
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

    /// <summary>The provider's line for the day without its "Friday: " prefix, e.g. "11:00 AM – 9:00 PM".</summary>
    private static string? HoursOn(IReadOnlyList<string>? weekdayHours, DateTime day) =>
        weekdayHours is { Count: 7 } && weekdayHours[((int)day.DayOfWeek + 6) % 7] is { } line
            ? line[(line.IndexOf(':', StringComparison.Ordinal) + 1)..].Trim()
            : null;

    private static string Clock(DateTime local) =>
        $"{(local.Hour % 12 == 0 ? 12 : local.Hour % 12)}{(local.Minute > 0 ? $":{local.Minute:00}" : "")} {(local.Hour < 12 ? "am" : "pm")}";

    private static int Minutes(string hhmm) =>
        int.Parse(hhmm[..2], CultureInfo.InvariantCulture) * 60 + int.Parse(hhmm[3..5], CultureInfo.InvariantCulture);
}
