
namespace Scoutzo.Modules.Ingestion.Endpoints.Dtos;

// The Ingestion API's request and response shapes. Business objects never reach the API: the endpoints map
// to and from these (Endpoints/Mappings). Names end in "Dto"; the OpenAPI document drops the suffix.

public sealed record TmdbDiscoverRequestDto(
    TmdbMediaTypeDto? MediaType,
    string? OriginalLanguage,
    DateOnly? ReleasedFrom,
    DateOnly? ReleasedTo,
    int Pages = 1);

public sealed record TmdbDiscoverResultDto(
    TmdbMediaTypeDto MediaType,
    int PagesFetched,
    int TotalResults,
    int Created,
    int Updated,
    int Unchanged,
    int NotFound,
    int Failed,
    IReadOnlyList<TmdbImportResultDto> Outcomes);

public sealed record TmdbImportResultDto(
    int TmdbId,
    TmdbMediaTypeDto MediaType,
    Guid? CatalogItemId,
    TmdbImportStatusDto Status);

public enum TmdbImportStatusDto
{
    Created = 0,
    Updated = 1,
    Unchanged = 2,
    NotFound = 3,
    Failed = 4,
}

public enum TmdbMediaTypeDto
{
    Movie = 0,
    Tv = 1,
}

public sealed record TmdbTheatricalRequestDto(
    string? Country,
    int Pages = 2);

/// <param name="Country">ISO 3166-1 alpha-2 market, e.g. <c>IN</c>.</param>
/// <param name="Pages">Pages of each list (upcoming and recent digital releases in the country, 20 titles per page, most popular first), 1..10.</param>
public sealed record TmdbStreamingRequestDto(
    string? Country,
    int Pages = 3);
