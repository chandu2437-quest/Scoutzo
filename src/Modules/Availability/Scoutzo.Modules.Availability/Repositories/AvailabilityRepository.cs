using Scoutzo.Modules.Availability.BusinessObjects;
using Scoutzo.Modules.Availability.DataObjects;
using Scoutzo.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Scoutzo.Modules.Availability.Repositories;

/// <summary>Streaming offers and their history in SQL Server (EF Core).</summary>
internal sealed class AvailabilityRepository(AvailabilityDbContext db) : IAvailabilityRepository
{
    public bool IsPersistent => true;

    public async Task<DateTimeOffset?> GetLastCheckAsync(Guid itemId, string source, CancellationToken cancellationToken) =>
        await db.Checks.AsNoTracking()
            .Where(c => c.ItemId == itemId && c.Source == source)
            .Select(c => (DateTimeOffset?)c.CheckedAt)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task SaveCheckAsync(Guid itemId, string source, IReadOnlyList<FeedOffer> current, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var check = await db.Checks.FirstOrDefaultAsync(c => c.ItemId == itemId && c.Source == source, cancellationToken);
        var firstCheck = check is null;
        if (check is null)
        {
            db.Checks.Add(new AvailabilityCheck(itemId, source, now));
        }
        else
        {
            check.CheckedAt = now;
        }

        var stored = await db.Offers.Where(o => o.ItemId == itemId && o.Source == source).ToListAsync(cancellationToken);
        foreach (var offer in current)
        {
            var row = stored.FirstOrDefault(o => o.Country == offer.Country && o.ProviderId == offer.ProviderId && o.AccessType == offer.AccessType);
            if (row is null)
            {
                row = new AvailabilityOffer(itemId, offer.Country, offer.ProviderId, offer.AccessType, source, firstCheck, now);
                db.Offers.Add(row);
                stored.Add(row);
            }
            else if (row.RemovedAt is not null)
            {
                row.Reappear(now);
            }

            row.ProviderName = offer.ProviderName;
            row.LogoPath = offer.LogoPath;
            row.Link = offer.Link;
            row.DisplayPriority = offer.DisplayPriority;
            row.LastVerifiedAt = now;
        }

        foreach (var gone in stored.Where(o => o.RemovedAt is null && !current.Any(c =>
                     c.Country == o.Country && c.ProviderId == o.ProviderId && c.AccessType == o.AccessType)))
        {
            gone.MarkRemoved(now);
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<OfferRecord>> GetCurrentAsync(Guid itemId, string country, CancellationToken cancellationToken) =>
        [.. (await db.Offers.AsNoTracking()
            .Where(o => o.ItemId == itemId && o.Country == country && o.RemovedAt == null)
            .OrderBy(o => o.DisplayPriority)
            .ToListAsync(cancellationToken)).Select(ToRecord)];

    public async Task<IReadOnlyList<ProviderItem>> GetProvidersAsync(string country, CancellationToken cancellationToken)
    {
        var rows = await db.Offers.AsNoTracking()
            .Where(o => o.Country == country && o.RemovedAt == null)
            .Select(o => new { o.ProviderId, o.ProviderName, o.LogoPath, o.AccessType })
            .Distinct()
            .ToListAsync(cancellationToken);
        return [.. rows.GroupBy(r => r.ProviderId)
            .Select(g => new ProviderItem(g.Key, g.First().ProviderName, g.First().LogoPath, [.. g.Select(r => r.AccessType).Distinct().Order()]))
            .OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase)];
    }

    public async Task<PagedResult<OfferRecord>> GetAddedAsync(string country, DateTimeOffset since, int page, int pageSize, CancellationToken cancellationToken)
    {
        var added = db.Offers.AsNoTracking()
            .Where(o => o.Country == country && o.RemovedAt == null && !o.SeenAtFirstCheck && o.FirstObservedAt >= since);
        var total = await added.CountAsync(cancellationToken);
        var rows = await added.OrderByDescending(o => o.FirstObservedAt).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return new PagedResult<OfferRecord>([.. rows.Select(ToRecord)], page, pageSize, total);
    }

    private static OfferRecord ToRecord(AvailabilityOffer o) =>
        new(o.ItemId, o.Country, o.ProviderId, o.ProviderName, o.LogoPath, o.AccessType, o.Link, o.DisplayPriority, o.Source,
            o.SeenAtFirstCheck, o.FirstObservedAt, o.LastVerifiedAt);
}

/// <summary>Used without a database: nothing is stored, so offers are shown live only and no history or changes exist.</summary>
internal sealed class NoAvailabilityStore : IAvailabilityRepository
{
    public bool IsPersistent => false;

    public Task<DateTimeOffset?> GetLastCheckAsync(Guid itemId, string source, CancellationToken cancellationToken) =>
        Task.FromResult<DateTimeOffset?>(null);

    public Task SaveCheckAsync(Guid itemId, string source, IReadOnlyList<FeedOffer> current, DateTimeOffset now, CancellationToken cancellationToken) =>
        Task.CompletedTask;

    public Task<IReadOnlyList<OfferRecord>> GetCurrentAsync(Guid itemId, string country, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<OfferRecord>>([]);

    public Task<IReadOnlyList<ProviderItem>> GetProvidersAsync(string country, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<ProviderItem>>([]);

    public Task<PagedResult<OfferRecord>> GetAddedAsync(string country, DateTimeOffset since, int page, int pageSize, CancellationToken cancellationToken) =>
        Task.FromResult(new PagedResult<OfferRecord>([], page, pageSize, 0));
}
