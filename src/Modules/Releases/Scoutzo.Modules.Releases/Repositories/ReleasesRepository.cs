using Scoutzo.Modules.Releases.BusinessObjects;
using Scoutzo.Modules.Releases.Contracts;
using Scoutzo.Modules.Releases.DataObjects;
using Microsoft.EntityFrameworkCore;

namespace Scoutzo.Modules.Releases.Repositories;

/// <summary>Release events in SQL Server (EF Core).</summary>
internal sealed class ReleasesRepository(ReleasesDbContext db) : IReleasesRepository
{
    public async Task<IReadOnlyList<ReleaseEventRecord>> FindAsync(
        string country, DateOnly from, DateOnly to, ReleaseChannel? channel, CancellationToken cancellationToken)
    {
        var events = db.ReleaseEvents.AsNoTracking()
            .Where(r => r.Country == country && r.ReleaseDate >= from && r.ReleaseDate <= to);
        if (channel is { } c)
        {
            events = events.Where(r => r.Channel == c);
        }

        return [.. (await events.ToListAsync(cancellationToken)).Select(ToRecord)];
    }

    public async Task<IReadOnlyList<ReleaseEventRecord>> GetForItemAsync(Guid itemId, string country, CancellationToken cancellationToken) =>
        [.. (await db.ReleaseEvents.AsNoTracking()
            .Where(r => r.ItemId == itemId && r.Country == country)
            .OrderBy(r => r.ReleaseDate)
            .ToListAsync(cancellationToken)).Select(ToRecord)];

    public async Task ReplaceForSourceAsync(Guid itemId, string source, IReadOnlyList<ReleaseEventRecord> events, CancellationToken cancellationToken)
    {
        await db.ReleaseEvents.Where(r => r.ItemId == itemId && r.Source == source).ExecuteDeleteAsync(cancellationToken);
        db.ReleaseEvents.AddRange(events.Select(e =>
            new ReleaseEvent(e.ItemId, e.Country, e.Channel, e.ReleaseDate, e.Note, e.Source, e.LastVerifiedAt)));
        await db.SaveChangesAsync(cancellationToken);
    }

    private static ReleaseEventRecord ToRecord(ReleaseEvent r) =>
        new(r.ItemId, r.Country, r.Channel, r.ReleaseDate, r.Note, r.Source, r.LastVerifiedAt);
}

/// <summary>
/// Used when no database is configured. Release dates must come from a data source, so this never invents any: reads are
/// empty and writes are refused.
/// </summary>
internal sealed class EmptyReleasesRepository : IReleasesRepository
{
    public Task<IReadOnlyList<ReleaseEventRecord>> FindAsync(
        string country, DateOnly from, DateOnly to, ReleaseChannel? channel, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<ReleaseEventRecord>>([]);

    public Task<IReadOnlyList<ReleaseEventRecord>> GetForItemAsync(Guid itemId, string country, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<ReleaseEventRecord>>([]);

    public Task ReplaceForSourceAsync(Guid itemId, string source, IReadOnlyList<ReleaseEventRecord> events, CancellationToken cancellationToken) =>
        throw new InvalidOperationException("Release events can't be saved without a database (ConnectionStrings:Scoutzo).");
}
