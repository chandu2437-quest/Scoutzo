using Scoutzo.BuildingBlocks.Persistence;
using Scoutzo.BuildingBlocks.Markets;
using Scoutzo.Modules.Catalog.Contracts;
using Scoutzo.Modules.Discovery.BusinessObjects;
using Scoutzo.Modules.Ingestion.Contracts;
using Microsoft.Extensions.Logging;

namespace Scoutzo.Modules.Discovery.Managers;

/// <summary>
/// "Showing near you": the showtimes provider's list of films at nearby cinemas, as catalog titles, so the web can put them
/// ahead of TMDB's release-date list ("In cinemas", combined by availability). Matched by IMDb id only; films the catalog
/// lacks are imported from TMDB (at most <see cref="MaxImportsPerRequest"/> per request); films without an IMDb id are left
/// out (no guessing by title across sources).
/// </summary>
internal sealed class NowShowingManager(
    IShowtimeProvider showtimes,
    ILiveDataCoverage coverage,
    ICatalogQueries catalog,
    ITitleImporter importer,
    CityPoints cityPoints,
    IMarkets markets,
    IDurableCache durable,
    ILogger<NowShowingManager> logger)
{
    public const int MaxImportsPerRequest = 3;

    public Dictionary<string, string[]> Validate(NowShowingRequest request)
    {
        var errors = new Dictionary<string, string[]>();
        if (request.Country is null || markets.Find(request.Country.Trim()) is null)
        {
            errors["country"] = [$"country must be one of: {string.Join(", ", markets.All.Select(m => m.Country))}."];
        }

        if ((request.Latitude is null) != (request.Longitude is null) || request.Latitude is < -90 or > 90 || request.Longitude is < -180 or > 180)
        {
            errors["latitude"] = ["Send both latitude and longitude (in range), or neither."];
        }

        if (request.City?.Length > 100)
        {
            errors["city"] = ["city can be at most 100 characters."];
        }

        return errors;
    }

    /// <summary>
    /// Call only after <see cref="Validate"/> returned no errors. A city's list (no position) is the same for everyone:
    /// where a durable cache is configured it is kept an hour, so a cold start doesn't wake the database to match films.
    /// </summary>
    public Task<NowShowingResponse> GetAsync(NowShowingRequest request, CancellationToken ct) =>
        request.Latitude is null && !string.IsNullOrWhiteSpace(request.City)
            ? durable.GetOrCreateAsync($"now-showing|{request.Country!.Trim().ToUpperInvariant()}|{request.City.Trim().ToLowerInvariant()}",
                TimeSpan.FromHours(1), token => LoadAsync(request, token), ct)
            : LoadAsync(request, ct);

    private async Task<NowShowingResponse> LoadAsync(NowShowingRequest request, CancellationToken ct)
    {
        var country = markets.Find(request.Country!.Trim())!.Country;
        var support = (await coverage.GetCoverageAsync(country, ct)).Capabilities.First(c => c.Capability == LiveDataCapability.Showtimes);
        if (!support.Supported)
        {
            return new NowShowingResponse(false, null, null, false, null, [], null, "Showtimes aren't available in this country yet.");
        }

        var city = string.IsNullOrWhiteSpace(request.City) ? null : request.City.Trim();
        (double Latitude, double Longitude)? point = request.Latitude is { } la && request.Longitude is { } lo
            ? (Math.Round(la, 3), Math.Round(lo, 3))
            : city is null ? null : await cityPoints.FindAsync(country, city, ct);
        var near = request.Latitude is not null ? "near you" : city is null ? null : $"in {city}";
        if (point is null)
        {
            return new NowShowingResponse(true, support.ProviderName, support.Attribution, false, near, [], null,
                "Share your location or choose a city to see what's showing near you.");
        }

        NowShowingResult? found;
        try
        {
            found = await showtimes.NowShowingAsync(country, point.Value.Latitude, point.Value.Longitude, ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Now showing from {Provider} failed.", support.ProviderName);
            return new NowShowingResponse(true, support.ProviderName, support.Attribution, false, near, [], null,
                "What's showing near you couldn't be loaded right now.");
        }

        if (found is null)
        {
            return new NowShowingResponse(false, null, null, false, null, [], null, "Showtimes aren't available in this country yet.");
        }

        var ids = new List<Guid>();
        var imports = 0;
        foreach (var film in found.Films.Where(f => f.ImdbId is not null))
        {
            var id = await catalog.FindIdByExternalIdAsync("imdb", film.ImdbId!, ct);
            if (id is null && imports < MaxImportsPerRequest)
            {
                imports++;
                id = await importer.ImportMovieByImdbAsync(film.ImdbId!, ct);
            }

            if (id is { } known && !ids.Contains(known))
            {
                ids.Add(known);
            }
        }

        var summaries = (await catalog.GetSummariesAsync(ids, ct)).ToDictionary(s => s.Id);
        var titles = ids.Where(summaries.ContainsKey).Select(i => summaries[i]).Where(s => s.Kind == "movie").ToList();
        return new NowShowingResponse(true, found.ProviderName, found.Attribution, found.IsTestData, near, titles, found.RetrievedAtUtc,
            titles.Count == 0 ? "Nothing from the cinemas near you matched our catalog yet." : null);
    }
}
