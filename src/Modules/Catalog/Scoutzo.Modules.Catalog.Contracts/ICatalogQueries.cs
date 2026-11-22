namespace Scoutzo.Modules.Catalog.Contracts;

/// <summary>Read side of the Catalog for other modules (Discovery, Watchlists, Availability, ...).</summary>
public interface ICatalogQueries
{
    /// <returns>The catalog id, or null when no item carries that external id.</returns>
    Task<Guid?> FindIdByExternalIdAsync(string source, string value, CancellationToken cancellationToken);

    /// <returns>The item's external id from <paramref name="source"/> (e.g. "tmdb" → "movie:603"), or null.</returns>
    Task<string?> GetExternalIdAsync(Guid itemId, string source, CancellationToken cancellationToken);

    /// <returns>Summaries for the ids that exist, in no particular order. Unknown ids are skipped.</returns>
    Task<IReadOnlyList<CatalogItemSummary>> GetSummariesAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);
}
