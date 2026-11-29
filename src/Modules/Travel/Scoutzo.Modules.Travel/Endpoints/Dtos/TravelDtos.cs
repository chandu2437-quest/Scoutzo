namespace Scoutzo.Modules.Travel.Endpoints.Dtos;

public enum TripModeDto
{
    Any,
    Drive,
    Fly,
    Train,
}

public enum BudgetBasisDto
{
    Group,
    PerPerson,
}

public enum TripSortDto
{
    Best,
    TravelTime,
    Cost,
}

public sealed record TripOriginDto(string? City, string? Region);

/// <param name="Amount">In the country's currency (no conversion).</param>
/// <param name="Basis">Whether the amount is for the whole group (default) or per person.</param>
public sealed record TripBudgetRequestDto(decimal Amount, BudgetBasisDto? Basis);

/// <param name="Destination">A catalogue slug; when given, the answer also carries that destination's plan.</param>
/// <param name="StartDate">Optional; its month decides "usually good in". Defaults to the current month.</param>
/// <param name="MaxTravelHours">One-way limit for driving; defaults to a limit that grows with the days.</param>
public sealed record TripDiscoverRequestDto(
    string? Country,
    TripOriginDto? Origin,
    string? Destination,
    int? Days,
    int? People,
    TripModeDto? Mode,
    TripBudgetRequestDto? Budget,
    IReadOnlyList<string>? Styles,
    DateOnly? StartDate,
    double? MaxTravelHours,
    TripSortDto? Sort);

public sealed record DestinationDto(
    Guid Id,
    string Slug,
    string Name,
    string Region,
    string Country,
    double Latitude,
    double Longitude,
    IReadOnlyList<string> Styles,
    int MinNights,
    int MaxNights,
    IReadOnlyList<int> BestMonths,
    string Summary);

public sealed record TripOriginResolvedDto(string Label, string Source);

public sealed record TripBudgetDto(decimal GroupTotal, decimal PerPerson, string Currency, BudgetBasisDto Basis);

/// <param name="DistanceKm">Straight-line distance.</param>
/// <param name="OneWayMinutes">Null when unknown (flights, trains).</param>
/// <param name="IsEstimate">True for driving: worked out from distance, not a route.</param>
/// <param name="SearchUrl">An official search to check times and fares yourself, when we have none.</param>
public sealed record TripTravelDto(TripModeDto Mode, int DistanceKm, int? OneWayMinutes, bool IsEstimate, string Label, string? SearchUrl);

public sealed record TripCostEstimateDto(string Component, decimal Low, decimal High, string Currency, string Basis);

public sealed record TripTradeOffDto(string Code, string Message);

/// <param name="Costs">Only costs that can be estimated; everything else is in <paramref name="Missing"/>.</param>
/// <param name="LeftAfterKnownCosts">Budget minus the estimated costs, for the group; null without a budget or estimate.</param>
/// <param name="Missing">Costs with no source yet (stay, food, activities, airfare…). Never counted as zero.</param>
/// <param name="TradeOffs">Empty for a fit; otherwise why it is a near miss.</param>
public sealed record TripCandidateDto(
    DestinationDto Destination,
    int Score,
    IReadOnlyList<string> Reasons,
    TripTravelDto Travel,
    int Nights,
    IReadOnlyList<TripCostEstimateDto> Costs,
    decimal? LeftAfterKnownCosts,
    decimal? LeftPerPersonPerNight,
    IReadOnlyList<string> Missing,
    bool InSeason,
    IReadOnlyList<TripTradeOffDto> TradeOffs);

public sealed record WidenSuggestionDto(string Field, string Value, string Label);

/// <param name="Kind">travel | stay | meal | activity</param>
public sealed record OutlineItemDto(string Kind, string Label);

public sealed record OutlineDayDto(int Day, string Title, IReadOnlyList<OutlineItemDto> Items);

/// <param name="SearchArea">The area to search places in ("New Orleans, Louisiana").</param>
public sealed record TripDestinationPlanDto(TripCandidateDto Candidate, IReadOnlyList<OutlineDayDto> Outline, string SearchArea);

/// <param name="Origin">Null when the starting city couldn't be placed (then there are no candidates).</param>
/// <param name="NearMisses">Destinations that miss a limit, each with its trade-off; never mixed into the candidates.</param>
/// <param name="Widen">One-tap ways to widen a search that found nothing.</param>
public sealed record TripDiscoverResponseDto(
    TripOriginResolvedDto? Origin,
    TripBudgetDto? Budget,
    int Days,
    int People,
    IReadOnlyList<TripCandidateDto> Candidates,
    IReadOnlyList<TripCandidateDto> NearMisses,
    TripDestinationPlanDto? Destination,
    IReadOnlyList<WidenSuggestionDto> Widen,
    IReadOnlyList<string> Assumptions,
    string DistanceUnit);

public sealed record TripStyleDto(string Code, string Label);

public sealed record TripModeOptionDto(TripModeDto Mode, string Label, string? Note);

public sealed record TripOptionsDto(
    string Country,
    string Currency,
    string DistanceUnit,
    decimal BudgetMin,
    decimal BudgetMax,
    decimal BudgetStep,
    decimal BudgetDefault,
    int DefaultDays,
    int DefaultPeople,
    IReadOnlyList<TripStyleDto> Styles,
    IReadOnlyList<TripModeOptionDto> Modes);
