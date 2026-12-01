namespace Scoutzo.Modules.Discovery.BusinessObjects;

public enum PlacesCategory
{
    Restaurants,
    Activities,
}

/// <param name="Kind">Restaurants: a cuisine code (optional). Activities: an activity kind code (optional; otherwise one that suits the hour).</param>
/// <param name="Area">A neighbourhood or place to search in instead of around the viewer, e.g. "Gachibowli".</param>
/// <param name="Latitude">The viewer's position, shared for this request only. Rounded, never stored or logged.</param>
/// <param name="Query">Free text from the header search, e.g. "pizza" or "go karting"; replaces <paramref name="Kind"/> when set.</param>
/// <param name="RadiusKm">Only places within this distance of the search centre (the position, else the city's centre). Not applied to a typed area.</param>
/// <param name="Cursor">The previous answer's <see cref="BrowsePlacesResponse.NextCursor"/>, with the same request, for the next page.</param>
public sealed record BrowsePlacesRequest(
    PlacesCategory? Category,
    string? Kind,
    string? Country,
    string? City,
    string? Area,
    double? Latitude,
    double? Longitude,
    string? TimeZone,
    string? Query = null,
    double? RadiusKm = null,
    string? Cursor = null);

/// <param name="Kind">The kind that was searched (a cuisine or activity code), or null for all restaurants.</param>
/// <param name="NextCursor">Send it back with the same request for more places; null when the provider has no more.</param>
/// <param name="RadiusKm">The distance limit that was applied; null when none was asked for or it couldn't be (no centre).</param>
public sealed record BrowsePlacesResponse(
    bool Available,
    string? Provider,
    string Title,
    string? Kind,
    string? Query,
    string? Near,
    IReadOnlyList<NearbyPlace> Places,
    string? Note,
    string? NextCursor = null,
    double? RadiusKm = null);

public sealed record PlaceKindOption(string Code, string Name);

/// <summary>What the Restaurants and Activities pages offer to pick from.</summary>
public sealed record PlaceKindsResponse(IReadOnlyList<PlaceKindOption> Cuisines, IReadOnlyList<PlaceKindOption> Activities);
