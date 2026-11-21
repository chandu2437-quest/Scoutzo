using Scoutzo.Modules.Collections.BusinessObjects;
using Scoutzo.Modules.Collections.Contracts;
using Scoutzo.Modules.Collections.Endpoints.Dtos;
using Scoutzo.SharedKernel;

namespace Scoutzo.Modules.Collections.Endpoints.Mappings;

/// <summary>Explicit, compiler-checked mappings between the Collections business objects and API DTOs.</summary>
internal static class CollectionsDtoMappings
{
    public static CollectionDetailsDto ToDto(this CollectionDetails x) => new(
        x.Collection.ToDto(),
        new PagedResult<SavedItemDto>([.. x.Items.Items.Select(i => i.ToDto())], x.Items.Page, x.Items.PageSize, x.Items.TotalCount));

    public static CollectionDetails ToModel(this CollectionDetailsDto x) => new(
        x.Collection.ToModel(),
        new PagedResult<SavedItem>([.. x.Items.Items.Select(i => i.ToModel())], x.Items.Page, x.Items.PageSize, x.Items.TotalCount));

    public static CollectionMembershipDto ToDto(this CollectionMembership x) => new(
        x.Id,
        x.Name,
        x.IsDefault,
        x.Contains);

    public static CollectionMembership ToModel(this CollectionMembershipDto x) => new(
        x.Id,
        x.Name,
        x.IsDefault,
        x.Contains);

    public static CollectionSummaryDto ToDto(this CollectionSummary x) => new(
        x.Id,
        x.Name,
        x.IsDefault,
        x.ItemCount,
        x.PreviewPosters,
        x.CreatedAt,
        x.UpdatedAt);

    public static CollectionSummary ToModel(this CollectionSummaryDto x) => new(
        x.Id,
        x.Name,
        x.IsDefault,
        x.ItemCount,
        x.PreviewPosters,
        x.CreatedAt,
        x.UpdatedAt);

    public static SavedItemDto ToDto(this SavedItem x) => new(
        x.ItemType,
        x.ItemId,
        x.AddedAt,
        x.Available,
        x.Title,
        x.Kind,
        x.PosterPath,
        x.ReleaseYear,
        x.OriginalLanguage,
        x.VoteAverage,
        x.Summary);

    public static SavedItem ToModel(this SavedItemDto x) => new(
        x.ItemType,
        x.ItemId,
        x.AddedAt,
        x.Available,
        x.Title,
        x.Kind,
        x.PosterPath,
        x.ReleaseYear,
        x.OriginalLanguage,
        x.VoteAverage,
        x.Summary);
}
