using Scoutzo.Modules.Ingestion.Contracts;

namespace Scoutzo.Modules.Discovery.BusinessObjects;

/// <param name="ExperienceId">The idea to find places for (its editorial search phrase is used).</param>
/// <param name="City">Used when the viewer hasn't shared a position.</param>
/// <param name="Area">A neighbourhood or place to search in instead of around the viewer, e.g. "Gachibowli".</param>
/// <param name="Latitude">The viewer's position, shared for this request only. Rounded, never stored or logged.</param>
/// <param name="MinRating">Only places rated at least this (1–5).</param>
/// <param name="MaxPriceLevel">Only places at or below this price level (1 inexpensive … 4 very expensive).</param>
/// <param name="MaxDistanceMeters">Only places within this distance of the viewer (needs a position).</param>
/// <param name="Cuisine">A cuisine code, e.g. "south-indian": narrows a restaurant idea's search. Ignored for ideas that aren't about a restaurant.</param>
/// <param name="Step">For a combination idea (e.g. market, then brunch): the 0-based step to find places for; null searches the idea's main phrase.</param>
public sealed record NearbyPlacesRequest(
    Guid? ExperienceId,
    string? Country,
    string? City,
    double? Latitude,
    double? Longitude,
    int? Limit,
    string? Area = null,
    bool? OpenNow = null,
    double? MinRating = null,
    int? MaxPriceLevel = null,
    int? MaxDistanceMeters = null,
    string? Cuisine = null,
    int? Step = null);

public sealed record PlaceExtrasRequest(string? PlaceId);

/// <summary>A short-lived image URL from the provider (use it straight away; don't store it).</summary>
public sealed record PlacePhotoResponse(string Uri);

/// <param name="DistanceMeters">Straight-line distance from the viewer's shared position; null without one.</param>
public sealed record NearbyPlace(PlaceCandidate Place, int? DistanceMeters);

/// <param name="Available">False when no places provider is configured, or the idea isn't one you go out for.</param>
/// <param name="Provider">For attribution, e.g. "Google Maps".</param>
/// <param name="Query">What was searched, e.g. "street food in Hyderabad".</param>
/// <param name="Near">"your location", the city name, or null.</param>
/// <param name="Note">Shown to the viewer when there's something to explain (no provider, no location, an outage).</param>
public sealed record NearbyPlacesResponse(
    bool Available,
    string? Provider,
    string? Query,
    string? Near,
    IReadOnlyList<NearbyPlace> Places,
    string? Note);
