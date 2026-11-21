using Scoutzo.Modules.Experiences.Contracts;

namespace Scoutzo.Modules.Discovery.BusinessObjects;

/// <summary>What the viewer picked. Only <see cref="Occasion"/> is required; every chip is optional.</summary>
/// <param name="Occasion">An occasion code, e.g. "tonight"; "surprise-me" mixes all occasions.</param>
/// <param name="Country">ISO 3166-1 alpha-2. Defaults to the first market.</param>
/// <param name="TimeZone">IANA id from the browser, e.g. "Asia/Kolkata". Otherwise guessed from the country (and said so).</param>
/// <param name="Setting">atHome | out.</param>
/// <param name="GoodFor">solo | couple | friends | family.</param>
/// <param name="MaxCost">free | low | medium | high: the most the viewer wants to spend (as a cost level).</param>
/// <param name="MaxMinutes">How much time the viewer has.</param>
/// <param name="Interests">Category codes, e.g. ["food", "snacks"].</param>
/// <param name="Limit">How many results (default 12, at most 50).</param>
public sealed record RecommendRequest(
    string? Occasion,
    string? Country,
    string? TimeZone,
    string? Setting,
    string? GoodFor,
    string? MaxCost,
    int? MaxMinutes,
    IReadOnlyList<string>? Interests,
    int? Limit);

/// <summary>The criteria actually used, after defaults (see <see cref="RecommendResponse.Assumptions"/>).</summary>
public sealed record ResolvedCriteria(
    string Occasion,
    string Country,
    string TimeZone,
    bool TimeZoneFromBrowser,
    DateTimeOffset LocalTime,
    ExperienceSetting? Setting,
    string? GoodFor,
    CostLevel? MaxCost,
    int? MaxMinutes,
    IReadOnlyList<string> Interests);

/// <param name="Score">0–100 from the explicit weights in <see cref="Scoring"/>; only meaningful within one response.</param>
/// <param name="MatchReasons">Why it was suggested, in plain words. Only facts we have; never a guess presented as a match.</param>
/// <param name="IsSaved">The signed-in viewer already saved it.</param>
public sealed record Recommendation(
    ExperienceSummary Experience,
    int Score,
    IReadOnlyList<string> MatchReasons,
    bool IsSaved);

/// <summary>Whether specific venues can be suggested yet. False until a licensed places provider is configured.</summary>
public sealed record PlacesStatus(bool Available, string? Provider, string Note);

/// <param name="Assumptions">Defaults Scoutzo chose for the viewer, to show next to the results.</param>
/// <param name="ExcludedCount">Ideas that matched the occasion but not the viewer's must-haves (setting, who, budget, time).</param>
public sealed record RecommendResponse(
    ResolvedCriteria Criteria,
    IReadOnlyList<string> Assumptions,
    IReadOnlyList<Recommendation> Results,
    int ExcludedCount,
    PlacesStatus Places);
