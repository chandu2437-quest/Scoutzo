using Scoutzo.Modules.Discovery.BusinessObjects;
using Scoutzo.Modules.Discovery.Endpoints.Dtos;
using Scoutzo.Modules.Experiences.Contracts;
using Scoutzo.Modules.Ingestion.Contracts;

namespace Scoutzo.Modules.Discovery.Endpoints.Mappings;

/// <summary>Explicit, compiler-checked mappings between the Discovery business objects and API DTOs.</summary>
internal static class DiscoveryDtoMappings
{
    public static CombinationOptionDto ToDto(this CombinationOption x) => new(
        [.. x.Stops.Select(i => i.ToDto())]);

    public static CombinationOption ToModel(this CombinationOptionDto x) => new(
        [.. x.Stops.Select(i => i.ToModel())]);

    public static CombinationRequestDto ToDto(this CombinationRequest x) => new(
        x.ExperienceId,
        x.Country,
        x.City,
        x.Area,
        x.Latitude,
        x.Longitude,
        x.StartTime,
        x.Options,
        x.Cuisine);

    public static CombinationRequest ToModel(this CombinationRequestDto x) => new(
        x.ExperienceId,
        x.Country,
        x.City,
        x.Area,
        x.Latitude,
        x.Longitude,
        x.StartTime,
        x.Options,
        x.Cuisine);

    public static CombinationResponseDto ToDto(this CombinationResponse x) => new(
        x.Available,
        x.Provider,
        x.Near,
        x.Steps,
        [.. x.Options.Select(i => i.ToDto())],
        x.Notes);

    public static CombinationResponse ToModel(this CombinationResponseDto x) => new(
        x.Available,
        x.Provider,
        x.Near,
        x.Steps,
        [.. x.Options.Select(i => i.ToModel())],
        x.Notes);

    public static CombinationStopDto ToDto(this CombinationStop x) => new(
        x.Label,
        x.Place.ToDto(),
        x.StartsAt,
        x.EndsAt,
        x.TravelFromPrevious?.ToDto(),
        x.TimeNote);

    public static CombinationStop ToModel(this CombinationStopDto x) => new(
        x.Label,
        x.Place.ToModel(),
        x.StartsAt,
        x.EndsAt,
        x.TravelFromPrevious?.ToModel(),
        x.TimeNote);

    public static HomePlacesRequestDto ToDto(this HomePlacesRequest x) => new(
        (HomePlacesKindDto?)x.Kind,
        x.Country,
        x.City,
        x.Latitude,
        x.Longitude,
        x.TimeZone);

    public static HomePlacesRequest ToModel(this HomePlacesRequestDto x) => new(
        (HomePlacesKind?)x.Kind,
        x.Country,
        x.City,
        x.Latitude,
        x.Longitude,
        x.TimeZone);

    public static HomePlacesResponseDto ToDto(this HomePlacesResponse x) => new(
        x.Available,
        x.Provider,
        x.Title,
        x.Query,
        x.Near,
        [.. x.Places.Select(i => i.ToDto())],
        x.Reasons,
        x.Note,
        x.Tag);

    public static HomePlacesResponse ToModel(this HomePlacesResponseDto x) => new(
        x.Available,
        x.Provider,
        x.Title,
        x.Query,
        x.Near,
        [.. x.Places.Select(i => i.ToModel())],
        x.Reasons,
        x.Note,
        x.Tag);

    public static NearbyPlaceDto ToDto(this NearbyPlace x) => new(
        x.Place,
        x.DistanceMeters);

    public static NearbyPlace ToModel(this NearbyPlaceDto x) => new(
        x.Place,
        x.DistanceMeters);

    public static NearbyPlacesRequestDto ToDto(this NearbyPlacesRequest x) => new(
        x.ExperienceId,
        x.Country,
        x.City,
        x.Latitude,
        x.Longitude,
        x.Limit,
        x.Area,
        x.OpenNow,
        x.MinRating,
        x.MaxPriceLevel,
        x.MaxDistanceMeters,
        x.Cuisine,
        x.Step);

