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
    string Summary,
    TripAirportDto? Airport);

/// <summary>
/// The airport to fly into: an editorial choice (the nearest with scheduled airline service), with its straight-line
/// distance from the destination. Says nothing about airlines, routes, times or fares.
/// </summary>
/// <param name="Code">IATA code, e.g. "AUS".</param>
public sealed record TripAirportDto(string Code, string Name, int Km);

public sealed record TripOriginResolvedDto(string Label, string Source);

public sealed record TripBudgetDto(decimal GroupTotal, decimal PerPerson, string Currency, BudgetBasisDto Basis);

/// <param name="DistanceKm">Straight-line distance.</param>
/// <param name="OneWayMinutes">Null when unknown (flights, trains).</param>
/// <param name="IsEstimate">True for a drive worked out from distance; false for a provider's road route (see RouteProvider).</param>
/// <param name="RoadKm">Road distance one way, when routed.</param>
/// <param name="RouteProvider">Who routed the drive (e.g. "HERE"); null for estimates, flights and trains.</param>
/// <param name="SearchUrl">An official search to check times and fares yourself, when we have none.</param>
public sealed record TripTravelDto(TripModeDto Mode, int DistanceKm, int? OneWayMinutes, bool IsEstimate, string Label, string? SearchUrl, int? RoadKm, string? RouteProvider);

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

/// <summary>The trip (as for discover, with a destination) plus the traveller's own picks.</summary>
/// <param name="Trip">Destination is required. StartDate is optional: without it the next Saturday is planned, and said.</param>
/// <param name="Choices">The traveller's picks and locks: slot ("stay", "d2-lunch") → place id. Kept as they are; the rest is planned around them.</param>
/// <param name="Avoid">Place ids the traveller replaced: not offered again.</param>
/// <param name="LeaveAt">Local time to set off on the first day, "HH:mm" (default 08:00). Drives only.</param>
/// <param name="HomeBy">Local time to be home by on the last day, "HH:mm". Drives only.</param>
public sealed record TripItineraryRequestDto(
    TripDiscoverRequestDto? Trip,
    IReadOnlyDictionary<string, string>? Choices,
    IReadOnlyList<string>? Avoid,
    TimeOnly? LeaveAt = null,
    TimeOnly? HomeBy = null);

public sealed record TripPlacePhotoDto(string Name, string? AuthorName, string? AuthorUrl);

/// <summary>The provider's published price range per person.</summary>
public sealed record TripPriceRangeDto(decimal? Min, decimal? Max, string Currency);

/// <summary>A real place as the places provider reported it for this request.</summary>
/// <param name="PriceLevel">0 (free) to 4 (very expensive), as the provider rates it.</param>
/// <param name="HoursLine">The provider's regular hours for the item's day, in its words.</param>
public sealed record TripPlaceDto(
    string PlaceId,
    string Name,
    string? Category,
    string? Address,
    double Latitude,
    double Longitude,
    double? Rating,
    int? RatingCount,
    int? PriceLevel,
    TripPriceRangeDto? PriceRange,
    string MapsUrl,
    TripPlacePhotoDto? Photo,
    string? HoursLine);

/// <param name="Mode">walk | drive</param>
/// <param name="Source">"estimate": worked out from straight-line distance, not a route.</param>
public sealed record TripLegDto(int Minutes, int DistanceMeters, string Mode, string Source);

/// <param name="Slot">Identifies the line across requests ("d2-lunch"); use it in Choices.</param>
/// <param name="Kind">travel | stay | meal | activity | free</param>
/// <param name="Start">Local time at the destination; null when it can't be known (a flight with no schedule).</param>
/// <param name="Hours">open (for the whole slot, by regular hours) | unverified (no hours published) | closed (only for the traveller's own pick); null without a place.</param>
/// <param name="Leg">Getting here from the previous stop.</param>
/// <param name="Alternatives">Other places that could take this slot.</param>
/// <param name="Chosen">The traveller picked or locked this place.</param>
public sealed record TripItineraryItemDto(
    string Slot,
    string Kind,
    string Title,
    DateTime? Start,
    DateTime? End,
    TripPlaceDto? Place,
    string? Hours,
    string? Note,
    TripLegDto? Leg,
    IReadOnlyList<TripPlaceDto> Alternatives,
    bool Chosen);

