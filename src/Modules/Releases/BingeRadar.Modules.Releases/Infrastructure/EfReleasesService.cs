using BingeRadar.Modules.Catalog.Contracts;
using BingeRadar.Modules.Releases.Application;
using BingeRadar.Modules.Releases.Contracts;
using BingeRadar.Modules.Releases.Domain;
using BingeRadar.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace BingeRadar.Modules.Releases.Infrastructure;

/// <summary>
/// Release calendars from the database. Title details come from the Catalog through its public contract,
/// never from its tables.
/// </summary>
internal sealed class EfReleasesService(ReleasesDbContext db, ICatalogQueries catalog, TimeProvider time) : IReleasesService
{
    public async Task<PagedResult<ReleaseCalendarEntry>> GetCalendarAsync(ReleaseCalendarQuery query, CancellationToken cancellationToken)
    {
        var events = db.ReleaseEvents.AsNoTracking()
            .Where(r => r.Country == query.Country && r.ReleaseDate >= query.From && r.ReleaseDate <= query.To);
        if (query.Channel is { } channel)
        {
            events = events.Where(r => r.Channel == channel);
        }

        // One entry per title and channel: its first date in the window for calendars, its latest for "just released".
        var picked = (await events.ToListAsync(cancellationToken))
            .GroupBy(r => (r.ItemId, r.Channel))
            .Select(g => query.Order == ReleaseOrder.Asc ? g.MinBy(r => r.ReleaseDate)! : g.MaxBy(r => r.ReleaseDate)!)
            .ToList();

        var summaries = (await catalog.GetSummariesAsync([.. picked.Select(r => r.ItemId).Distinct()], cancellationToken))
            .ToDictionary(s => s.Id);

        var today = Today();
        var entries = picked
            .Where(r => summaries.ContainsKey(r.ItemId))
            .Select(r => ToEntry(r, summaries[r.ItemId], today))
            .Where(e => query.Language is null || e.OriginalLanguage == query.Language);

        var ordered = (query.Order == ReleaseOrder.Asc
                ? entries.OrderBy(e => e.ReleaseDate)
                : entries.OrderByDescending(e => e.ReleaseDate))
            .ThenBy(e => e.Title, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var page = ordered.Skip((query.Page - 1) * query.PageSize).Take(query.PageSize).ToList();
        return new PagedResult<ReleaseCalendarEntry>(page, query.Page, query.PageSize, ordered.Count);
    }

    public async Task<ItemReleases> GetItemReleasesAsync(Guid itemId, string country, CancellationToken cancellationToken)
    {
        var today = Today();
        var events = await db.ReleaseEvents.AsNoTracking()
            .Where(r => r.ItemId == itemId && r.Country == country)
            .OrderBy(r => r.ReleaseDate)
            .ToListAsync(cancellationToken);

        return new ItemReleases(itemId, country,
        [
            .. events.Select(r => new ItemRelease(r.Channel, r.ReleaseDate, r.ConfidenceOn(today), r.Note, r.Source, r.LastVerifiedAt)),
        ]);
    }

    private DateOnly Today() => DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime);

    private static ReleaseCalendarEntry ToEntry(ReleaseEvent r, CatalogItemSummary item, DateOnly today) => new(
        r.ItemId,
        item.Title,
        item.Kind,
        item.PosterPath,
        item.OriginalLanguage,
        item.VoteAverage,
        r.Country,
        r.Channel,
        ProviderId: null,
        ProviderName: null,
        r.ReleaseDate,
        r.ConfidenceOn(today),
        r.Note,
        r.Source,
        r.LastVerifiedAt);
}
