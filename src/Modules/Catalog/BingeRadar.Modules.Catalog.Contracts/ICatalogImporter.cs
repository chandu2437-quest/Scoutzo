using System.Text.Json.Nodes;

namespace BingeRadar.Modules.Catalog.Contracts;

/// <summary>
/// Write side of the Catalog used by Ingestion. Upserts are idempotent: importing the same data twice
/// yields <see cref="CatalogImportOutcome.Unchanged"/>.
/// </summary>
public interface ICatalogImporter
{
    Task<CatalogImportResult> UpsertAsync(ImportedCatalogItem item, CancellationToken cancellationToken);
}

/// <summary>A title as delivered by a metadata provider, already mapped to Catalog vocabulary.</summary>
/// <param name="Source">Provider code, e.g. <c>tmdb</c>. Its key in <paramref name="ExternalIds"/> identifies the item.</param>
/// <param name="ExternalIds">Source → value, e.g. <c>tmdb: movie:603</c>, <c>imdb: tt0133093</c>.</param>
/// <param name="Kind">Content kind code (<c>movie</c>, <c>series</c>).</param>
/// <param name="PosterPath">Provider image path, e.g. TMDB's <c>/f89U3ADr1oiB1s9GkdPOEpXUk5H.jpg</c>. Images are not copied.</param>
/// <param name="Genres">Provider genres. They replace this source's previous provider terms; AI and editor terms are kept.</param>
/// <param name="Attributes">Kind-specific fields (e.g. seasons and episodes for a series).</param>
public sealed record ImportedCatalogItem(
    string Source,
    IReadOnlyDictionary<string, string> ExternalIds,
    string Kind,
    string Title,
    string OriginalTitle,
    string OriginalLanguage,
    string? Overview,
    DateOnly? ReleaseDate,
    int? RuntimeMinutes,
    string? PosterPath,
    string? BackdropPath,
    double VoteAverage,
    int VoteCount,
    double Popularity,
    IReadOnlyList<ImportedTerm> Genres,
    JsonObject? Attributes);

/// <param name="Code">Slug within the vocabulary, e.g. <c>science-fiction</c>.</param>
public sealed record ImportedTerm(string Code, string DisplayName);

public enum CatalogImportOutcome
{
    Created,
    Updated,
    Unchanged,
}

public sealed record CatalogImportResult(Guid ItemId, CatalogImportOutcome Outcome);
