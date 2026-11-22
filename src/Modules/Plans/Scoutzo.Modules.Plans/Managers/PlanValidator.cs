using System.Globalization;
using Scoutzo.Modules.Plans.BusinessObjects;
using Scoutzo.Modules.Plans.Contracts;

namespace Scoutzo.Modules.Plans.Managers;

/// <summary>
/// Deterministic checks before scheduling (spec v4 §8). Errors block it (no date, no steps, a finished plan); warnings are
/// uncertainty the person must acknowledge (unknown costs or travel, steps still to choose or without a time, overlaps,
/// over budget, a date that has passed); a step time that happens twice (clocks go back) needs a choice. Nothing here
/// changes the plan, and nothing is guessed: unknown costs and travel are reported, never counted as zero.
/// </summary>
internal static class PlanValidator
{
    private static readonly HashSet<string> ChoosableKinds = ["restaurant", "activity", "movie"];

    public static PlanValidation Validate(PlanRecord plan, DateTimeOffset now)
    {
        var ordered = plan.OrderedItems.ToList();
        var zone = PlanTime.FindZone(plan.TimeZoneId) ?? TimeZoneInfo.Utc;
        var errors = new List<PlanIssue>();
        var warnings = new List<PlanIssue>();

        if (plan.Status is PlanStatus.Cancelled or PlanStatus.Completed)
        {
            errors.Add(new PlanIssue("finished", "finished", "This plan is over or cancelled. Plan it again as a draft first.", "status"));
        }

        if (plan.StartDate is null)
        {
            errors.Add(new PlanIssue("noDate", "noDate", "Pick a date before scheduling the plan.", "startDate"));
        }

        if (ordered.Count == 0)
        {
            errors.Add(new PlanIssue("noItems", "noItems", "Add at least one step before scheduling the plan.", "items"));
        }

        if ((plan.EndDate ?? plan.StartDate) is { } last && last < PlanTime.Today(zone, now))
        {
            warnings.Add(new PlanIssue("past", "past", "This plan's date has already passed.", "startDate"));
        }

        var unchosen = ordered.Where(i => i.ItemType == PlanItemType.Custom && i.PlaceName is null && ChoosableKinds.Contains(i.StepKind ?? "")).ToList();
        if (unchosen.Count > 0)
        {
            warnings.Add(new PlanIssue("unchosen", "unchosen", $"Still to choose: {Names(unchosen)}."));
        }

        var untimed = ordered.Count(i => i.StartsAtLocal is null);
        if (untimed > 0 && ordered.Count > 0)
        {
            warnings.Add(new PlanIssue("untimed", "untimed", untimed == 1 ? "1 step has no time yet." : $"{untimed} steps have no time yet."));
        }

        var costs = ordered.Select(i => i.GroupCost(plan.PartySize)).ToList();
        var known = costs.OfType<decimal>().ToList();
        var unknownCosts = costs.Count(c => c is null);
        if (unknownCosts > 0)
        {
            warnings.Add(new PlanIssue("unknownCost", "unknownCost", unknownCosts == 1
                ? "1 step has no cost estimate, so the total covers only what's known."
                : $"{unknownCosts} steps have no cost estimate, so the total covers only what's known."));
        }

        decimal? knownTotal = known.Count > 0 ? known.Sum() : null;
        if (plan.BudgetAmount is { } budget && knownTotal > budget)
        {
            warnings.Add(new PlanIssue("overBudget", "overBudget",
                $"Known costs ({Money(knownTotal.Value, plan.Currency)}) are already over the budget ({Money(budget, plan.Currency)})."));
        }

        if (ordered.Count(i => i.PlaceName is not null) >= 2)
        {
            warnings.Add(new PlanIssue("travel", "travel", "Travel time between stops isn't calculated: leave time to get from one to the next."));
        }

        warnings.AddRange(Overlaps(ordered));

        return new PlanValidation(errors.Count == 0, errors, warnings, Ambiguous(ordered, zone), knownTotal, unknownCosts);
    }

    /// <summary>Consecutive timed steps where the next starts before this one ends (its end time, else start + duration).</summary>
    private static IEnumerable<PlanIssue> Overlaps(IReadOnlyList<PlanItemRecord> ordered)
    {
        var timed = ordered.Where(i => i.StartsAtUtc is not null && i.StartsAtLocal is not null).ToList();
        for (var n = 0; n + 1 < timed.Count; n++)
        {
            var (step, next) = (timed[n], timed[n + 1]);
            var endsUtc = step.EndsAtUtc ?? (step.DurationMinutes is { } d ? step.StartsAtUtc!.Value.AddMinutes(d) : null);
            if (endsUtc is not { } end || end <= next.StartsAtUtc!.Value)
            {
                continue;
            }

            var minutes = (int)Math.Ceiling((end - next.StartsAtUtc!.Value).TotalMinutes);
            var endsLocal = step.EndsAtLocal ?? step.StartsAtLocal!.Value.AddMinutes(step.DurationMinutes ?? 0);
            yield return new PlanIssue("overlap", $"overlap:{next.Id}",
                $"“{next.Title}” starts {Duration(minutes)} before “{step.Title}” ends. Start it at {Clock(endsLocal)}, or shorten “{step.Title}”.",
                ItemId: next.Id);
        }
    }

    private static List<AmbiguousPlanTime> Ambiguous(IReadOnlyList<PlanItemRecord> ordered, TimeZoneInfo zone)
    {
        var found = new List<AmbiguousPlanTime>();
        foreach (var item in ordered)
        {
            Add(item, "startsAt", item.StartsAtLocal, item.StartsAtUtc);
            Add(item, "endsAt", item.EndsAtLocal, item.EndsAtUtc);
        }

        return found;

        void Add(PlanItemRecord item, string field, DateTime? local, DateTimeOffset? utc)
        {
            if (local is { } at && PlanTime.Occurrences(at, zone) is { } both)
            {
                found.Add(new AmbiguousPlanTime(item.Id, field, item.Title, at, (int)both.EarlierOffset.TotalMinutes, (int)both.LaterOffset.TotalMinutes,
                    utc == both.Earlier ? TimeChoices.Earlier : TimeChoices.Later));
            }
        }
    }

    private static string Names(IReadOnlyList<PlanItemRecord> items) =>
        string.Join(", ", items.Take(4).Select(i => i.Title)) + (items.Count > 4 ? $" and {items.Count - 4} more" : "");

    private static string Duration(int minutes) =>
        string.Join(" ", new[] { minutes / 60 > 0 ? $"{minutes / 60} h" : null, minutes % 60 > 0 ? $"{minutes % 60} min" : null }.Where(x => x is not null));

    private static string Clock(DateTime local) =>
        $"{(local.Hour % 12 == 0 ? 12 : local.Hour % 12)}{(local.Minute > 0 ? $":{local.Minute:00}" : "")} {(local.Hour < 12 ? "am" : "pm")}";

    private static string Money(decimal amount, string? currency) =>
        $"{amount.ToString("#,0.##", CultureInfo.InvariantCulture)}{(currency is null ? "" : $" {currency}")}";
}
