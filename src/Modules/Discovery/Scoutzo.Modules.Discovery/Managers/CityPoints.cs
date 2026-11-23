using Scoutzo.Modules.Ingestion.Contracts;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

namespace Scoutzo.Modules.Discovery.Managers;

/// <summary>
/// The city the viewer chose, as the places provider knows it (id, name, centre), when they haven't shared a position. Kept
/// in memory for a day per country, region and city (Google allows keeping place ids, and coordinates for up to 30 days),
/// so a city costs one lookup a day, not one per page view. Unknown cities are remembered too, for an hour.
/// </summary>
internal sealed class CityPoints(IPlacesProvider places, IMemoryCache cache, ILogger<CityPoints> logger)
{
    /// <summary>The city's centre, rounded to ~100 m; null when unknown or no places provider is configured.</summary>
    public async Task<(double Latitude, double Longitude)?> FindAsync(string country, string city, CancellationToken ct) =>
        await FindCityAsync(country, null, city, ct) is { } found ? (found.Latitude, found.Longitude) : null;

    public async Task<PlaceCity?> FindCityAsync(string country, string? region, string city, CancellationToken ct)
    {
        var key = $"city:{country.Trim().ToUpperInvariant()}:{region?.Trim().ToLowerInvariant()}:{city.Trim().ToLowerInvariant()}";
        if (cache.TryGetValue(key, out PlaceCity? known))
        {
            return known;
        }

        if (!(await places.GetStatusAsync(ct)).IsConfigured)
        {
            return null;
        }

        try
        {
            var found = await places.FindCityAsync(country, region, city, ct);
            var rounded = found is null ? null : found with { Latitude = Math.Round(found.Latitude, 3), Longitude = Math.Round(found.Longitude, 3) };
            cache.Set(key, rounded, rounded is null ? TimeSpan.FromHours(1) : TimeSpan.FromDays(1));
            return rounded;
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Couldn't look up a city.");
            return null;
        }
    }
}
