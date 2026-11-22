using Scoutzo.BuildingBlocks.Markets;
using Scoutzo.Modules.Experiences.Contracts;
using Scoutzo.Modules.Ingestion.Contracts;
using Microsoft.Extensions.Logging;
using Scoutzo.Modules.Discovery.BusinessObjects;

namespace Scoutzo.Modules.Discovery.Managers;

/// <summary>
/// Real places for an idea from the licensed places provider, with distances from the viewer's (consented,
/// per-request) position. Nothing is invented: no provider, no places.
/// </summary>
internal sealed class NearbyPlacesManager(
    IPlacesProvider places,
    IExperienceQueries experiences,
    IMarkets markets,
    SearchMemory searchMemory,
    ILogger<NearbyPlacesManager> logger)
{
    public const int DefaultLimit = 10;
    private const int RadiusMeters = 10_000;

    public async Task<Dictionary<string, string[]>> ValidateAsync(NearbyPlacesRequest request, CancellationToken ct)
    {
        var errors = new Dictionary<string, string[]>();
        var vocabulary = await experiences.GetVocabularyAsync(ct);
        if (request.ExperienceId is null || request.ExperienceId == Guid.Empty)
        {
            errors["experienceId"] = ["experienceId is required."];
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

        if (request.City?.Length > 100)
        {
            errors["city"] = ["city can be at most 100 characters."];
        }

        if (request.Area?.Length > 100)
        {
            errors["area"] = ["area can be at most 100 characters."];
        }

        if (request.MinRating is < 1 or > 5)
        {
            errors["minRating"] = ["minRating must be between 1 and 5."];
        }

        if (request.MaxPriceLevel is < 1 or > 4)
        {
            errors["maxPriceLevel"] = ["maxPriceLevel must be between 1 and 4."];
        }

        if (request.MaxDistanceMeters is < 200 or > 50_000)
        {
            errors["maxDistanceMeters"] = ["maxDistanceMeters must be between 200 and 50000."];
        }

        if (request.Cuisine is not null && CuisineSearch.Find(vocabulary, request.Cuisine) is null)
        {
            errors["cuisine"] = [$"Unknown cuisine '{request.Cuisine}'."];
        }

        if (request.Step is < 0 or > 9)
        {
            errors["step"] = ["step must be between 0 and 9."];
        }

        if (request.Limit is < 1 or > 20)
        {
            errors["limit"] = ["limit must be between 1 and 20."];
        }

        return errors;
    }

    /// <returns>Null when the experience doesn't exist.</returns>
    public async Task<NearbyPlacesResponse?> FindAsync(NearbyPlacesRequest request, CancellationToken ct)
    {
        var experience = (await experiences.GetSummariesAsync([request.ExperienceId!.Value], ct)).FirstOrDefault();
        if (experience is null)
        {
            return null;
        }

        // A combination's step (e.g. the brunch after the market) has its own phrase; otherwise the idea's main one.
        if (request.Step is { } step && step >= experience.Steps.Count)
        {
            return new NearbyPlacesResponse(false, null, null, null, [], "This idea has no such step.");
        }

        var phrase = request.Step is { } s ? experience.Steps[s].PlaceSearch : experience.PlaceSearch;
        if (phrase is not { } search)
        {
            return new NearbyPlacesResponse(false, null, null, null, [], "This idea doesn't need a particular place.");
        }

        var cuisine = CuisineSearch.Find(await experiences.GetVocabularyAsync(ct), request.Cuisine);
        search = CuisineSearch.Apply(search, cuisine);

        var provider = await places.GetStatusAsync(ct);
        if (!provider.IsConfigured)
        {
            return new NearbyPlacesResponse(false, null, null, null, [],
                "Nearby places will appear once Scoutzo is connected to a licensed places provider.");
        }

        var market = markets.Find(request.Country?.Trim()) ?? markets.All[0];
        var city = string.IsNullOrWhiteSpace(request.City) ? null : request.City.Trim();
        var area = string.IsNullOrWhiteSpace(request.Area) ? null : request.Area.Trim();
        await searchMemory.RememberPlaceSearchAsync(CuisineSearch.Applies(phrase) ? cuisine : null, area, ct);
        // About 100 m of precision is plenty for distances; nothing finer leaves this method.
        var lat = request.Latitude is { } la ? Math.Round(la, 3) : (double?)null;
        var lng = request.Longitude is { } lo ? Math.Round(lo, 3) : (double?)null;
        // A chosen area wins over the viewer's position for *where to search*; the position still gives distances.
        var where = area is null ? city : city is null || area.Contains(city, StringComparison.OrdinalIgnoreCase) ? area : $"{area}, {city}";
        var searchNearViewer = area is null && lat is not null;
        if (!searchNearViewer && where is null)
        {
            return new NearbyPlacesResponse(true, provider.ProviderName, search, null, [], "Share your location or pick an area to see places.");
        }

        IReadOnlyList<PlaceCandidate> found;
        try
        {
            found = await places.SearchAsync(
                new PlaceQuery(search, market.Country, where, searchNearViewer ? lat : null, searchNearViewer ? lng : null, RadiusMeters, "en",
                    request.Limit ?? DefaultLimit, request.OpenNow == true, request.MinRating, request.MaxPriceLevel), ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        // Any provider failure (outage, quota, bad key) degrades to a message; the idea page must not break.
        {
            logger.LogWarning(ex, "Places provider {Provider} failed for an idea search.", provider.ProviderName);
            // Say where we searched, so the page can offer Retry (a missing "near" means "no location yet").
            return new NearbyPlacesResponse(true, provider.ProviderName, search, searchNearViewer ? "your location" : where, [],
                "Places couldn't be loaded right now. Please try again shortly.");
        }

        var results = found
            .Select(p => new NearbyPlace(p, lat is not null && p.Latitude is { } plat && p.Longitude is { } plng
                ? (int)Math.Round(DistanceMeters(lat.Value, lng!.Value, plat, plng))
                : null))
            .Where(p => request.MaxDistanceMeters is not { } max || p.DistanceMeters is not { } d || d <= max)
            // With a shared position, nearest first (the provider's relevance order breaks ties); otherwise its order.
            .Select((p, index) => (Place: p, Index: index))
            .OrderBy(x => x.Place.DistanceMeters ?? int.MaxValue)
            .ThenBy(x => x.Index)
            .Select(x => x.Place)
            .ToList();

        return new NearbyPlacesResponse(
            true,
            provider.ProviderName,
            searchNearViewer ? $"{search} near you" : $"{search} in {where}",
            searchNearViewer ? "your location" : where,
            results,
            results.Count == 0 ? "No places match those filters." : lat is null ? "Share your location to see distances." : null);
    }

    /// <summary>Reviews, description and features for one place (the costlier details), or null.</summary>
    public async Task<PlaceExtras?> ExtrasAsync(string placeId, CancellationToken ct) =>
        (await places.GetStatusAsync(ct)).IsConfigured ? await places.GetExtrasAsync(placeId, ct) : null;

    /// <summary>A short-lived image URL for a provider photo, or null.</summary>
    public async Task<string?> PhotoAsync(string name, int maxWidth, CancellationToken ct) =>
        (await places.GetStatusAsync(ct)).IsConfigured ? await places.GetPhotoUriAsync(name, maxWidth, ct) : null;

    /// <summary>Great-circle distance (haversine), in metres.</summary>
    internal static double DistanceMeters(double lat1, double lng1, double lat2, double lng2)
    {
        const double earthRadius = 6_371_000;
        static double Rad(double degrees) => degrees * Math.PI / 180;
        var dLat = Rad(lat2 - lat1);
        var dLng = Rad(lng2 - lng1);
        var a = Math.Pow(Math.Sin(dLat / 2), 2) + (Math.Cos(Rad(lat1)) * Math.Cos(Rad(lat2)) * Math.Pow(Math.Sin(dLng / 2), 2));
        return 2 * earthRadius * Math.Asin(Math.Sqrt(a));
    }
}
