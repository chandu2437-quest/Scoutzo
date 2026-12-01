using Scoutzo.Modules.Ingestion.Contracts;

namespace Scoutzo.Modules.Travel.BusinessObjects;

/// <summary>
/// A request for a day-by-day itinerary at one destination. <c>Choices</c> are the traveller's own picks and locks by
/// slot ("stay", "d2-lunch"): they are kept as they are and the rest is planned around them. <c>Avoid</c> are places
/// the traveller replaced. <c>LeaveAt</c> is when they set off on the first day (8 am when not given) and <c>HomeBy</c>
/// when they want to be home on the last day; both shape a drive only, because no flight or train times are known.
/// </summary>
internal sealed record ItineraryQuery(
    TripQuery Trip,
    IReadOnlyDictionary<string, string> Choices,
    IReadOnlySet<string> Avoid,
    TimeOnly? LeaveAt = null,
    TimeOnly? HomeBy = null);

/// <summary>
/// A real place from the places provider, as it reported it for this request (nothing is stored but ids).
/// <c>PriceRange</c> is the provider's range per person, when it has one; <c>HoursLine</c> its hours for the item's day.
/// </summary>
internal sealed record TripPlace(
    string PlaceId,
    string Name,
    string? Category,
    string? Address,
    double Latitude,
    double Longitude,
    double? Rating,
    int? RatingCount,
    int? PriceLevel,
    PlacePriceRange? PriceRange,
    string MapsUrl,
    PlacePhoto? Photo,
    string? HoursLine);

/// <summary>Getting from the previous stop: an estimate from straight-line distance (<c>Source</c> says so), never a route.</summary>
internal sealed record ItineraryLeg(int Minutes, int DistanceMeters, string Mode, string Source);

internal static class ItineraryKinds
{
    public const string Travel = "travel";
    public const string Stay = "stay";
    public const string Meal = "meal";
    public const string Activity = "activity";
    public const string Free = "free";
}

internal static class HoursStatus
{
    /// <summary>Open for the whole slot by the provider's regular hours.</summary>
    public const string Open = "open";

    /// <summary>The provider publishes no hours: unknown, never assumed open.</summary>
    public const string Unverified = "unverified";

    /// <summary>Not open for the whole slot (only possible for the traveller's own pick).</summary>
    public const string Closed = "closed";
}

/// <summary>
/// One line of a day. <c>Start</c>/<c>End</c> are local times at the destination, null when they can't be known (a
/// flight with no schedule). <c>Slot</c> identifies the line across requests; <c>Chosen</c> = the traveller's pick.
/// </summary>
internal sealed record ItineraryItem(
    string Slot,
    string Kind,
    string Title,
    DateTime? Start,
    DateTime? End,
    TripPlace? Place,
    string? Hours,
    string? Note,
    ItineraryLeg? Leg,
    IReadOnlyList<TripPlace> Alternatives,
    bool Chosen);

internal sealed record ItineraryDay(int Day, DateOnly Date, string Title, IReadOnlyList<ItineraryItem> Items);

internal static class CostStatus
{
    /// <summary>Worked out from stated assumptions (fuel).</summary>
    public const string Estimate = "estimate";

    /// <summary>From the provider's own published ranges (meals).</summary>
    public const string Provider = "provider";

    /// <summary>No source yet: shown as "not priced", never as zero.</summary>
    public const string NotPriced = "notPriced";
}

/// <summary>One line of the cost breakdown, for the whole group. <c>Low</c>/<c>High</c> are null when not priced.</summary>
internal sealed record CostLine(string Component, string Label, decimal? Low, decimal? High, string Status, string Basis);

/// <summary>
/// The itinerary: the route out and back, a stay with other choices, each day's timed lines, the cost breakdown (known
/// parts as ranges, the rest "not priced") and what to double-check. <c>KnownLow</c>/<c>KnownHigh</c> add up only the
/// priced lines; it is never a total for the trip.
/// </summary>
internal sealed record TripItinerary(
    ResolvedOrigin Origin,
    Destination Destination,
    DateOnly StartDate,
    bool StartDateAssumed,
    int People,
    TripTravel Travel,
    TripPlace? Stay,
    IReadOnlyList<TripPlace> StayOptions,
    IReadOnlyList<ItineraryDay> Days,
    IReadOnlyList<CostLine> Costs,
    decimal? KnownLow,
    decimal? KnownHigh,
    string Currency,
    TripBudget? Budget,
    IReadOnlyList<string> Warnings,
    IReadOnlyList<string> Assumptions,
    string? PlacesSource,
    string DistanceUnit);
