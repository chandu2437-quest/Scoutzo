namespace Scoutzo.Modules.Travel.BusinessObjects;

/// <summary>
/// A place worth a trip, from the editorial catalogue: where it is, what kind of trip it suits, how long people usually
/// stay and the months it is usually at its best. Never a venue, a price or an opening time.
/// </summary>
internal sealed record Destination(
    Guid Id,
    string Slug,
    string Name,
    string Region,
    string CountryCode,
    double Latitude,
    double Longitude,
    IReadOnlyList<string> Styles,
    int MinNights,
    int MaxNights,
    IReadOnlyList<int> BestMonths,
    string Summary,
    DestinationAirport? Airport = null);

/// <summary>
/// The airport to fly into for a destination (an editorial choice: the nearest with scheduled airline service) and its
/// straight-line distance from the destination in km. Not a claim about airlines, routes, times or fares.
/// </summary>
internal sealed record DestinationAirport(string Code, string Name, int Km);

/// <summary>A destination and its straight-line distance from the starting point, in metres (not road distance).</summary>
internal sealed record DestinationNear(Destination Destination, double DistanceMeters);

/// <summary>The kinds of trip a destination suits; the "Anything | Beach | Nature | City | More" chips.</summary>
internal static class TripStyles
{
    public static readonly IReadOnlyList<(string Code, string Label)> All =
    [
        ("beach", "Beach"),
        ("nature", "Nature"),
        ("city", "City"),
        ("mountains", "Mountains"),
        ("heritage", "Heritage"),
        ("food", "Food"),
    ];

    public static bool IsKnown(string code) => All.Any(s => s.Code == code);

    public static string Label(string code) => All.FirstOrDefault(s => s.Code == code).Label ?? code;

    /// <summary>
    /// What to search for to find sights of a style ("park" and "museum" are typed searches in the places adapter).
    /// Food has none: the trip's meals cover it.
    /// </summary>
    public static string? SightSearch(string code) => code switch
    {
        "beach" => "beach",
        "nature" => "park",
        "city" => "museum",
        "mountains" => "hiking trail",
        "heritage" => "historical landmark",
        _ => null,
    };
}

internal enum TripMode
{
    Any,
    Drive,
    Fly,
    Train,
}

internal enum BudgetBasis
{
    Group,
    PerPerson,
}

internal enum TripSort
{
    Best,
    TravelTime,
    Cost,
}

/// <summary>Where the trip starts: a city by name (matched to the catalogue first, then the places provider).</summary>
internal sealed record TripOrigin(string City, string? Region);

/// <summary>What the traveller asked for. The budget is optional; <c>Destination</c> (a catalogue slug) switches to one destination.</summary>
internal sealed record TripQuery(
    string Country,
    TripOrigin Origin,
    string? Destination,
    int Days,
    int People,
    TripMode Mode,
    decimal? BudgetAmount,
    BudgetBasis BudgetBasis,
    IReadOnlyList<string> Styles,
    DateOnly? StartDate,
    double? MaxTravelHours,
    TripSort Sort);

/// <summary>The starting point as resolved; <c>Source</c> is "catalogue" or the places provider's name.</summary>
internal sealed record ResolvedOrigin(string Label, double Latitude, double Longitude, string Source);

/// <summary>The budget as one canonical group total, with the per-person view of the same money.</summary>
internal sealed record TripBudget(decimal GroupTotal, decimal PerPerson, string Currency, BudgetBasis Basis);

/// <summary>
/// Getting there. Driving is the routing provider's road route when it has one (<c>RouteProvider</c>, <c>RoadKm</c>),
/// otherwise an estimate from straight-line distance (<c>IsEstimate</c>, labelled, never presented as a route); flights
/// and trains have no licensed feed yet, so their time is unknown and only an official search link is offered.
/// </summary>
internal sealed record TripTravel(
    TripMode Mode,
    int DistanceKm,
    int? OneWayMinutes,
    bool IsEstimate,
    string Label,
    string? SearchUrl,
    int? RoadKm = null,
    string? RouteProvider = null);

/// <summary>A cost we can work out, as a labelled range. Unknown costs are listed in <see cref="TripCandidate.Missing"/>, never as zero.</summary>
internal sealed record CostEstimate(string Component, decimal Low, decimal High, string Currency, string Basis);

/// <summary>Why a destination doesn't fit as asked, with the trade-off spelled out.</summary>
internal sealed record TripTradeOff(string Code, string Message);

internal sealed record TripCandidate(
    Destination Destination,
    int Score,
    IReadOnlyList<string> Reasons,
    TripTravel Travel,
    int Nights,
    IReadOnlyList<CostEstimate> Costs,
    decimal? LeftAfterKnownCosts,
    decimal? LeftPerPersonPerNight,
    IReadOnlyList<string> Missing,
    bool InSeason,
    IReadOnlyList<TripTradeOff> TradeOffs);

/// <summary>A one-tap way to widen a search that found nothing; the traveller chooses, nothing is relaxed silently.</summary>
internal sealed record WidenSuggestion(string Field, string Value, string Label);

/// <summary>One line of a day's outline: what kind of thing happens, never a venue or a time.</summary>
internal sealed record OutlineItem(string Kind, string Label);

internal sealed record OutlineDay(int Day, string Title, IReadOnlyList<OutlineItem> Items);

/// <summary>One chosen destination: how it fits, a day-by-day outline, and what to search for there.</summary>
internal sealed record TripDestinationPlan(TripCandidate Candidate, IReadOnlyList<OutlineDay> Outline, string SearchArea);

internal sealed record TripDiscovery(
    ResolvedOrigin? Origin,
    TripBudget? Budget,
    int Days,
    int People,
    IReadOnlyList<TripCandidate> Candidates,
    IReadOnlyList<TripCandidate> NearMisses,
    TripDestinationPlan? Destination,
    IReadOnlyList<WidenSuggestion> Widen,
    IReadOnlyList<string> Assumptions,
    string DistanceUnit);

/// <summary>What the trip controls offer in a country: currency, budget slider bounds, trip styles and ways to travel.</summary>
internal sealed record TripOptions(
    string Country,
    string Currency,
    string DistanceUnit,
    decimal BudgetMin,
    decimal BudgetMax,
    decimal BudgetStep,
    decimal BudgetDefault,
    int DefaultDays,
    int DefaultPeople,
    IReadOnlyList<(string Code, string Label)> Styles,
    IReadOnlyList<(TripMode Mode, string Label, string? Note)> Modes);
