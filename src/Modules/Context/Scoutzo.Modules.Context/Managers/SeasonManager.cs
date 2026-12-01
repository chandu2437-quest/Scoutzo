using System.Globalization;
using Scoutzo.Modules.Context.BusinessObjects;
using Scoutzo.Modules.Context.Contracts;
using Scoutzo.Modules.Context.ExternalServices.NagerDate;
using Microsoft.Extensions.Options;

namespace Scoutzo.Modules.Context.Managers;

/// <summary>
/// Holidays, long weekends and the seasonal campaign for a viewer (spec V3 §2). Sources: Nager.Date (US, cached a day),
/// India's fixed-date national holidays, and verified holidays from configuration (<c>Context:Holidays</c>, each with its
/// published source). "Today" is the viewer's local date, so a campaign starts and ends at local midnight.
/// </summary>
internal sealed class SeasonManager(IHolidayFeed feed, IOptions<ContextOptions> options, TimeProvider time) : ISeasonalContext
{
    /// <summary>How far back a holiday can be and still be inside its long weekend (Thanksgiving Thu → Sun).</summary>
    private const int LookBackDays = 4;

    private static readonly Dictionary<string, string> DefaultZones = new(StringComparer.OrdinalIgnoreCase)
    {
        ["US"] = "America/New_York",
        ["IN"] = "Asia/Kolkata",
    };

    /// <summary>India's holidays on fixed dates every year (national holidays and Christmas, a gazetted central holiday).</summary>
    private static readonly (int Month, int Day, string Name, string Source)[] IndiaFixed =
    [
        (1, 26, "Republic Day", "National holiday (fixed date)"),
        (8, 15, "Independence Day", "National holiday (fixed date)"),
        (10, 2, "Gandhi Jayanti", "National holiday (fixed date)"),
        (12, 25, "Christmas", "Central government gazetted holiday (fixed date)"),
    ];

    public async Task<SeasonContext> GetSeasonAsync(SeasonQuery query, CancellationToken cancellationToken)
    {
        var o = options.Value;
        var country = query.Country.ToUpperInvariant();
        var zone = Zone(query.TimeZone, country);
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(time.GetUtcNow(), zone).DateTime);
        var notes = new List<string>();

        var holidays = new List<HolidayInfo>();
        foreach (var year in new[] { today.Year, today.AddDays(o.HorizonDays).Year }.Distinct())
        {
            holidays.AddRange(await HolidaysAsync(country, year, notes, cancellationToken));
        }

        var applicable = holidays
            .Where(h => h.Regions.Count == 0 || (query.Region is { } r && h.Regions.Contains(r, StringComparer.OrdinalIgnoreCase)))
            .DistinctBy(h => (h.Date, h.Name))
            .OrderBy(h => h.Date)
            .ToList();
        var weekend = o.Weekends.TryGetValue(country, out var days) && days.Length > 0
            ? days.ToHashSet()
            : [DayOfWeek.Saturday, DayOfWeek.Sunday];
        var off = applicable.Select(h => h.Date).ToHashSet();
        bool IsOff(DateOnly d) => weekend.Contains(d.DayOfWeek) || off.Contains(d);

        var horizon = today.AddDays(o.HorizonDays);
        var upcoming = applicable.Where(h => h.Date >= today && h.Date <= horizon).ToList();
        var weekends = applicable
            .Where(h => h.Date >= today.AddDays(-LookBackDays) && h.Date <= horizon)
            .Select(h => (Holiday: h, Long: LongWeekend(h.Date, IsOff)))
            .ToList();

        var campaign = weekends
            .Select(w =>
            {
                var starts = w.Holiday.Date.AddDays(-o.CampaignDaysBefore);
                var ends = w.Long?.To ?? w.Holiday.Date;
                return (w.Holiday, w.Long, Starts: starts, Ends: ends);
            })
            .Where(c => c.Starts <= today && today <= c.Ends)
            .OrderBy(c => c.Holiday.Date)
            .Select(c => Campaign(c.Holiday, c.Long, c.Starts, c.Ends, today))
            .FirstOrDefault();

