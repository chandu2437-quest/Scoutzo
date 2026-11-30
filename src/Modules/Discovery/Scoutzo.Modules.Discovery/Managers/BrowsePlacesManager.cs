using Scoutzo.BuildingBlocks.Markets;
using Scoutzo.Modules.Discovery.BusinessObjects;
using Scoutzo.Modules.Experiences.Contracts;
using Scoutzo.Modules.Ingestion.Contracts;
using Microsoft.Extensions.Logging;

namespace Scoutzo.Modules.Discovery.Managers;

/// <summary>
/// The Restaurants and Activities pages: real places near the viewer (or in an area they type), narrowed by a cuisine or a
/// kind of activity. One provider search per category, kind and area; filters run in the browser on the loaded results.
/// </summary>
internal sealed class BrowsePlacesManager(
    IPlacesProvider places,
    IExperienceQueries experiences,
    IMarkets markets,
    SearchMemory searchMemory,
    CityPoints cityPoints,
    TimeProvider time,
    ILogger<BrowsePlacesManager> logger)
{
    public const int Limit = 20;
    public const int MaxQueryLength = 60;
    public const double MinRadiusKm = 1;
    public const double MaxRadiusKm = 50;
    private const int RadiusMeters = 10_000;
    private const int MaxCursorLength = 2000;

    public async Task<PlaceKindsResponse> GetKindsAsync(CancellationToken ct)
    {
        var vocabulary = await experiences.GetVocabularyAsync(ct);
        return new PlaceKindsResponse(
            [.. vocabulary.Cuisines.Select(c => new PlaceKindOption(c.Code, c.Name))],
            [.. ActivityKinds.All.Select(k => new PlaceKindOption(k.Code, k.Name))]);
    }

    public async Task<Dictionary<string, string[]>> ValidateAsync(BrowsePlacesRequest request, CancellationToken ct)
    {
        var errors = new Dictionary<string, string[]>();
        if (request.Category is null)
        {
            errors["category"] = ["category must be restaurants or activities."];
        }
        else if (!string.IsNullOrWhiteSpace(request.Kind))
        {
            var known = request.Category == PlacesCategory.Restaurants
                ? CuisineSearch.Find(await experiences.GetVocabularyAsync(ct), request.Kind) is not null
                : ActivityKinds.Find(request.Kind) is not null;
            if (!known)
            {
                errors["kind"] = [$"Unknown {(request.Category == PlacesCategory.Restaurants ? "cuisine" : "activity")} '{request.Kind}'."];
            }
        }

        if (request.Country is not null && markets.Find(request.Country.Trim()) is null)
        {
            errors["country"] = [$"country must be one of: {string.Join(", ", markets.All.Select(m => m.Country))}."];
        }

        if ((request.Latitude is null) != (request.Longitude is null))
        {
            errors["latitude"] = ["Send both latitude and longitude, or neither."];
        }
        else if (request.Latitude is < -90 or > 90 || request.Longitude is < -180 or > 180)
        {
            errors["latitude"] = ["latitude/longitude are out of range."];
        }

        if (request.City?.Length > 100 || request.Area?.Length > 100)
        {
            errors["area"] = ["city and area can be at most 100 characters."];
        }

        if (request.Query is { } q && (q.Trim().Length is 0 or > MaxQueryLength || q.Any(char.IsControl)))
        {
            errors["query"] = [$"query must be 1–{MaxQueryLength} characters."];
        }

        if (request.RadiusKm is { } km && !(km >= MinRadiusKm && km <= MaxRadiusKm))
        {
            errors["radiusKm"] = [$"radiusKm must be between {MinRadiusKm:0} and {MaxRadiusKm:0}."];
        }

        if (request.Cursor is { } cursor && (cursor.Length is < 3 or > MaxCursorLength || cursor.Any(c => c > 126 || c < 33)))
        {
            errors["cursor"] = ["cursor must be the nextCursor of the previous answer."];
        }

        if (request.TimeZone is not null && LocalClock.FindTimeZone(request.TimeZone) is null)
        {
            errors["timeZone"] = ["timeZone must be an IANA time zone, e.g. Asia/Kolkata."];
        }

        return errors;
    }

    /// <summary>Call only after <see cref="ValidateAsync"/> returned no errors.</summary>
    public async Task<BrowsePlacesResponse> BrowseAsync(BrowsePlacesRequest request, CancellationToken ct)
    {
        var market = markets.Find(request.Country?.Trim()) ?? markets.All[0];
        string title, phrase;
        string? kind;
        CuisineItem? cuisine = null;
        var query = string.IsNullOrWhiteSpace(request.Query) ? null : string.Join(' ', request.Query.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        if (query is not null)
        {
            // Free text from the header search: what the viewer typed, as a restaurant search when that's the page.
            phrase = request.Category == PlacesCategory.Restaurants ? FoodPhrase(query) : query;
            title = request.Category == PlacesCategory.Restaurants ? $"Restaurants for “{query}”" : $"“{query}”";
            kind = null;
        }
        else if (request.Category == PlacesCategory.Restaurants)
        {
            cuisine = CuisineSearch.Find(await experiences.GetVocabularyAsync(ct), request.Kind);
            phrase = CuisineSearch.Apply("restaurants", cuisine);
            title = cuisine is null ? "Restaurants" : $"{cuisine.Name} restaurants";
            kind = cuisine?.Code;
        }
        else
        {
            var zone = LocalClock.Resolve(request.TimeZone, market.Country, out _);
            var activity = ActivityKinds.Find(request.Kind) ?? ActivityKinds.DefaultFor(TimeZoneInfo.ConvertTime(time.GetUtcNow(), zone).Hour);
            phrase = activity.Phrase;
            title = activity.Name;
            kind = activity.Code;
        }

        var provider = await places.GetStatusAsync(ct);
        if (!provider.IsConfigured)
        {
            return new BrowsePlacesResponse(false, null, title, kind, null, null, [],
                "Places will appear once Scoutzo is connected to a licensed places provider.");
        }

        var city = string.IsNullOrWhiteSpace(request.City) ? null : request.City.Trim();
        var area = string.IsNullOrWhiteSpace(request.Area) ? null : request.Area.Trim();
        if (request.Cursor is null)
        {
            await searchMemory.RememberPlaceSearchAsync(cuisine, area, ct);
        }

        // About 100 m of precision is plenty for distances; nothing finer leaves this method.
        var lat = request.Latitude is { } la ? Math.Round(la, 3) : (double?)null;
        var lng = request.Longitude is { } lo ? Math.Round(lo, 3) : (double?)null;
        // A typed area wins over the viewer's position for where to search; the position still gives distances.
        var where = area is null ? city : city is null || area.Contains(city, StringComparison.OrdinalIgnoreCase) ? area : $"{area}, {city}";
        var nearViewer = area is null && lat is not null;
        if (!nearViewer && where is null)
        {
            return new BrowsePlacesResponse(true, provider.ProviderName, title, kind, phrase, null, [], "Share your location or pick an area to see places.");
        }

        // A chosen distance needs a centre: the position, else the city's (one cached lookup a day). A typed area has
        // none, so the distance isn't applied there and the answer says so (RadiusKm = null).
        var centre = nearViewer ? (Latitude: lat!.Value, Longitude: lng!.Value) : ((double Latitude, double Longitude)?)null;
        if (request.RadiusKm is not null && centre is null && area is null && city is not null)
        {
            centre = await cityPoints.FindAsync(market.Country, city, ct);
        }

        var radiusKm = centre is null ? null : request.RadiusKm;
        var near = nearViewer ? "near you" : $"in {where}";
        PlacePage found;
        try
        {
            found = await places.SearchPageAsync(
                new PlaceQuery(phrase, market.Country, centre is null ? where : null, centre?.Latitude, centre?.Longitude,
                    radiusKm is { } km ? (int)Math.Round(km * 1000) : RadiusMeters, "en", Limit, false, null, null, radiusKm is not null),
                request.Cursor, ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Places provider {Provider} failed while browsing {Category}.", provider.ProviderName, request.Category);
            // Say where we searched, so the page can offer Retry (a missing "near" means "no location yet").
            return new BrowsePlacesResponse(true, provider.ProviderName, title, kind, phrase, near, [],
                "Places couldn't be loaded right now. Please try again shortly.", null, radiusKm);
        }

        var results = found.Places
            .Select((p, index) => (Place: new NearbyPlace(p, lat is not null && p.Latitude is { } plat && p.Longitude is { } plng
                ? (int)Math.Round(NearbyPlacesManager.DistanceMeters(lat.Value, lng!.Value, plat, plng))
                : null), Index: index))
            .OrderBy(x => x.Place.DistanceMeters ?? int.MaxValue).ThenBy(x => x.Index)
            .Select(x => x.Place)
            .ToList();

        var note = results.Count > 0
            ? lat is null ? "Share your location to see distances." : null
            : request.Cursor is not null ? null
            : radiusKm is not null ? "Nothing found within this distance. Try a wider one."
            : "Nothing found here. Try another area or kind.";
        return new BrowsePlacesResponse(true, provider.ProviderName, title, kind, phrase, near, results, note, found.NextCursor, radiusKm);
    }

    /// <summary>"pizza" → "pizza restaurant"; "irani cafe" and "bakery" stay as typed.</summary>
    internal static string FoodPhrase(string query) =>
        FoodPlaceWords.Any(w => query.Contains(w, StringComparison.OrdinalIgnoreCase)) ? query : $"{query} restaurant";

    private static readonly string[] FoodPlaceWords =
        ["restaurant", "cafe", "café", "bakery", "bar", "pub", "dhaba", "mess", "diner", "bistro", "eatery", "kitchen", "food court", "brewery", "tiffin"];
}