    public static NearbyPlacesRequest ToModel(this NearbyPlacesRequestDto x) => new(
        x.ExperienceId,
        x.Country,
        x.City,
        x.Latitude,
        x.Longitude,
        x.Limit,
        x.Area,
        x.OpenNow,
        x.MinRating,
        x.MaxPriceLevel,
        x.MaxDistanceMeters,
        x.Cuisine,
        x.Step);

    public static NearbyPlacesResponseDto ToDto(this NearbyPlacesResponse x) => new(
        x.Available,
        x.Provider,
        x.Query,
        x.Near,
        [.. x.Places.Select(i => i.ToDto())],
        x.Note);

    public static NearbyPlacesResponse ToModel(this NearbyPlacesResponseDto x) => new(
        x.Available,
        x.Provider,
        x.Query,
        x.Near,
        [.. x.Places.Select(i => i.ToModel())],
        x.Note);

    public static PlaceExtrasRequestDto ToDto(this PlaceExtrasRequest x) => new(
        x.PlaceId);

    public static PlaceExtrasRequest ToModel(this PlaceExtrasRequestDto x) => new(
        x.PlaceId);

    public static PlacePhotoResponseDto ToDto(this PlacePhotoResponse x) => new(
        x.Uri);

    public static PlacePhotoResponse ToModel(this PlacePhotoResponseDto x) => new(
        x.Uri);

    public static PlacesStatusDto ToDto(this PlacesStatus x) => new(
        x.Available,
        x.Provider,
        x.Note);

    public static PlacesStatus ToModel(this PlacesStatusDto x) => new(
        x.Available,
        x.Provider,
        x.Note);

    public static RecommendationDto ToDto(this Recommendation x) => new(
        x.Experience,
        x.Score,
        x.MatchReasons,
        x.IsSaved);

    public static Recommendation ToModel(this RecommendationDto x) => new(
        x.Experience,
        x.Score,
        x.MatchReasons,
        x.IsSaved);

    public static RecommendRequestDto ToDto(this RecommendRequest x) => new(
        x.Occasion,
        x.Country,
        x.TimeZone,
        x.Setting,
        x.GoodFor,
        x.MaxCost,
        x.MaxMinutes,
        x.Interests,
        x.Limit);

    public static RecommendRequest ToModel(this RecommendRequestDto x) => new(
        x.Occasion,
        x.Country,
        x.TimeZone,
        x.Setting,
        x.GoodFor,
        x.MaxCost,
        x.MaxMinutes,
        x.Interests,
        x.Limit);

    public static RecommendResponseDto ToDto(this RecommendResponse x) => new(
        x.Criteria.ToDto(),
        x.Assumptions,
        [.. x.Results.Select(i => i.ToDto())],
        x.ExcludedCount,
        x.Places.ToDto());

    public static RecommendResponse ToModel(this RecommendResponseDto x) => new(
        x.Criteria.ToModel(),
        x.Assumptions,
        [.. x.Results.Select(i => i.ToModel())],
        x.ExcludedCount,
        x.Places.ToModel());

    public static ResolvedCriteriaDto ToDto(this ResolvedCriteria x) => new(
        x.Occasion,
        x.Country,
        x.TimeZone,
        x.TimeZoneFromBrowser,
        x.LocalTime,
        x.Setting,
        x.GoodFor,
        x.MaxCost,
        x.MaxMinutes,
        x.Interests);

    public static ResolvedCriteria ToModel(this ResolvedCriteriaDto x) => new(
        x.Occasion,
        x.Country,
        x.TimeZone,
        x.TimeZoneFromBrowser,
        x.LocalTime,
        x.Setting,
        x.GoodFor,
        x.MaxCost,
        x.MaxMinutes,
        x.Interests);

    public static TravelLegDto ToDto(this TravelLeg x) => new(
        x.DistanceMeters,
        x.Minutes,
        x.Mode);

    public static TravelLeg ToModel(this TravelLegDto x) => new(
        x.DistanceMeters,
        x.Minutes,
        x.Mode);

    public static BrowsePlacesRequest ToModel(this BrowsePlacesRequestDto x) => new(
        (PlacesCategory?)x.Category,
        x.Kind,
        x.Country,
        x.City,
        x.Area,
        x.Latitude,
        x.Longitude,
        x.TimeZone,
        x.Query,
        x.RadiusKm,
        x.Cursor);

