using Scoutzo.Modules.Ingestion.Contracts;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

namespace Scoutzo.Modules.Discovery.Managers;

/// <summary>
/// A point to search showtimes around when the viewer hasn't shared a position: the first cinema the places provider finds in
/// their city. Kept in memory for a day per country and city (coordinates only; Google allows caching them up to 30 days),
/// so a city costs one places search a day, not one per page view.
/// </summary>
internal sealed class CityPoints(IPlacesProvider places, IMemoryCache cache, ILogger<CityPoints> logger)
{
    public async Task<(double Latitude, double Longitude)?> FindAsync(string country, string city, CancellationToken ct)
    {
        var key = $"city-point:{country.ToUpperInvariant()}:{city.Trim().ToLowerInvariant()}";
        if (cache.TryGetValue(key, out (double, double)? known))
        {
            return known;
        }

        if (!(await places.GetStatusAsync(ct)).IsConfigured)
        {
            return null;
        }

        try
        {
            var first = (await places.SearchAsync(new PlaceQuery("movie theater", country, city.Trim(), null, null, 15_000, "en", 1), ct))
                .FirstOrDefault(p => p.Latitude is not null && p.Longitude is not null);
            (double, double)? point = first is null ? null : (Math.Round(first.Latitude!.Value, 3), Math.Round(first.Longitude!.Value, 3));
            cache.Set(key, point, TimeSpan.FromDays(1));
            return point;
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Couldn't find a search point for a city.");
            return null;
        }
    }
}
