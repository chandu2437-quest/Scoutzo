using Scoutzo.Modules.Releases.BusinessObjects;
using Scoutzo.Modules.Releases.Contracts;
using Scoutzo.Modules.Releases.Endpoints.Dtos;

namespace Scoutzo.Modules.Releases.Endpoints.Mappings;

/// <summary>Explicit, compiler-checked mappings between the Releases business objects and API DTOs.</summary>
internal static class ReleasesDtoMappings
{
    public static ItemReleaseDto ToDto(this ItemRelease x) => new(
        x.Channel,
        x.ReleaseDate,
        x.Confidence,
        x.Note,
        x.Source,
        x.LastVerifiedAt);

    public static ItemRelease ToModel(this ItemReleaseDto x) => new(
        x.Channel,
        x.ReleaseDate,
        x.Confidence,
        x.Note,
        x.Source,
        x.LastVerifiedAt);

    public static ItemReleasesDto ToDto(this ItemReleases x) => new(
        x.ItemId,
        x.Country,
        [.. x.Releases.Select(i => i.ToDto())]);

    public static ItemReleases ToModel(this ItemReleasesDto x) => new(
        x.ItemId,
        x.Country,
        [.. x.Releases.Select(i => i.ToModel())]);

    public static ReleaseCalendarEntryDto ToDto(this ReleaseCalendarEntry x) => new(
        x.ItemId,
        x.Title,
        x.Kind,
        x.PosterPath,
        x.OriginalLanguage,
        x.VoteAverage,
        x.Country,
        x.Channel,
        x.ProviderId,
        x.ProviderName,
        x.ReleaseDate,
        x.Confidence,
        x.Note,
        x.Source,
        x.LastVerifiedAt);

    public static ReleaseCalendarEntry ToModel(this ReleaseCalendarEntryDto x) => new(
        x.ItemId,
        x.Title,
        x.Kind,
        x.PosterPath,
        x.OriginalLanguage,
        x.VoteAverage,
        x.Country,
        x.Channel,
        x.ProviderId,
        x.ProviderName,
        x.ReleaseDate,
        x.Confidence,
        x.Note,
        x.Source,
        x.LastVerifiedAt);
}
