using BingeRadar.Modules.Availability.Contracts;

namespace BingeRadar.Modules.Availability.Application;

/// <summary>Where one title can be watched in one country.</summary>
public sealed record ItemAvailability(Guid ItemId, string Country, IReadOnlyList<Offer> Offers);

/// <summary>
/// One way to watch a title: provider × access type (× quality) in a country. Dates come only from data feeds:
/// <paramref name="AvailableFromKind"/> and <paramref name="LeavingKind"/> say how much to trust them.
/// </summary>
/// <param name="Price">Only for rent and buy.</param>
/// <param name="Currency">ISO 4217, e.g. USD, INR. Set when <paramref name="Price"/> is.</param>
/// <param name="DeepLink">Where to watch on the provider's site or app.</param>
/// <param name="Source">The data feed this offer came from, e.g. <c>watchmode</c> (<c>stub</c> in layer 2).</param>
/// <param name="LastVerifiedAt">When the source last confirmed this offer.</param>
public sealed record Offer(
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
    DateTimeOffset LastVerifiedAt);

public sealed record ProviderDto(string Id, string Name, string? LogoPath, IReadOnlyList<AccessType> AccessTypes);

/// <param name="Title">Denormalized for display, so change feeds need no Catalog round trip.</param>
/// <param name="ObservedAt">When we detected the change in the feed.</param>
public sealed record AvailabilityChange(
    Guid ItemId,
    string Title,
    string ProviderId,
    string ProviderName,
    AvailabilityChangeType ChangeType,
    DateOnly EffectiveDate,
    ChangeDateKind DateKind,
    DateTimeOffset ObservedAt);

public sealed record AvailabilityChangeQuery(
    string Country,
    DateOnly? Since,
    AvailabilityChangeType? Type,
    int Page,
    int PageSize);
