namespace Scoutzo.Modules.Discovery.BusinessObjects;

/// <summary>What the viewer told us about where and when (all optional except the country).</summary>
/// <param name="Region">ISO 3166-2 subdivision without the country prefix, e.g. "TX" or "TG".</param>
/// <param name="Latitude">Only with the viewer's consent, for this request; rounded, never stored or logged.</param>
/// <param name="TimeZone">The browser's IANA zone, when it sent one.</param>
public sealed record ContextRequest(
    string? Country,
    string? Region,
    string? City,
    double? Latitude,
    double? Longitude,
    string? TimeZone);

public enum LocationSource
{
    /// <summary>The viewer's shared position.</summary>
    Position,

    /// <summary>The centre of the city they chose.</summary>
    City,

    /// <summary>Neither: local results need a city or position.</summary>
    None,
}

public enum TimeZoneSource
{
    Browser,

    /// <summary>The zone at the city's or position's coordinates (routing provider's reverse geocode).</summary>
    Location,
    Region,
    Country,
}

/// <summary>
/// The resolved context every experience is planned in (spec "Context precedence": explicit request, then session, then
/// saved preferences, then defaults): where (city id and a rounded point), when (IANA zone, local date and time), and the
/// market's currency and distance unit. Distances are always computed in meters; the unit is for display only.
/// </summary>
/// <param name="CityId">The places provider's id for the city (Google place id), when known.</param>
/// <param name="LocalDate">"yyyy-MM-dd" in <see cref="TimeZone"/>.</param>
/// <param name="LocalTime">"HH:mm" in <see cref="TimeZone"/>.</param>
/// <param name="Near">For headings: "near you", "in Lewisville", or null.</param>
public sealed record ExperienceContext(
    string Country,
    string? Region,
    string? City,
    string? CityId,
    double? Latitude,
    double? Longitude,
    LocationSource LocationSource,
    string TimeZone,
    TimeZoneSource TimeZoneSource,
    string LocalDate,
    string LocalTime,
    int UtcOffsetMinutes,
    string Currency,
    string DistanceUnit,
    string? Near);
