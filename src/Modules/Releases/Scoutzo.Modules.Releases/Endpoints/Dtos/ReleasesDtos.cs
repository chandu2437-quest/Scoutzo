using Scoutzo.Modules.Releases.Contracts;

namespace Scoutzo.Modules.Releases.Endpoints.Dtos;

// The Releases API's request and response shapes. Business objects never reach the API: the endpoints map
// to and from these (Endpoints/Mappings). Names end in "Dto"; the OpenAPI document drops the suffix.

public sealed record ItemReleaseDto(
    ReleaseChannel Channel,
    DateOnly ReleaseDate,
    ReleaseConfidence Confidence,
    string? Note,
    string Source,
    DateTimeOffset LastVerifiedAt);

public sealed record ItemReleasesDto(
    Guid ItemId,
    string Country,
    IReadOnlyList<ItemReleaseDto> Releases);

public sealed record ReleaseCalendarEntryDto(
    Guid ItemId,
    string Title,
    string Kind,
    string? PosterPath,
    string OriginalLanguage,
    double VoteAverage,
    string Country,
    ReleaseChannel Channel,
    string? ProviderId,
    string? ProviderName,
    DateOnly ReleaseDate,
    ReleaseConfidence Confidence,
    string? Note,
    string Source,
    DateTimeOffset LastVerifiedAt);