    public static BrowsePlacesResponseDto ToDto(this BrowsePlacesResponse x) => new(
        x.Available,
        x.Provider,
        x.Title,
        x.Kind,
        x.Query,
        x.Near,
        [.. x.Places.Select(i => i.ToDto())],
        x.Note,
        x.NextCursor,
        x.RadiusKm);

    public static PlaceKindsResponseDto ToDto(this PlaceKindsResponse x) => new(
        [.. x.Cuisines.Select(c => new PlaceKindOptionDto(c.Code, c.Name))],
        [.. x.Activities.Select(a => new PlaceKindOptionDto(a.Code, a.Name))]);

    public static LiveDataCoverageDto ToDto(this LiveDataCoverage x) => new(
        x.Country,
        [.. x.Capabilities.Select(c => new LiveDataSupportDto(c.Capability, c.Supported, c.ProviderName, c.Attribution))]);

    public static ShowtimesRequest ToModel(this ShowtimesRequestDto x) => new(
        x.ItemId, x.Country, x.City, x.Latitude, x.Longitude, x.Date, x.TimeZone);

    public static ShowtimesResponseDto ToDto(this ShowtimesResponse x) => new(
        x.Supported,
        x.Provider,
        x.Attribution,
        x.IsTestData,
        x.Date,
        x.Near,
        x.FilmId,
        [.. x.Cinemas.Select(c => new ShowtimeCinemaDto(c.Id, c.Name, c.Address, c.DistanceMeters,
            [.. c.Formats.Select(f => new ShowtimeFormatDto(f.Name, [.. f.Times.Select(t => new ShowtimeSlotDto(t.Start, t.End))]))]))],
        x.Note,
        x.CheckedAt,
        x.SearchLatitude,
        x.SearchLongitude);

    public static BookingLinkRequest ToModel(this BookingLinkRequestDto x) => new(
        x.Country, x.FilmId, x.CinemaId, x.Date, x.Start, x.Latitude, x.Longitude);

    public static BookingLinkResponseDto ToDto(this BookingLinkResponse x) => new(x.Url, x.Provider, x.CheckedAt, x.Note);

    public static NowShowingRequest ToModel(this NowShowingRequestDto x) => new(x.Country, x.City, x.Latitude, x.Longitude);

    public static NowShowingResponseDto ToDto(this NowShowingResponse x) => new(
        x.Supported,
        x.Provider,
        x.Attribution,
        x.IsTestData,
        x.Near,
        [.. x.Titles.Select(t => new NowShowingTitleDto(t.Id, t.Kind, t.Title, t.OriginalTitle, t.OriginalLanguage, t.ReleaseYear,
            t.PosterPath, t.VoteAverage, t.Genres))],
        x.CheckedAt,
        x.Note);

    public static ContextRequest ToModel(this ContextRequestDto x) => new(x.Country, x.Region, x.City, x.Latitude, x.Longitude, x.TimeZone);

    public static ExperienceContextDto ToDto(this ExperienceContext x) => new(
        x.Country,
        x.Region,
        x.City,
        x.CityId,
        x.Latitude,
        x.Longitude,
        x.LocationSource switch
        {
            LocationSource.Position => LocationSourceDto.Position,
            LocationSource.City => LocationSourceDto.City,
            _ => LocationSourceDto.None,
        },
        x.TimeZone,
        x.TimeZoneSource switch
        {
            TimeZoneSource.Browser => TimeZoneSourceDto.Browser,
            TimeZoneSource.Location => TimeZoneSourceDto.Location,
            TimeZoneSource.Region => TimeZoneSourceDto.Region,
            _ => TimeZoneSourceDto.Country,
        },
        x.LocalDate,
        x.LocalTime,
        x.UtcOffsetMinutes,
        x.Currency,
        x.DistanceUnit,
        x.Near);

    public static WeatherNowDto ToDto(this WeatherNow x) => new(
        x.Supported,
        x.Provider,
        x.Attribution,
        x.Near,
        x.TemperatureC,
        x.Condition,
        x.IsDay,
        x.ChanceOfRainNext6Hours,
        x.RainFrom,
        x.HighC,
        x.LowC,
        x.Sunset,
        x.AirQualityIndex,
        [.. x.Warnings.Select(w => new WeatherWarningDto(w.Event, w.Headline, w.Severity, w.Urgency, w.Ends, w.Instruction, w.Description))],
        x.Advice,
        x.CheckedAt,
        x.Note);

