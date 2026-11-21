using Scoutzo.Modules.Catalog.Contracts;

namespace Scoutzo.Modules.Catalog.Endpoints.Dtos;

// The Catalog API's request and response shapes. Business objects never reach the API: the endpoints map
// to and from these (Endpoints/Mappings). Names end in "Dto"; the OpenAPI document drops the suffix.

public sealed record CatalogItemDetailsDto(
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
    IReadOnlyList<CatalogItemTermDto> Terms,
    System.Text.Json.Nodes.JsonObject? Attributes);

public sealed record CatalogItemTermDto(
    string Vocabulary,
    string Code,
    string DisplayName,
    TermSource Source,
    double Confidence);

public sealed record ContentKindDto(
    string Code,
    string DisplayName);

public sealed record TaxonomyTermDto(
    string Code,
    string DisplayName);

public sealed record VocabularyDto(
    string Code,
    string DisplayName,
    string Description);
