using Scoutzo.Modules.Experiences.Contracts;
using Scoutzo.Modules.Discovery.BusinessObjects;

namespace Scoutzo.Modules.Discovery.Managers;

/// <summary>
/// Deterministic, explainable ranking (plan v3 §5). First the viewer's must-haves filter candidates, using only data
/// we have; then each remaining idea earns points per signal. A signal the viewer didn't set, or that the idea has
/// no data for, earns nothing and gives no reason: missing information never counts as a match.
/// </summary>
internal static class Scoring
{
    // Weights add up to 100. Tune with real engagement data, and keep them explicit.
    public const int InterestsWeight = 35;
    public const int OccasionWeight = 20; // half for carrying the occasion, half for suiting the local time of day
    public const int BudgetWeight = 15;
    public const int TimeWeight = 15;
    public const int GoodForWeight = 10;
    public const int SavedWeight = 5;

    /// <summary>What the scorer knows about the viewer beyond the request.</summary>
    /// <param name="SavedIds">Experiences the viewer saved.</param>
    /// <param name="SavedCategories">Categories of those experiences (consented: they saved them).</param>
    public sealed record Viewer(IReadOnlySet<Guid> SavedIds, IReadOnlySet<string> SavedCategories)
    {
        public static readonly Viewer Anonymous = new(new HashSet<Guid>(), new HashSet<string>());
    }

    /// <returns>Null when the idea fails a must-have, otherwise its score and reasons.</returns>
    public static Recommendation? Score(ExperienceSummary e, ResolvedCriteria c, Viewer viewer, IReadOnlyDictionary<string, string> names)
    {
        // Must-haves: only excluded on data we actually have.
        if (c.Setting is { } setting && e.Setting != ExperienceSetting.Either && e.Setting != setting)
        {
            return null;
        }

        if (c.GoodFor is { } goodFor && !e.GoodFor.Contains(goodFor))
        {
            return null;
        }

        if (c.MaxCost is { } maxCost && e.CostLevel is { } cost && cost > maxCost)
        {
            return null;
        }

        if (c.MaxMinutes is { } maxMinutes && e.DurationMinutes is { } minutes && minutes > maxMinutes)
        {
            return null;
        }

        var reasons = new List<string>();
        double points = 0;

        // Interests (35): how many of the viewer's picks this idea covers.
        if (c.Interests.Count > 0)
        {
            var matched = c.Interests.Where(e.Categories.Contains).ToList();
            if (matched.Count > 0)
            {
                points += InterestsWeight * (0.6 + (0.4 * matched.Count / c.Interests.Count));
                reasons.Add($"Matches your interests: {string.Join(", ", matched.Select(m => Name(names, m)))}");
            }
        }

        // Occasion (20): tagged for it, and suits the local time of day.
        if (c.Occasion == OccasionCodes.SurpriseMe || e.Occasions.Contains(c.Occasion))
        {
            points += OccasionWeight / 2.0;
        }

        var (timeOfDayFit, timeOfDayReason) = TimeOfDayFit(e.Setting, c.LocalTime);
        points += OccasionWeight / 2.0 * timeOfDayFit;

        // Budget (15): within the viewer's cost level (an editorial estimate, and labelled so).
        if (c.MaxCost is not null && e.CostLevel is { } level)
        {
            points += BudgetWeight;
            reasons.Add(level == CostLevel.Free ? "Free" : $"Within your budget ({CostName(level)}, estimate)");
        }

        // Time (15): fits the time the viewer has.
        if (c.MaxMinutes is { } available && e.DurationMinutes is { } duration)
        {
            points += TimeWeight;
            reasons.Add($"About {Duration(duration)}, fits your {Duration(available)}");
        }

        // Who (10): suits the company the viewer picked.
        if (c.GoodFor is { } who)
        {
            points += GoodForWeight;
            reasons.Add(who == "solo" ? "Good on your own" : $"Good for {Name(names, who).ToLowerInvariant()}");
        }

        // Saved (5): like what the viewer already saved.
        var isSaved = viewer.SavedIds.Contains(e.Id);
        if (isSaved)
        {
            reasons.Add("In your saved ideas");
        }
        else if (viewer.SavedCategories.Count > 0 && e.Categories.Count > 0)
        {
            var overlap = (double)e.Categories.Count(viewer.SavedCategories.Contains) / e.Categories.Count;
            points += SavedWeight * overlap;
            if (overlap >= 0.5)
            {
                reasons.Add("Similar to ideas you've saved");
            }
        }

        // Last, so reasons about what the viewer chose come first.
        if (timeOfDayReason is not null)
        {
            reasons.Add(timeOfDayReason);
        }

        return new Recommendation(e, (int)Math.Round(points), reasons, isSaved);
    }

    /// <summary>Late evening favours staying in; daytime favours going out. Evenings suit everything.</summary>
    internal static (double Fit, string? Reason) TimeOfDayFit(ExperienceSetting setting, DateTimeOffset localTime)
    {
        var hour = localTime.Hour;
        if (hour >= 21 || hour < 6)
        {
            return setting == ExperienceSetting.Out ? (0.3, null) : (1, "Easy to do at home at this hour");
        }

        if (hour < 17)
        {
            return setting == ExperienceSetting.AtHome ? (0.6, null) : (1, null);
        }

        return (1, null);
    }

    internal static string Duration(int minutes) =>
        minutes < 90 ? $"{minutes} min" : $"{(minutes % 60 == 0 ? (minutes / 60).ToString() : (minutes / 60.0).ToString("0.#"))} h";

    private static string CostName(CostLevel level) => level switch
    {
        CostLevel.Free => "free",
        CostLevel.Low => "low cost",
        CostLevel.Medium => "mid-range",
        _ => "splurge",
    };

    private static string Name(IReadOnlyDictionary<string, string> names, string code) => names.GetValueOrDefault(code, code);
}
