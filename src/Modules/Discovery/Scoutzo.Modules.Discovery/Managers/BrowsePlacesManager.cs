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
    TimeProvider time,
    ILogger<BrowsePlacesManager> logger)
{
    public const int Limit = 20;
    public const int MaxQueryLength = 60;
    private const int RadiusMeters = 10_000;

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
        await searchMemory.RememberPlaceSearchAsync(cuisine, area, ct);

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

        IReadOnlyList<PlaceCandidate> found;
        try
        {
            found = await places.SearchAsync(
                new PlaceQuery(phrase, market.Country, nearViewer ? null : where, nearViewer ? lat : null, nearViewer ? lng : null,
                    RadiusMeters, "en", Limit, false, null, null), ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Places provider {Provider} failed while browsing {Category}.", provider.ProviderName, request.Category);
            // Say where we searched, so the page can offer Retry (a missing "near" means "no location yet").
            return new BrowsePlacesResponse(true, provider.ProviderName, title, kind, phrase, nearViewer ? "near you" : $"in {where}", [],
                "Places couldn't be loaded right now. Please try again shortly.");
        }

        var results = found
            .Select((p, index) => (Place: new NearbyPlace(p, lat is not null && p.Latitude is { } plat && p.Longitude is { } plng
                ? (int)Math.Round(NearbyPlacesManager.DistanceMeters(lat.Value, lng!.Value, plat, plng))
                : null), Index: index))
            .OrderBy(x => x.Place.DistanceMeters ?? int.MaxValue).ThenBy(x => x.Index)
            .Select(x => x.Place)
            .ToList();

        var near = nearViewer ? "near you" : $"in {where}";
        return new BrowsePlacesResponse(true, provider.ProviderName, title, kind, phrase, near, results,
            results.Count == 0 ? "Nothing found here. Try another area or kind." : lat is null ? "Share your location to see distances." : null);
    }

    /// <summary>"pizza" → "pizza restaurant"; "irani cafe" and "bakery" stay as typed.</summary>
    internal static string FoodPhrase(string query) =>
        FoodPlaceWords.Any(w => query.Contains(w, StringComparison.OrdinalIgnoreCase)) ? query : $"{query} restaurant";

    private static readonly string[] FoodPlaceWords =
        ["restaurant", "cafe", "café", "bakery", "bar", "pub", "dhaba", "mess", "diner", "bistro", "eatery", "kitchen", "food court", "brewery", "tiffin"];
}
