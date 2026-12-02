using Scoutzo.BuildingBlocks.Persistence;
using Scoutzo.Modules.Catalog.Contracts;
using Scoutzo.Modules.Releases.BusinessObjects;
using Scoutzo.Modules.Releases.Contracts;
using Scoutzo.Modules.Releases.Repositories;
using Scoutzo.SharedKernel;

namespace Scoutzo.Modules.Releases.Managers;

/// <summary>
/// Release calendars and per-title releases, and importing a source's releases (<see cref="IReleaseImporter"/>).
/// Title details come from the Catalog through its public contract, never from its tables.
/// </summary>
internal sealed class ReleasesManager(IReleasesRepository releases, ICatalogQueries catalog, TimeProvider time, IDurableCache durable) : IReleaseImporter
{
    /// <summary>A calendar is the same for everyone and changes only with an import: kept this long where a durable cache is configured.</summary>
    private static readonly TimeSpan CalendarValidFor = TimeSpan.FromHours(6);

    public Task<PagedResult<ReleaseCalendarEntry>> GetCalendarAsync(ReleaseCalendarQuery query, CancellationToken cancellationToken) =>
        durable.GetOrCreateAsync($"release-calendar|{query}", CalendarValidFor, ct => LoadCalendarAsync(query, ct), cancellationToken);

    private async Task<PagedResult<ReleaseCalendarEntry>> LoadCalendarAsync(ReleaseCalendarQuery query, CancellationToken cancellationToken)
    {
        var events = await releases.FindAsync(query.Country, query.From, query.To, query.Channel, cancellationToken);
        if (events.Count == 0)
        {
            return new PagedResult<ReleaseCalendarEntry>([], query.Page, query.PageSize, 0);
        }

        // One entry per title and channel: its first date in the window for calendars, its latest for "just released".
        var picked = events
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

    /// <summary>One title's releases in a country: kept like the calendar (title pages ask for them).</summary>
    public Task<ItemReleases> GetItemReleasesAsync(Guid itemId, string country, CancellationToken cancellationToken) =>
        durable.GetOrCreateAsync($"release-item|{itemId:N}|{country}", CalendarValidFor, ct => LoadItemReleasesAsync(itemId, country, ct), cancellationToken);

    private async Task<ItemReleases> LoadItemReleasesAsync(Guid itemId, string country, CancellationToken cancellationToken)
    {
        var today = Today();
        var events = await releases.GetForItemAsync(itemId, country, cancellationToken);
        return new ItemReleases(itemId, country,
        [
            .. events.Select(r => new ItemRelease(r.Channel, r.ReleaseDate, ConfidenceOn(r.ReleaseDate, today), r.Note, r.Source, r.LastVerifiedAt)),
        ]);
    }

    /// <summary>Replaces one source's release events for an item. Duplicate rows from the source are collapsed.</summary>
    public Task ReplaceAsync(Guid itemId, string source, IReadOnlyList<ImportedRelease> imported, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var events = imported
            .Select(r => r with { Country = r.Country.Trim().ToUpperInvariant(), Note = string.IsNullOrWhiteSpace(r.Note) ? null : r.Note.Trim() })
            .DistinctBy(r => (r.Country, r.Channel, r.ReleaseDate, r.Note))
            .Select(r => new ReleaseEventRecord(itemId, r.Country, r.Channel, r.ReleaseDate, Truncate(r.Note, 256), source, now))
            .ToList();
        return releases.ReplaceForSourceAsync(itemId, source, events, cancellationToken);
    }

    /// <summary>A date that has passed is confirmed; a future one may still move.</summary>
    internal static ReleaseConfidence ConfidenceOn(DateOnly releaseDate, DateOnly today) =>
        releaseDate <= today ? ReleaseConfidence.Confirmed : ReleaseConfidence.Tentative;

    private DateOnly Today() => DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime);

    private static string? Truncate(string? value, int max) => value is { Length: > 0 } v && v.Length > max ? v[..max] : value;

    private static ReleaseCalendarEntry ToEntry(ReleaseEventRecord r, CatalogItemSummary item, DateOnly today) => new(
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
        ConfidenceOn(r.ReleaseDate, today),
        r.Note,
        r.Source,
        r.LastVerifiedAt);
}
