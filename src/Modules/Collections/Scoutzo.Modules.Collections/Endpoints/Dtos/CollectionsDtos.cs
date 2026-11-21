using Scoutzo.Modules.Collections.Contracts;
using Scoutzo.SharedKernel;

namespace Scoutzo.Modules.Collections.Endpoints.Dtos;

// The Collections API's request and response shapes. Business objects never reach the API: the endpoints map
// to and from these (Endpoints/Mappings). Names end in "Dto"; the OpenAPI document drops the suffix.

public sealed record CollectionDetailsDto(
    CollectionSummaryDto Collection,
    PagedResult<SavedItemDto> Items);

public sealed record CollectionMembershipDto(
    Guid Id,
    string Name,
    bool IsDefault,
    bool Contains);

public sealed record CollectionSummaryDto(
    Guid Id,
    string Name,
    bool IsDefault,
    int ItemCount,
    IReadOnlyList<string> PreviewPosters,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record SavedItemDto(
    SavedItemType ItemType,
    Guid ItemId,
    DateTimeOffset AddedAt,
    bool Available,
    string? Title,
    string? Kind,
    string? PosterPath,
    int? ReleaseYear,
    string? OriginalLanguage,
    double? VoteAverage,
    string? Summary);
