using System.Text.Json.Nodes;
using Scoutzo.Modules.Catalog.Contracts;

namespace Scoutzo.Modules.Catalog.BusinessObjects;

public enum CatalogSort
{
    Popularity,
    Rating,
    Newest,
    Title,
}

/// <summary>Filters for listing catalog items. All filters are optional and combine with AND.</summary>
public sealed record CatalogItemQuery(
    string? Q,
    string? Kind,
    string? Language,
    string? Genre,
    int? YearFrom,
    int? YearTo,
    DateOnly? ReleasedFrom,
    DateOnly? ReleasedTo,
    double? MinRating,
    CatalogSort Sort,
    int Page,
    int PageSize);

/// <param name="Confidence">0..1. Provider and editor terms are 1.0; AI terms carry the model's confidence.</param>
public sealed record CatalogItemTerm(
    string Vocabulary,
    string Code,
    string DisplayName,
    TermSource Source,
    double Confidence);

/// <param name="ExternalIds">Source → value, e.g. <c>tmdb: movie:603</c>, <c>imdb: tt0133093</c>.</param>
/// <param name="Attributes">Kind-specific fields (e.g. seasons and episodes for a series). Null when there are none.</param>
public sealed record CatalogItemDetails(
    Guid Id,
    string Kind,
    string Title,
    string OriginalTitle,
    string OriginalLanguage,
    int? ReleaseYear,
    string? PosterPath,
    double VoteAverage,
    IReadOnlyList<string> Genres,
    string? Overview,
    DateOnly? ReleaseDate,
    int? RuntimeMinutes,
    string? BackdropPath,
    int VoteCount,
    IReadOnlyDictionary<string, string> ExternalIds,
    IReadOnlyList<CatalogItemTerm> Terms,
    JsonObject? Attributes);

public sealed record ContentKindItem(string Code, string DisplayName);

public sealed record VocabularyItem(string Code, string DisplayName, string Description);

public sealed record TaxonomyTermItem(string Code, string DisplayName);
