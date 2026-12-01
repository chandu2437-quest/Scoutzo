using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using Scoutzo.Modules.Travel.BusinessObjects;
using Scoutzo.Modules.Travel.DataObjects;

namespace Scoutzo.Modules.Travel.Repositories;

/// <summary>The destination catalogue: everything in a country, and what lies within a straight-line distance of a point.</summary>
internal interface IDestinationsRepository
{
    /// <summary>Every published destination in the country, by name.</summary>
    Task<IReadOnlyList<Destination>> ListAsync(string country, CancellationToken ct);

    /// <summary>
    /// Published destinations in the country within <paramref name="radiusMeters"/> of the point, nearest first, at most
    /// <paramref name="cap"/>. Straight-line distance in metres (not road distance).
    /// </summary>
    Task<IReadOnlyList<DestinationNear>> WithinAsync(string country, double latitude, double longitude, double radiusMeters, int cap, CancellationToken ct);
}

/// <summary>SQL Server: the distance filter and ordering run in the database (<c>geography.STDistance</c>, spatial index).</summary>
internal sealed class EfDestinationsRepository(TravelDbContext db) : IDestinationsRepository
{
    public async Task<IReadOnlyList<Destination>> ListAsync(string country, CancellationToken ct)
    {
        var rows = await db.Destinations.AsNoTracking()
            .Where(d => d.CountryCode == country && d.IsPublished)
            .OrderBy(d => d.Name)
            .ToListAsync(ct);
        return [.. rows.Select(ToDestination)];
    }

    public async Task<IReadOnlyList<DestinationNear>> WithinAsync(string country, double latitude, double longitude, double radiusMeters, int cap,
        CancellationToken ct)
    {
        var origin = TravelDbContext.PointAt(latitude, longitude);
        var rows = await db.Destinations.AsNoTracking()
            .Where(d => d.CountryCode == country && d.IsPublished && d.Location.Distance(origin) <= radiusMeters)
            .OrderBy(d => d.Location.Distance(origin))
            .Take(cap)
            .Select(d => new { Row = d, Meters = d.Location.Distance(origin) })
            .ToListAsync(ct);
        return [.. rows.Select(r => new DestinationNear(ToDestination(r.Row), r.Meters))];
    }

    private static Destination ToDestination(DestinationRow d) =>
        new(d.Id, d.Slug, d.Name, d.Region, d.CountryCode, d.Location.Y, d.Location.X, d.Styles.Split(',', StringSplitOptions.RemoveEmptyEntries),
            d.MinNights, d.MaxNights, [.. d.BestMonths.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse)], d.Summary,
            d is { AirportCode: { } code, AirportName: { } airport, AirportKm: { } km } ? new DestinationAirport(code, airport, km) : null);
}

/// <summary>Used when no connection string is configured: the same seed catalogue, with great-circle distances worked out in memory.</summary>
internal sealed class SeedDestinationsRepository : IDestinationsRepository
{
    public Task<IReadOnlyList<Destination>> ListAsync(string country, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<Destination>>([.. DestinationSeedData.Destinations.Where(d => d.CountryCode == country).OrderBy(d => d.Name, StringComparer.Ordinal)]);

    public Task<IReadOnlyList<DestinationNear>> WithinAsync(string country, double latitude, double longitude, double radiusMeters, int cap,
        CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<DestinationNear>>([.. DestinationSeedData.Destinations
            .Where(d => d.CountryCode == country)
            .Select(d => new DestinationNear(d, GreatCircleMeters(latitude, longitude, d.Latitude, d.Longitude)))
            .Where(d => d.DistanceMeters <= radiusMeters)
            .OrderBy(d => d.DistanceMeters)
            .Take(cap)]);

    /// <summary>Haversine distance on a sphere of the Earth's mean radius; within about 0.5% of SQL Server's ellipsoid distance.</summary>
    internal static double GreatCircleMeters(double lat1, double lng1, double lat2, double lng2)
    {
        const double radius = 6_371_008.8;
        var dLat = double.DegreesToRadians(lat2 - lat1);
        var dLng = double.DegreesToRadians(lng2 - lng1);
        var a = Math.Pow(Math.Sin(dLat / 2), 2)
            + Math.Cos(double.DegreesToRadians(lat1)) * Math.Cos(double.DegreesToRadians(lat2)) * Math.Pow(Math.Sin(dLng / 2), 2);
        return 2 * radius * Math.Asin(Math.Min(1, Math.Sqrt(a)));
    }
}

/// <summary>
/// Keeps answers in memory for <c>Travel:CacheMinutes</c> (60; 0 = off). The catalogue changes only with a migration,
/// and trip searches from the same city repeat, so without this every search would wake the serverless database
/// (see AGENTS.md → Traffic and the serverless database). The point is rounded to 0.01° (about 1 km) for the key.
/// </summary>
internal sealed class CachedDestinationsRepository(IDestinationsRepository inner, IMemoryCache cache, IOptions<TravelOptions> options)
    : IDestinationsRepository
{
    public Task<IReadOnlyList<Destination>> ListAsync(string country, CancellationToken ct) =>
        GetAsync($"travel:list:{country}", () => inner.ListAsync(country, ct));

    public Task<IReadOnlyList<DestinationNear>> WithinAsync(string country, double latitude, double longitude, double radiusMeters, int cap,
        CancellationToken ct)
    {
        latitude = Math.Round(latitude, 2);
        longitude = Math.Round(longitude, 2);
        return GetAsync(FormattableString.Invariant($"travel:within:{country}:{latitude}:{longitude}:{radiusMeters:F0}:{cap}"),
            () => inner.WithinAsync(country, latitude, longitude, radiusMeters, cap, ct));
    }

    private async Task<T> GetAsync<T>(string key, Func<Task<T>> load)
    {
        var minutes = options.Value.CacheMinutes;
        if (minutes <= 0)
        {
            return await load();
        }

        if (cache.TryGetValue(key, out T? cached) && cached is not null)
        {
            return cached;
        }

        var loaded = await load();
        cache.Set(key, loaded, TimeSpan.FromMinutes(minutes));
        return loaded;
    }
}