    public static GenerateRequest ToModel(this GenerateRequestDto x) => new(
        x.TemplateSlug, x.Country, x.Region, x.City, x.Latitude, x.Longitude, x.TimeZone, x.Date, x.Start, x.End,
        x.PartySize, x.Budget, x.Mode, x.Cuisine, x.TitleId, x.Language, x.Genre);

    public static CandidateStatusDto ToDto(this CandidateStatus x) => x switch
    {
        CandidateStatus.Ready => CandidateStatusDto.Ready,
        CandidateStatus.Partial => CandidateStatusDto.Partial,
        _ => CandidateStatusDto.IdeaOnly,
    };

    public static GenerateResponseDto ToDto(this GenerateResponse x) => new(
        x.Context.ToDto(),
        x.TemplateSlug,
        x.TemplateVersion,
        x.TemplateName,
        x.Status.ToDto(),
        [.. x.Candidates.Select(c => c.ToDto())],
        x.Missing,
        x.Note);

    public static ExperienceCandidateDto ToDto(this ExperienceCandidate c) => new(
        c.Id,
        c.Label,
        c.Status.ToDto(),
        c.Start,
        c.End,
        c.DurationMinutes,
        [.. c.Steps.Select(s => s.ToDto())],
        [.. c.Legs.Select(l => l.ToDto())],
        new CostEstimateDto(c.Cost.Min, c.Cost.Max, c.Cost.Currency, c.Cost.Complete, c.Cost.Note),
        c.Weather is { } w ? new WeatherSummaryDto(w.Provider, w.TemperatureC, w.ChanceOfRain, w.Condition, w.Sunset, w.Alerts, w.RetrievedAtUtc) : null,
        c.Reasons,
        c.Warnings,
        c.ExpiresAtUtc);

    public static CandidateStepDto ToDto(this CandidateStep s) => new(s.Key, s.Label, s.Kind, s.Optional, s.Included, s.Start, s.End,
        s.Place is { } p ? new StepPlaceDto(p.ExternalId, p.Name, p.Category, p.Address, p.Latitude, p.Longitude, p.Rating, p.RatingCount,
            p.PriceLevel, p.MapsUrl, p.HoursToday) : null,
        s.Screening is { } sc ? new StepScreeningDto(sc.FilmId, sc.CinemaId, sc.Format, sc.Start, sc.End, sc.TitleId, sc.Title) : null,
        [.. s.Evidence.Select(e => new StepEvidenceDto(e.Provider, e.Capability, e.ObservedAtUtc, e.SourceUrl))],
        s.Note,
        s.Streaming is { } st ? new StepStreamingDto(st.TitleId, st.Title, st.Year, st.PosterPath, st.RuntimeMinutes, st.Rating,
            [.. st.Offers.Select(o => new StreamingOfferDto(o.Provider, o.LogoPath, o.Access, o.Link, o.Yours))]) : null);

    public static PlanLegDto ToDto(this PlanLeg l) => new(l.From, l.To, l.Mode, l.DistanceMeters, l.Minutes, l.BufferMinutes, l.Source, l.TrafficAware);

    public static ReplaceStepRequest ToModel(this ReplaceStepRequestDto x) => new(
        x.TemplateSlug, x.Country, x.Region, x.City, x.Latitude, x.Longitude, x.TimeZone, x.Mode, x.Cuisine, x.StepKey,
        x.Stops?.Select(s => new PlanStop(s.Key, s.Start, s.End, s.PlaceId, s.Latitude, s.Longitude)).ToList(),
        x.Exclude);

    public static ReplaceStepResponseDto ToDto(this ReplaceStepResponse x) => new(
        x.StepKey,
        [.. x.Alternatives.Select(a => new StepAlternativeDto(a.Step.ToDto(), a.LegIn?.ToDto(), a.LegOut?.ToDto(), a.Reasons, a.Warnings))],
        x.Note);
}
