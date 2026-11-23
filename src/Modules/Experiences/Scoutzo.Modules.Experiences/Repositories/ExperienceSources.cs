using Scoutzo.Modules.Experiences.BusinessObjects;
using Scoutzo.Modules.Experiences.DataObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;

namespace Scoutzo.Modules.Experiences.Repositories;

/// <summary>Published experiences with their tags, from SQL Server or from the in-memory seed data.</summary>
internal interface IExperienceSource
{
    IQueryable<Experience> Published();
}

internal sealed class EfExperienceSource(ExperiencesDbContext db) : IExperienceSource
{
    public IQueryable<Experience> Published() => db.Experiences.AsNoTracking().Include(e => e.Tags).Where(e => e.IsPublished);
}

/// <summary>
/// The published experiences from SQL Server, loaded once and kept in memory for <c>Experiences:CacheMinutes</c> (10; 0 turns it
/// off). The editorial catalog is small and changes only when it is re-seeded, while every home, occasion and recommendation
/// request lists it: without this, steady traffic kept the serverless database awake around the clock (Nov 2026: the Azure SQL
/// free allowance ran out in two days). Queries over it run in memory, exactly as with the seed source.
/// </summary>
internal sealed class CachedExperienceSource(IExperienceSource database, IMemoryCache cache, IConfiguration configuration) : IExperienceSource
{
    private const string Key = "experiences:published";
    private static readonly SemaphoreSlim Loading = new(1, 1);

    public IQueryable<Experience> Published()
    {
        var minutes = configuration.GetValue("Experiences:CacheMinutes", 10);
        if (minutes <= 0)
        {
            return database.Published();
        }

        if (cache.TryGetValue(Key, out List<Experience>? cached) && cached is not null)
        {
            return cached.AsQueryable();
        }

        // One load at a time, so a burst of requests after expiry makes one database query, not one each.
        Loading.Wait();
        try
        {
            if (!cache.TryGetValue(Key, out cached) || cached is null)
            {
                cached = [.. database.Published()];
                cache.Set(Key, cached, TimeSpan.FromMinutes(minutes));
            }

            return cached.AsQueryable();
        }
        finally
        {
            Loading.Release();
        }
    }
}

/// <summary>Used when no connection string is configured, so the API and its tests run without SQL Server.</summary>
internal sealed class SeedExperienceSource : IExperienceSource
{
    private static readonly IReadOnlyList<Experience> All = ExperienceSeedData.Experiences();

    public IQueryable<Experience> Published() => All.Where(e => e.IsPublished).AsQueryable();
}

internal static class QueryableExtensions
{
    /// <summary>ToListAsync for EF queries, plain ToList for in-memory ones.</summary>
    public static async Task<List<T>> ToListSafeAsync<T>(this IQueryable<T> query, CancellationToken ct) =>
        query is IAsyncEnumerable<T> ? await query.ToListAsync(ct) : [.. query];

    public static async Task<int> CountSafeAsync<T>(this IQueryable<T> query, CancellationToken ct) =>
        query is IAsyncEnumerable<T> ? await query.CountAsync(ct) : query.Count();
}
