using BingeRadar.Modules.Releases.Contracts;
using BingeRadar.Modules.Releases.Domain;
using Microsoft.EntityFrameworkCore;

namespace BingeRadar.Modules.Releases.Infrastructure;

/// <summary>Replaces one source's release events for an item. Duplicate rows from the source are collapsed.</summary>
internal sealed class ReleaseImporter(ReleasesDbContext db, TimeProvider time) : IReleaseImporter
{
    public async Task ReplaceAsync(Guid itemId, string source, IReadOnlyList<ImportedRelease> releases, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        await db.ReleaseEvents.Where(r => r.ItemId == itemId && r.Source == source).ExecuteDeleteAsync(cancellationToken);

        var events = releases
            .Select(r => r with { Country = r.Country.Trim().ToUpperInvariant(), Note = string.IsNullOrWhiteSpace(r.Note) ? null : r.Note.Trim() })
            .DistinctBy(r => (r.Country, r.Channel, r.ReleaseDate, r.Note))
            .Select(r => new ReleaseEvent(itemId, r.Country, r.Channel, r.ReleaseDate, Truncate(r.Note, 256), source, now));

        db.ReleaseEvents.AddRange(events);
        await db.SaveChangesAsync(cancellationToken);
    }

    private static string? Truncate(string? value, int max) => value is { Length: > 0 } v && v.Length > max ? v[..max] : value;
}
