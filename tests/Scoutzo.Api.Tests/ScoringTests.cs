using Scoutzo.Modules.Discovery.BusinessObjects;
using Scoutzo.Modules.Discovery.Managers;
using Scoutzo.Modules.Experiences.Contracts;

namespace Scoutzo.Api.Tests;

/// <summary>The recommendation rules, without HTTP: must-haves, weights, reasons and "missing data is not a match".</summary>
public class ScoringTests
{
    private static readonly Dictionary<string, string> Names = new()
    {
        ["food"] = "Food & drink", ["snacks"] = "Snacks & street food", ["games"] = "Games", ["couple"] = "Couples", ["solo"] = "Solo",
    };

    private static readonly DateTimeOffset Evening = new(2026, 11, 20, 19, 0, 0, TimeSpan.FromHours(5.5));

    private static ExperienceSummary Idea(
        string title = "Idea", ExperienceSetting setting = ExperienceSetting.Out, int? minutes = 60, CostLevel? cost = CostLevel.Low,
        string[]? categories = null, string[]? goodFor = null, string[]? occasions = null) =>
        new(Guid.NewGuid(), title.ToLowerInvariant(), ExperienceType.Idea, title, "summary", setting, minutes, cost,
            occasions ?? ["tonight"], categories ?? ["food"], goodFor ?? ["couple", "friends"], null, null, null, []);

    private static ResolvedCriteria Criteria(
        ExperienceSetting? setting = null, string? goodFor = null, CostLevel? maxCost = null, int? maxMinutes = null,
        string[]? interests = null, DateTimeOffset? at = null, string occasion = "tonight") =>
        new(occasion, "IN", "Asia/Kolkata", true, at ?? Evening, setting, goodFor, maxCost, maxMinutes, interests ?? []);

    private static Recommendation? Score(ExperienceSummary e, ResolvedCriteria c, Scoring.Viewer? viewer = null) =>
        Scoring.Score(e, c, viewer ?? Scoring.Viewer.Anonymous, Names);

    [Fact]
    public void Weights_add_up_to_100()
    {
        Assert.Equal(100, Scoring.InterestsWeight + Scoring.OccasionWeight + Scoring.BudgetWeight + Scoring.TimeWeight
                          + Scoring.GoodForWeight + Scoring.SavedWeight);
    }

    [Fact]
    public void Must_haves_exclude_only_on_known_data()
    {
        Assert.Null(Score(Idea(setting: ExperienceSetting.Out), Criteria(setting: ExperienceSetting.AtHome)));
        Assert.NotNull(Score(Idea(setting: ExperienceSetting.Either), Criteria(setting: ExperienceSetting.AtHome)));
        Assert.Null(Score(Idea(goodFor: ["friends"]), Criteria(goodFor: "couple")));
        Assert.Null(Score(Idea(cost: CostLevel.High), Criteria(maxCost: CostLevel.Low)));
        Assert.Null(Score(Idea(minutes: 180), Criteria(maxMinutes: 120)));

        // Unknown cost or duration is kept, but earns no points and no reason.
        var unknown = Score(Idea(cost: null, minutes: null), Criteria(maxCost: CostLevel.Low, maxMinutes: 60));
        Assert.NotNull(unknown);
        Assert.DoesNotContain(unknown.MatchReasons, r => r.Contains("budget") || r.Contains("fits your"));
    }

    [Fact]
    public void Chosen_chips_earn_points_and_reasons()
    {
        var result = Score(Idea(categories: ["snacks", "food"], cost: CostLevel.Low, minutes: 45),
            Criteria(goodFor: "couple", maxCost: CostLevel.Medium, maxMinutes: 60, interests: ["snacks"]))!;

        Assert.Equal(100 - Scoring.SavedWeight, result.Score);
        Assert.Contains("Matches your interests: Snacks & street food", result.MatchReasons);
        Assert.Contains("Within your budget (low cost, estimate)", result.MatchReasons);
        Assert.Contains("About 45 min, fits your 60 min", result.MatchReasons);
        Assert.Contains("Good for couples", result.MatchReasons);
    }

    [Fact]
    public void Without_chips_there_are_no_invented_reasons()
    {
        var result = Score(Idea(), Criteria())!;

        Assert.Empty(result.MatchReasons);
        Assert.Equal(Scoring.OccasionWeight, result.Score);
    }

    [Fact]
    public void More_matching_interests_rank_higher()
    {
        var criteria = Criteria(interests: ["food", "snacks"]);
        var both = Score(Idea(categories: ["food", "snacks"]), criteria)!;
        var one = Score(Idea(categories: ["food"]), criteria)!;
        var none = Score(Idea(categories: ["games"]), criteria)!;

        Assert.True(both.Score > one.Score);
        Assert.True(one.Score > none.Score);
    }

    [Fact]
    public void Late_at_night_staying_in_ranks_above_going_out()
    {
        var late = new DateTimeOffset(2026, 11, 20, 23, 0, 0, TimeSpan.FromHours(5.5));
        var home = Score(Idea(setting: ExperienceSetting.AtHome), Criteria(at: late))!;
        var outside = Score(Idea(setting: ExperienceSetting.Out), Criteria(at: late))!;

        Assert.True(home.Score > outside.Score);
        Assert.Contains("Easy to do at home at this hour", home.MatchReasons);
    }

    [Fact]
    public void Saved_ideas_personalise_the_order()
    {
        var saved = Idea(categories: ["games"]);
        var viewer = new Scoring.Viewer(new HashSet<Guid> { saved.Id }, new HashSet<string> { "games" });

        var similar = Score(Idea(categories: ["games"]), Criteria(), viewer)!;
        var other = Score(Idea(categories: ["food"]), Criteria(), viewer)!;
        var itself = Score(saved, Criteria(), viewer)!;

        Assert.True(similar.Score > other.Score);
        Assert.Contains("Similar to ideas you've saved", similar.MatchReasons);
        Assert.True(itself.IsSaved);
        Assert.Contains("In your saved ideas", itself.MatchReasons);
    }
}
