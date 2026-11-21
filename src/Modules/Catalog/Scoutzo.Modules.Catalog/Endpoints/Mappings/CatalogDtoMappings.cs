using Scoutzo.Modules.Catalog.BusinessObjects;
using Scoutzo.Modules.Catalog.Contracts;
using Scoutzo.Modules.Catalog.Endpoints.Dtos;

namespace Scoutzo.Modules.Catalog.Endpoints.Mappings;

/// <summary>Explicit, compiler-checked mappings between the Catalog business objects and API DTOs.</summary>
internal static class CatalogDtoMappings
{
    public static CatalogItemDetailsDto ToDto(this CatalogItemDetails x) => new(
        x.Id,
        x.Kind,
        x.Title,
        x.OriginalTitle,
        x.OriginalLanguage,
        x.ReleaseYear,
        x.PosterPath,
        x.VoteAverage,
        x.Genres,
        x.Overview,
        x.ReleaseDate,
        x.RuntimeMinutes,
        x.BackdropPath,
        x.VoteCount,
        x.ExternalIds,
        [.. x.Terms.Select(i => i.ToDto())],
        x.Attributes);

    public static CatalogItemDetails ToModel(this CatalogItemDetailsDto x) => new(
        x.Id,
        x.Kind,
        x.Title,
        x.OriginalTitle,
        x.OriginalLanguage,
        x.ReleaseYear,
        x.PosterPath,
        x.VoteAverage,
        x.Genres,
        x.Overview,
        x.ReleaseDate,
        x.RuntimeMinutes,
        x.BackdropPath,
        x.VoteCount,
        x.ExternalIds,
        [.. x.Terms.Select(i => i.ToModel())],
        x.Attributes);

    public static CatalogItemTermDto ToDto(this CatalogItemTerm x) => new(
        x.Vocabulary,
        x.Code,
        x.DisplayName,
        x.Source,
        x.Confidence);

    public static CatalogItemTerm ToModel(this CatalogItemTermDto x) => new(
        x.Vocabulary,
        x.Code,
        x.DisplayName,
        x.Source,
        x.Confidence);

    public static ContentKindDto ToDto(this ContentKindItem x) => new(
        x.Code,
        x.DisplayName);

    public static ContentKindItem ToModel(this ContentKindDto x) => new(
        x.Code,
        x.DisplayName);

    public static TaxonomyTermDto ToDto(this TaxonomyTermItem x) => new(
        x.Code,
        x.DisplayName);

    public static TaxonomyTermItem ToModel(this TaxonomyTermDto x) => new(
        x.Code,
        x.DisplayName);

    public static VocabularyDto ToDto(this VocabularyItem x) => new(
        x.Code,
        x.DisplayName,
        x.Description);

    public static VocabularyItem ToModel(this VocabularyDto x) => new(
        x.Code,
        x.DisplayName,
        x.Description);
}