public sealed record TripItineraryDayDto(int Day, DateOnly Date, string Title, IReadOnlyList<TripItineraryItemDto> Items);

/// <param name="Status">estimate (from stated assumptions) | provider (the provider's published ranges) | notPriced (no source: Low and High are null, never zero).</param>
public sealed record TripCostLineDto(string Component, string Label, decimal? Low, decimal? High, string Status, string Basis);

/// <param name="StartDateAssumed">No date was given, so the next Saturday was used.</param>
/// <param name="Stay">Null for a day trip, or when no stay was found.</param>
/// <param name="KnownLow">The priced lines added up, for the group. Not a total for the trip: the other lines aren't priced.</param>
/// <param name="PlacesSource">Who the places come from (for attribution); null when no provider is configured.</param>
public sealed record TripItineraryResponseDto(
    TripOriginResolvedDto Origin,
    DestinationDto Destination,
    DateOnly StartDate,
    bool StartDateAssumed,
    int People,
    TripTravelDto Travel,
    TripPlaceDto? Stay,
    IReadOnlyList<TripPlaceDto> StayOptions,
    IReadOnlyList<TripItineraryDayDto> Days,
    IReadOnlyList<TripCostLineDto> Costs,
    decimal? KnownLow,
    decimal? KnownHigh,
    string Currency,
    TripBudgetDto? Budget,
    IReadOnlyList<string> Warnings,
    IReadOnlyList<string> Assumptions,
    string? PlacesSource,
    string DistanceUnit);

/// <param name="From">The starting airport's IATA code, e.g. HYD.</param>
/// <param name="To">The destination airport's IATA code.</param>
/// <param name="Return">Omit for a one-way fare.</param>
public sealed record TripFaresRequestDto(string? Country, string? From, string? To, DateOnly? Depart, DateOnly? Return);

/// <summary>One direction of a fare. Times are local to each airport.</summary>
public sealed record TripFareLegDto(string From, string To, DateTime Departs, DateTime Arrives, int Minutes, int Stops, IReadOnlyList<string> Airlines);

/// <param name="Price">For one adult, every leg included, as the provider found it.</param>
public sealed record TripFareDto(decimal Price, IReadOnlyList<TripFareLegDto> Legs);

/// <param name="Available">False when no prices can be shown (no provider for the country, its allowance is used up, or it failed): show the links out and no price.</param>
/// <param name="Complete">False when the provider was still collecting fares, so cheaper ones may exist.</param>
/// <param name="Basis">Always "perAdult": one adult in economy.</param>
public sealed record TripFaresResponseDto(
    bool Available,
    IReadOnlyList<TripFareDto> Fares,
    string? Currency,
    bool Complete,
    string Basis,
    string? Provider,
    string? Attribution,
    DateTimeOffset? RetrievedAt);

/// <param name="Destination">A catalogue slug.</param>
public sealed record TripStayPricesRequestDto(string? Country, string? Destination, DateOnly? CheckIn, DateOnly? CheckOut, int? People);

/// <param name="PerNight">The lowest nightly price the provider found for the stay.</param>
/// <param name="Rating">Guest rating out of 10.</param>
/// <param name="Seller">The booking site offering that price.</param>
public sealed record TripStayPriceDto(
    string Name, int? Stars, decimal PerNight, double? Rating, int? Reviews, string? Seller, double? Latitude, double? Longitude);

/// <param name="Available">False when no prices can be shown: show the links out and no price.</param>
/// <param name="PriceNote">The provider's own note on what the price includes, e.g. "Taxes and fees not included".</param>
public sealed record TripStayPricesResponseDto(
    bool Available,
    IReadOnlyList<TripStayPriceDto> Hotels,
    string? Currency,
    string? PriceNote,
    bool Complete,
    int Nights,
    int Adults,
    int Rooms,
    string? Provider,
    string? Attribution,
    DateTimeOffset? RetrievedAt);
