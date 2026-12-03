using Scoutzo.Modules.Ingestion.BusinessObjects;
using Scoutzo.Modules.Ingestion.Endpoints.Dtos;

namespace Scoutzo.Modules.Ingestion.Endpoints.Mappings;

/// <summary>Explicit, compiler-checked mappings between the Ingestion business objects and API DTOs.</summary>
internal static class IngestionDtoMappings
{
    public static TmdbDiscoverRequestDto ToDto(this TmdbDiscoverRequest x) => new(
        (TmdbMediaTypeDto?)x.MediaType,
        x.OriginalLanguage,
        x.ReleasedFrom,
        x.ReleasedTo,
        x.Pages);

    public static TmdbDiscoverRequest ToModel(this TmdbDiscoverRequestDto x) => new(
        (TmdbMediaType?)x.MediaType,
        x.OriginalLanguage,
        x.ReleasedFrom,
        x.ReleasedTo,
        x.Pages);

    public static TmdbDiscoverResultDto ToDto(this TmdbDiscoverResult x) => new(
        (TmdbMediaTypeDto)x.MediaType,
        x.PagesFetched,
        x.TotalResults,
        x.Created,
        x.Updated,
        x.Unchanged,
        x.NotFound,
        x.Failed,
        [.. x.Outcomes.Select(i => i.ToDto())]);

    public static TmdbDiscoverResult ToModel(this TmdbDiscoverResultDto x) => new(
        (TmdbMediaType)x.MediaType,
        x.PagesFetched,
        x.TotalResults,
        x.Created,
        x.Updated,
        x.Unchanged,
        x.NotFound,
        x.Failed,
        [.. x.Outcomes.Select(i => i.ToModel())]);

    public static TmdbImportResultDto ToDto(this TmdbImportResult x) => new(
        x.TmdbId,
        (TmdbMediaTypeDto)x.MediaType,
        x.CatalogItemId,
        (TmdbImportStatusDto)x.Status);

    public static TmdbImportResult ToModel(this TmdbImportResultDto x) => new(
        x.TmdbId,
        (TmdbMediaType)x.MediaType,
        x.CatalogItemId,
        (TmdbImportStatus)x.Status);

    public static TmdbTheatricalRequestDto ToDto(this TmdbTheatricalRequest x) => new(
        x.Country,
        x.Pages);

    public static TmdbTheatricalRequest ToModel(this TmdbTheatricalRequestDto x) => new(
        x.Country,
        x.Pages);

    public static TmdbStreamingRequestDto ToDto(this TmdbStreamingRequest x) => new(
        x.Country,
        x.Pages);

    public static TmdbStreamingRequest ToModel(this TmdbStreamingRequestDto x) => new(
        x.Country,
        x.Pages);
}
