namespace Scoutzo.Modules.Ingestion.Contracts;

/// <summary>How the viewer gets between stops.</summary>
public enum TravelMode
{
    Car,
    Walk,

    /// <summary>Two-wheeler (common in India).</summary>
    Scooter,
}

/// <summary>A trip between two points, leaving at a given instant (traffic depends on it).</summary>
public sealed record RouteQuery(
    string Country,
    double FromLatitude,
    double FromLongitude,
    double ToLatitude,
    double ToLongitude,
    TravelMode Mode,
    DateTimeOffset DepartureUtc);

/// <summary>A provider's route: road distance and duration for the departure time. Never a straight-line guess.</summary>
/// <param name="TypicalDurationSeconds">Usual duration at that time of week, when the provider gives it.</param>
/// <param name="TrafficAware">The duration accounts for traffic at the departure time.</param>
public sealed record RouteEstimate(
    int DistanceMeters,
    int DurationSeconds,
    int? TypicalDurationSeconds,
    bool TrafficAware,
    string ProviderName,
    DateTimeOffset RetrievedAtUtc);

/// <summary>
/// Routing from the provider the registry picks for the country (Routing &amp; Weather spec §3, <c>IRoutingProvider</c>).
/// Null when no provider covers the country (callers then show a labelled estimate); provider failures throw.
/// </summary>
public interface IRoutingProvider
{
    Task<RouteEstimate?> RouteAsync(RouteQuery query, CancellationToken cancellationToken);

    /// <summary>The IANA time zone at a point (e.g. "America/Chicago"); null when unknown or unsupported.</summary>
    Task<string?> TimeZoneAtAsync(string country, double latitude, double longitude, CancellationToken cancellationToken);
}