        return new SeasonContext(today, zone.Id, campaign, upcoming,
            [.. weekends.Where(w => w.Long is { } l && l.To >= today).Select(w => w.Long!).DistinctBy(l => (l.From, l.To))], notes);
    }

    private async Task<IReadOnlyList<HolidayInfo>> HolidaysAsync(string country, int year, List<string> notes, CancellationToken ct)
    {
        var list = new List<HolidayInfo>();
        var fromFeed = await feed.GetAsync(country, year, ct);
        if (fromFeed is not null)
        {
            list.AddRange(fromFeed);
        }
        else if (country == "US")
        {
            AddNote(notes, "Holidays couldn't be loaded right now.");
        }

        if (country == "IN")
        {
            list.AddRange(IndiaFixed.Select(f => new HolidayInfo(new DateOnly(year, f.Month, f.Day), f.Name, "IN", [], f.Source)));
            AddNote(notes, "India: fixed-date national holidays only, until a verified regional festival calendar is added.");
        }

        foreach (var c in options.Value.Holidays.Where(h => string.Equals(h.Country, country, StringComparison.OrdinalIgnoreCase)))
        {
            if (DateOnly.TryParseExact(c.Date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) && date.Year == year)
            {
                list.Add(new HolidayInfo(date, c.Name, country, c.Regions, c.Source));
            }
        }

        return list;
    }

    private static void AddNote(List<string> notes, string note)
    {
        if (!notes.Contains(note))
        {
            notes.Add(note);
        }
    }

    /// <summary>
    /// The days off in a row around a holiday: 3+ days with no leave, or 4+ by taking one working day off (a Thursday or
    /// Tuesday holiday). Null when neither.
    /// </summary>
    internal static LongWeekendInfo? LongWeekend(DateOnly holiday, Func<DateOnly, bool> isOff)
    {
        var (from, to) = Expand(holiday, holiday, isOff);
        var days = to.DayNumber - from.DayNumber + 1;
        if (days >= 3)
        {
            return new LongWeekendInfo(from, to, days, 0);
        }

        LongWeekendInfo? best = null;
        foreach (var bridge in new[] { from.AddDays(-1), to.AddDays(1) })
        {
            var (a, b) = Expand(bridge < from ? bridge : from, bridge > to ? bridge : to, isOff);
            var length = b.DayNumber - a.DayNumber + 1;
            if (length >= 4 && (best is null || length > best.Days))
            {
                best = new LongWeekendInfo(a, b, length, 1);
            }
        }

        return best;
    }

    private static (DateOnly From, DateOnly To) Expand(DateOnly from, DateOnly to, Func<DateOnly, bool> isOff)
    {
        while (isOff(from.AddDays(-1)))
        {
            from = from.AddDays(-1);
        }

        while (isOff(to.AddDays(1)))
        {
            to = to.AddDays(1);
        }

        return (from, to);
    }

    private static SeasonalCampaignInfo Campaign(HolidayInfo h, LongWeekendInfo? w, DateOnly starts, DateOnly ends, DateOnly today)
    {
        var key = $"{h.Country}-{h.Date:yyyy-MM-dd}-{Slug(h.Name)}".ToLowerInvariant();
        var when = h.Date == today ? "Today" : h.Date.ToString("dddd d MMM", CultureInfo.InvariantCulture);
        if (w is not null)
        {
            var range = $"{w.From.ToString("ddd d MMM", CultureInfo.InvariantCulture)} – {w.To.ToString("ddd d MMM", CultureInfo.InvariantCulture)}";
            var leave = w.BridgeDays > 0 ? $" if you take {w.BridgeDays} day off" : "";
            return new SeasonalCampaignInfo(key, $"{h.Name} long weekend", $"{range} · {w.Days} days{leave}", h, w, starts, ends,
                ["vacation", "weekend", "date-night"]);
        }

        return new SeasonalCampaignInfo(key, h.Name, when, h, null, starts, ends, h.Date == today ? ["tonight", "date-night"] : ["weekend", "tonight"]);
    }

    private static string Slug(string name) =>
        new([.. name.ToLowerInvariant().Select(c => char.IsAsciiLetterOrDigit(c) ? c : '-')]);

    private static TimeZoneInfo Zone(string? requested, string country)
    {
        foreach (var id in new[] { requested, DefaultZones.GetValueOrDefault(country), "UTC" })
        {
            if (id is not null && TimeZoneInfo.TryFindSystemTimeZoneById(id, out var zone))
            {
                return zone;
            }
        }

        return TimeZoneInfo.Utc;
    }
}
