using Scoutzo.Modules.Availability.Contracts;

namespace Scoutzo.Modules.Availability.Endpoints.Dtos;

// The Availability API's request and response shapes. Business objects never reach the API: the endpoints map
// to and from these (Endpoints/Mappings). Names end in "Dto"; the OpenAPI document drops the suffix.

public sealed record AvailabilityChangeDto(
    Guid ItemId,
    string Title,
    string ProviderId,
    string ProviderName,
    AvailabilityChangeType ChangeType,
    DateOnly EffectiveDate,
    ChangeDateKind DateKind,
    DateTimeOffset ObservedAt);

public sealed record ItemAvailabilityDto(
    Guid ItemId,
    string Country,
    IReadOnlyList<OfferDto> Offers);

public sealed record OfferDto(
    string ProviderId,
    string ProviderName,
    AccessType AccessType,
    decimal? Price,
    string? Currency,
    VideoQuality? Quality,
    string DeepLink,
    DateOnly? AvailableFrom,
    AvailableFromKind AvailableFromKind,
    DateOnly? LeavingOn,
    LeavingKind? LeavingKind,
    string Source,
    DateTimeOffset LastVerifiedAt,
    string? LogoPath = null);

public sealed record ProviderDto(
    string Id,
    string Name,
    string? LogoPath,
    IReadOnlyList<AccessType> AccessTypes);
