using Scoutzo.Modules.Experiences.BusinessObjects;
using Scoutzo.Modules.Experiences.DataObjects;
using Microsoft.EntityFrameworkCore;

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
