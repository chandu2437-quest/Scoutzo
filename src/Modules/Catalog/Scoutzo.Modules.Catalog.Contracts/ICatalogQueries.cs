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

    /// <returns>The most popular titles matching the query, most popular first (e.g. movies to plan a night in around).</returns>
    Task<IReadOnlyList<CatalogItemSummary>> GetPopularAsync(PopularTitlesQuery query, CancellationToken cancellationToken);
}

/// <param name="Kind">A content kind code, e.g. <c>movie</c>.</param>
/// <param name="Language">ISO 639-1 original language, or null for any.</param>
/// <param name="Genre">A <c>genre</c> term code, or null for any.</param>
/// <param name="MinRating">Minimum average vote (0–10), or null.</param>
/// <param name="Take">How many (1–50).</param>
public sealed record PopularTitlesQuery(string Kind, string? Language, string? Genre, double? MinRating, int Take);
