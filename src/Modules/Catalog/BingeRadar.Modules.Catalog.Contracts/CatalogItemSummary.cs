namespace BingeRadar.Modules.Catalog.Contracts;

/// <summary>
/// The compact view of a catalog title used in lists and by other modules (Discovery, Watchlists, ...).
/// </summary>
/// <param name="Kind">Content kind code, e.g. <c>movie</c> or <c>series</c> (kinds are data, see <c>GET /api/catalog/kinds</c>).</param>
/// <param name="OriginalLanguage">ISO 639-1 code, e.g. <c>te</c>, <c>ko</c>, <c>en</c>.</param>
/// <param name="Genres">Term codes from the <c>genre</c> vocabulary, e.g. <c>thriller</c>.</param>
public sealed record CatalogItemSummary(
    Guid Id,
    string Kind,
    string Title,
    string OriginalTitle,
    string OriginalLanguage,
    int? ReleaseYear,
    string? PosterPath,
    double VoteAverage,
    IReadOnlyList<string> Genres);
