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
public sealed record BrowsePlacesRequest(
    PlacesCategory? Category,
    string? Kind,
    string? Country,
    string? City,
    string? Area,
    double? Latitude,
    double? Longitude,
    string? TimeZone,
    string? Query = null);

/// <param name="Kind">The kind that was searched (a cuisine or activity code), or null for all restaurants.</param>
public sealed record BrowsePlacesResponse(
    bool Available,
    string? Provider,
    string Title,
    string? Kind,
    string? Query,
    string? Near,
    IReadOnlyList<NearbyPlace> Places,
    string? Note);

public sealed record PlaceKindOption(string Code, string Name);

/// <summary>What the Restaurants and Activities pages offer to pick from.</summary>
public sealed record PlaceKindsResponse(IReadOnlyList<PlaceKindOption> Cuisines, IReadOnlyList<PlaceKindOption> Activities);
