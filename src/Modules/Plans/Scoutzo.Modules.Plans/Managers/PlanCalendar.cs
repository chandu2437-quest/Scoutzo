using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Scoutzo.Modules.Plans.BusinessObjects;
using Scoutzo.Modules.Plans.Contracts;

namespace Scoutzo.Modules.Plans.Managers;

/// <summary>
/// A plan as an iCalendar file (RFC 5545) for any calendar app: one event per timed step at its UTC instants, ending at its
/// end time or after its estimated duration (otherwise no end: the length isn't made up). A dated plan without timed steps
/// becomes one event for the plan (its start/end time, else all day). Re-importing updates the same events (stable UIDs).
/// Shared links export without notes, and with event ids that don't reveal the plan's internal ids.
/// </summary>
internal static class PlanCalendar
{
    /// <summary>The .ics text, or null when the plan has no date (nothing to put in a calendar).</summary>
    public static string? Build(PlanRecord plan, bool shared, DateTimeOffset now)
    {
        var includeNotes = !shared;
        string Uid(Guid id) => shared
            ? $"{Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes($"scoutzo-shared-event:{id}")))[..32]}@scoutzo.app"
            : $"{id}@scoutzo.app";

        if (plan.StartDate is not { } firstDay)
        {
            return null;
        }

        var ordered = plan.OrderedItems.ToList();
        var status = plan.Status switch
        {
            PlanStatus.Scheduled or PlanStatus.Completed => "CONFIRMED",
            PlanStatus.Cancelled => "CANCELLED",
            _ => "TENTATIVE",
        };
        var lines = new List<string>
        {
            "BEGIN:VCALENDAR",
            "VERSION:2.0",
            "PRODID:-//Scoutzo//Plans//EN",
            "CALSCALE:GREGORIAN",
            "METHOD:PUBLISH",
            $"X-WR-CALNAME:{Escape(plan.Title)}",
        };

        var timed = ordered.Where(i => i.StartsAtUtc is not null).ToList();
        foreach (var item in timed)
        {
            var end = item.EndsAtUtc ?? (item.DurationMinutes is { } d ? item.StartsAtUtc!.Value.AddMinutes(d) : null);
            var description = new List<string> { $"Part of “{plan.Title}” (step {ordered.IndexOf(item) + 1} of {ordered.Count})" };
            if (end is null)
            {
                description.Add("Length not set.");
            }

            if (includeNotes && item.Notes is { } notes)
            {
                description.Add(notes);
            }

            lines.Add("BEGIN:VEVENT");
            lines.Add($"UID:{Uid(item.Id)}");
            lines.Add($"DTSTAMP:{Utc(now)}");
            lines.Add($"LAST-MODIFIED:{Utc(plan.UpdatedAt)}");
            lines.Add($"DTSTART:{Utc(item.StartsAtUtc!.Value)}");
            if (end is { } until)
            {
                lines.Add($"DTEND:{Utc(until)}");
            }

            lines.Add($"SUMMARY:{Escape(item.Title)}");
            if (item.PlaceName is { } place)
            {
                lines.Add($"LOCATION:{Escape(place)}");
            }

            if (PlansManager.PlaceUrl(item.PlaceId, item.PlaceName) is { } url)
            {
                lines.Add($"URL:{url}");
            }

            lines.Add($"DESCRIPTION:{Escape(string.Join("\n", description))}");
            lines.Add($"STATUS:{status}");
            lines.Add("END:VEVENT");
        }

        if (timed.Count == 0)
        {
            var lastDay = plan.EndDate ?? firstDay;
            var zone = PlanTime.FindZone(plan.TimeZoneId) ?? TimeZoneInfo.Utc;
            var steps = ordered.Count == 0 ? null : string.Join(" → ", ordered.Select(i => i.Title));
            lines.Add("BEGIN:VEVENT");
            lines.Add($"UID:{Uid(plan.Id)}");
            lines.Add($"DTSTAMP:{Utc(now)}");
            lines.Add($"LAST-MODIFIED:{Utc(plan.UpdatedAt)}");
            if (plan.StartTime is { } from && PlanTime.ToUtc(firstDay.ToDateTime(from), zone).Utc is { } start)
            {
                lines.Add($"DTSTART:{Utc(start)}");
                if (plan.EndTime is { } to && PlanTime.ToUtc(lastDay.ToDateTime(to), zone).Utc is { } end && end > start)
                {
                    lines.Add($"DTEND:{Utc(end)}");
                }
            }
            else
            {
                lines.Add($"DTSTART;VALUE=DATE:{firstDay:yyyyMMdd}");
                lines.Add($"DTEND;VALUE=DATE:{lastDay.AddDays(1):yyyyMMdd}");
            }

            lines.Add($"SUMMARY:{Escape(plan.Title)}");
            if (plan.Area is { } area)
            {
                lines.Add($"LOCATION:{Escape(area)}");
            }

            var about = new[] { steps, includeNotes ? plan.Notes : null }.Where(x => x is not null);
            if (about.Any())
            {
                lines.Add($"DESCRIPTION:{Escape(string.Join("\n", about))}");
            }

            lines.Add($"STATUS:{status}");
            lines.Add("END:VEVENT");
        }

        lines.Add("END:VCALENDAR");
        var ics = new StringBuilder();
        foreach (var line in lines)
        {
            Fold(ics, line);
        }

        return ics.ToString();
    }

    /// <summary>A file name from the title: "date-night.ics".</summary>
    public static string FileName(string title)
    {
        var slug = new string([.. title.ToLowerInvariant().Select(c => char.IsAsciiLetterOrDigit(c) ? c : '-')]);
        slug = string.Join('-', slug.Split('-', StringSplitOptions.RemoveEmptyEntries));
        return $"{(slug.Length == 0 ? "plan" : slug[..Math.Min(slug.Length, 60)])}.ics";
    }

    private static string Utc(DateTimeOffset at) => at.UtcDateTime.ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture);

    private static string Escape(string text) =>
        text.Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace(";", "\\;", StringComparison.Ordinal)
            .Replace(",", "\\,", StringComparison.Ordinal)
            .Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace("\n", "\\n", StringComparison.Ordinal);

    /// <summary>Lines longer than 75 octets continue on the next line after a space, never splitting a character.</summary>
    private static void Fold(StringBuilder ics, string line)
    {
        var octets = 0;
        var first = true;
        var e = StringInfo.GetTextElementEnumerator(line);
        while (e.MoveNext())
        {
            var element = e.GetTextElement();
            var size = Encoding.UTF8.GetByteCount(element);
            if (octets + size > (first ? 75 : 74))
            {
                ics.Append("\r\n ");
                octets = 0;
                first = false;
            }

            ics.Append(element);
            octets += size;
        }

        ics.Append("\r\n");
    }
}
