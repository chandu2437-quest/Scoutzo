using Scoutzo.Modules.Availability.BusinessObjects;
using Scoutzo.Modules.Availability.Contracts;
using Scoutzo.Modules.Availability.Endpoints.Dtos;

namespace Scoutzo.Modules.Availability.Endpoints.Mappings;

/// <summary>Explicit, compiler-checked mappings between the Availability business objects and API DTOs.</summary>
internal static class AvailabilityDtoMappings
{
    public static AvailabilityChangeDto ToDto(this AvailabilityChange x) => new(
        x.ItemId,
        x.Title,
        x.ProviderId,
        x.ProviderName,
        x.ChangeType,
        x.EffectiveDate,
        x.DateKind,
        x.ObservedAt);

    public static AvailabilityChange ToModel(this AvailabilityChangeDto x) => new(
        x.ItemId,
        x.Title,
        x.ProviderId,
        x.ProviderName,
        x.ChangeType,
        x.EffectiveDate,
        x.DateKind,
        x.ObservedAt);

    public static ItemAvailabilityDto ToDto(this ItemAvailability x) => new(
        x.ItemId,
        x.Country,
        [.. x.Offers.Select(i => i.ToDto())]);

    public static ItemAvailability ToModel(this ItemAvailabilityDto x) => new(
        x.ItemId,
        x.Country,
        [.. x.Offers.Select(i => i.ToModel())]);

    public static OfferDto ToDto(this Offer x) => new(
        x.ProviderId,
        x.ProviderName,
        x.AccessType,
        x.Price,
        x.Currency,
        x.Quality,
        x.DeepLink,
        x.AvailableFrom,
        x.AvailableFromKind,
        x.LeavingOn,
        x.LeavingKind,
        x.Source,
        x.LastVerifiedAt,
        x.LogoPath);

    public static Offer ToModel(this OfferDto x) => new(
        x.ProviderId,
        x.ProviderName,
        x.AccessType,
        x.Price,
        x.Currency,
        x.Quality,
        x.DeepLink,
        x.AvailableFrom,
        x.AvailableFromKind,
        x.LeavingOn,
        x.LeavingKind,
        x.Source,
        x.LastVerifiedAt,
        x.LogoPath);

    public static ProviderDto ToDto(this ProviderItem x) => new(
        x.Id,
        x.Name,
        x.LogoPath,
        x.AccessTypes);

    public static ProviderItem ToModel(this ProviderDto x) => new(
        x.Id,
        x.Name,
        x.LogoPath,
        x.AccessTypes);
}
