using Scoutzo.Modules.Experiences.Contracts;
using Scoutzo.Modules.Ingestion.Contracts;

namespace Scoutzo.Modules.Discovery.Endpoints.Dtos;

// The Discovery API's request and response shapes. Business objects never reach the API: the endpoints map
// to and from these (Endpoints/Mappings). Names end in "Dto"; the OpenAPI document drops the suffix.

public sealed record CombinationOptionDto(
    IReadOnlyList<CombinationStopDto> Stops);

public sealed record CombinationRequestDto(
    Guid? ExperienceId,
    string? Country,
    string? City,
    string? Area,
    double? Latitude,
    double? Longitude,
    string? StartTime,
    int? Options,
    string? Cuisine = null);

public sealed record CombinationResponseDto(
    bool Available,
    string? Provider,
    string? Near,
    IReadOnlyList<IdeaStep> Steps,
    IReadOnlyList<CombinationOptionDto> Options,
    IReadOnlyList<string> Notes);

public sealed record CombinationStopDto(
    string Label,
    NearbyPlaceDto Place,
    string StartsAt,
    string EndsAt,
    TravelLegDto? TravelFromPrevious,
    string? TimeNote);

public enum HomePlacesKindDto
{
    Food = 0,
    Activity = 1,
}

public sealed record HomePlacesRequestDto(
    HomePlacesKindDto? Kind,
    string? Country,
    string? City,
    double? Latitude,
    double? Longitude,
    string? TimeZone);

public sealed record HomePlacesResponseDto(
    bool Available,
    string? Provider,
    string Title,
    string? Query,
    string? Near,
    IReadOnlyList<NearbyPlaceDto> Places,
    IReadOnlyList<string> Reasons,
    string? Note,
    string Tag = "Top rated");

public sealed record NearbyPlaceDto(
    PlaceCandidate Place,
    int? DistanceMeters);

public sealed record NearbyPlacesRequestDto(
    Guid? ExperienceId,
    string? Country,
    string? City,
    double? Latitude,
    double? Longitude,
    int? Limit,
    string? Area = null,
    bool? OpenNow = null,
    double? MinRating = null,
    int? MaxPriceLevel = null,
    int? MaxDistanceMeters = null,
    string? Cuisine = null,
    int? Step = null);

public sealed record NearbyPlacesResponseDto(
    bool Available,
    string? Provider,
    string? Query,
    string? Near,
    IReadOnlyList<NearbyPlaceDto> Places,
    string? Note);

public sealed record PlaceExtrasRequestDto(
    string? PlaceId);

public sealed record PlacePhotoResponseDto(
    string Uri);

public sealed record PlacesStatusDto(
    bool Available,
    string? Provider,
    string Note);

public sealed record RecommendationDto(
    ExperienceSummary Experience,
    int Score,
    IReadOnlyList<string> MatchReasons,
    bool IsSaved);

public sealed record RecommendRequestDto(
    string? Occasion,
    string? Country,
    string? TimeZone,
    string? Setting,
    string? GoodFor,
    string? MaxCost,
    int? MaxMinutes,
    IReadOnlyList<string>? Interests,
    int? Limit);

public sealed record RecommendResponseDto(
    ResolvedCriteriaDto Criteria,
    IReadOnlyList<string> Assumptions,
    IReadOnlyList<RecommendationDto> Results,
    int ExcludedCount,
    PlacesStatusDto Places);

public sealed record ResolvedCriteriaDto(
    string Occasion,
    string Country,
    string TimeZone,
    bool TimeZoneFromBrowser,
    DateTimeOffset LocalTime,
    ExperienceSetting? Setting,
    string? GoodFor,
    CostLevel? MaxCost,
    int? MaxMinutes,
    IReadOnlyList<string> Interests);

public sealed record TravelLegDto(
    int DistanceMeters,
    int Minutes,
    string Mode);

public enum PlacesCategoryDto
{
    Restaurants = 0,
    Activities = 1,
}

public sealed record BrowsePlacesRequestDto(
    PlacesCategoryDto? Category,
    string? Kind,
    string? Country,
    string? City,
    string? Area,
    double? Latitude,
    double? Longitude,
    string? TimeZone,
    string? Query = null,
    double? RadiusKm = null,
    string? Cursor = null);

public sealed record BrowsePlacesResponseDto(
    bool Available,
    string? Provider,
    string Title,
    string? Kind,
    string? Query,
    string? Near,
    IReadOnlyList<NearbyPlaceDto> Places,
    string? Note,
    string? NextCursor = null,
    double? RadiusKm = null);

public sealed record PlaceKindOptionDto(
    string Code,
    string Name);

public sealed record PlaceKindsResponseDto(
    IReadOnlyList<PlaceKindOptionDto> Cuisines,
    IReadOnlyList<PlaceKindOptionDto> Activities);

public sealed record LiveDataSupportDto(
    LiveDataCapability Capability,
    bool Supported,
    string? ProviderName,
    string? Attribution);

public sealed record LiveDataCoverageDto(
    string Country,
    IReadOnlyList<LiveDataSupportDto> Capabilities);

public sealed record ShowtimesRequestDto(
    Guid? ItemId,
    string? Country,
    string? City,
    double? Latitude,
    double? Longitude,
    string? Date,
    string? TimeZone);

public sealed record ShowtimeSlotDto(
    string Start,
    string? End);

public sealed record ShowtimeFormatDto(
    string Name,
    IReadOnlyList<ShowtimeSlotDto> Times);

public sealed record ShowtimeCinemaDto(
    string Id,
    string Name,
    string? Address,
    int? DistanceMeters,
    IReadOnlyList<ShowtimeFormatDto> Formats);

public sealed record ShowtimesResponseDto(
    bool Supported,
    string? Provider,
    string? Attribution,
    bool IsTestData,
    string Date,
    string? Near,
    string? FilmId,
    IReadOnlyList<ShowtimeCinemaDto> Cinemas,
    string? Note,
    DateTimeOffset? CheckedAt,
    double? SearchLatitude,
    double? SearchLongitude);

public sealed record BookingLinkRequestDto(
    string? Country,
    string? FilmId,
    string? CinemaId,
    string? Date,
    string? Start,
    double? Latitude,
    double? Longitude);

public sealed record BookingLinkResponseDto(
    string? Url,
    string? Provider,
    DateTimeOffset CheckedAt,
    string? Note);

public sealed record NowShowingRequestDto(
    string? Country,
    string? City,
    double? Latitude,
    double? Longitude);

public sealed record NowShowingTitleDto(
    Guid Id,
    string Kind,
    string Title,
    string OriginalTitle,
    string OriginalLanguage,
    int? ReleaseYear,
    string? PosterPath,
    double VoteAverage,
    IReadOnlyList<string> Genres);

public sealed record NowShowingResponseDto(
    bool Supported,
    string? Provider,
    string? Attribution,
    bool IsTestData,
    string? Near,
    IReadOnlyList<NowShowingTitleDto> Titles,
    DateTimeOffset? CheckedAt,
    string? Note);

public sealed record ContextRequestDto(
    string? Country,
    string? Region,
    string? City,
    double? Latitude,
    double? Longitude,
    string? TimeZone);

public enum LocationSourceDto
{
    Position,
    City,
    None,
}

public enum TimeZoneSourceDto
{
    Browser,
    Location,
    Region,
    Country,
}

public sealed record ExperienceContextDto(
    string Country,
    string? Region,
    string? City,
    string? CityId,
    double? Latitude,
    double? Longitude,
    LocationSourceDto LocationSource,
    string TimeZone,
    TimeZoneSourceDto TimeZoneSource,
    string LocalDate,
    string LocalTime,
    int UtcOffsetMinutes,
    string Currency,
    string DistanceUnit,
    string? Near);

public sealed record WeatherWarningDto(
    string? Event,
    string Headline,
    string? Severity,
    string? Urgency,
    string? Ends,
    string? Instruction,
    string? Description);

public sealed record WeatherNowDto(
    bool Supported,
    string? Provider,
    string? Attribution,
    string? Near,
    double? TemperatureC,
    string? Condition,
    bool? IsDay,
    int? ChanceOfRainNext6Hours,
    string? RainFrom,
    double? HighC,
    double? LowC,
    string? Sunset,
    int? AirQualityIndex,
    IReadOnlyList<WeatherWarningDto> Warnings,
    string? Advice,
    DateTimeOffset? CheckedAt,
    string? Note);

public sealed record GenerateRequestDto(
    string? TemplateSlug,
    string? Country,
    string? Region,
    string? City,
    double? Latitude,
    double? Longitude,
    string? TimeZone,
    string? Date,
    string? Start,
    string? End,
    int? PartySize,
    decimal? Budget,
    TravelMode? Mode,
    string? Cuisine,
    Guid? TitleId,
    string? Language = null,
    string? Genre = null);

public enum CandidateStatusDto
{
    Ready,
    Partial,
    IdeaOnly,
}

public sealed record StepPlaceDto(
    string ExternalId,
    string Name,
    string? Category,
    string? Address,
    double? Latitude,
    double? Longitude,
    double? Rating,
    int? RatingCount,
    int? PriceLevel,
    string MapsUrl,
    string? HoursToday);

public sealed record StepScreeningDto(
    string FilmId,
    string CinemaId,
    string Format,
    string Start,
    string? End,
    Guid? TitleId,
    string Title);

public sealed record StepEvidenceDto(
    string Provider,
    ExperienceCapability Capability,
    DateTimeOffset ObservedAtUtc,
    string? SourceUrl);

public sealed record CandidateStepDto(
    string Key,
    string Label,
    TemplateStepKind Kind,
    bool Optional,
    bool Included,
    string? Start,
    string? End,
    StepPlaceDto? Place,
    StepScreeningDto? Screening,
    IReadOnlyList<StepEvidenceDto> Evidence,
    string? Note,
    StepStreamingDto? Streaming = null);

/// <summary>A film to watch at home and where it's streaming in the country (JustWatch via TMDB; no prices).</summary>
public sealed record StepStreamingDto(Guid TitleId, string Title, int? Year, string? PosterPath, int? RuntimeMinutes, double Rating,
    IReadOnlyList<StreamingOfferDto> Offers);

/// <param name="Access">subscription | free | ads | rent | buy.</param>
public sealed record StreamingOfferDto(string Provider, string? LogoPath, string Access, string Link, bool Yours);

public sealed record PlanLegDto(
    string From,
    string To,
    TravelMode Mode,
    int DistanceMeters,
    int Minutes,
    int BufferMinutes,
    string Source,
    bool TrafficAware);

public sealed record CostEstimateDto(
    decimal? Min,
    decimal? Max,
    string Currency,
    bool Complete,
    string Note);

public sealed record WeatherSummaryDto(
    string Provider,
    double TemperatureC,
    int ChanceOfRain,
    string Condition,
    string? Sunset,
    IReadOnlyList<string> Alerts,
    DateTimeOffset RetrievedAtUtc);

public sealed record ExperienceCandidateDto(
    string Id,
    string Label,
    CandidateStatusDto Status,
    string? Start,
    string? End,
    int? DurationMinutes,
    IReadOnlyList<CandidateStepDto> Steps,
    IReadOnlyList<PlanLegDto> Legs,
    CostEstimateDto Cost,
    WeatherSummaryDto? Weather,
    IReadOnlyList<string> Reasons,
    IReadOnlyList<string> Warnings,
    DateTimeOffset ExpiresAtUtc);

public sealed record GenerateResponseDto(
    ExperienceContextDto Context,
    string TemplateSlug,
    int TemplateVersion,
    string TemplateName,
    CandidateStatusDto Status,
    IReadOnlyList<ExperienceCandidateDto> Candidates,
    IReadOnlyList<ExperienceCapability> Missing,
    string? Note);

public sealed record PlanStopDto(string? Key, string? Start, string? End, string? PlaceId, double? Latitude, double? Longitude);

public sealed record ReplaceStepRequestDto(
    string? TemplateSlug,
    string? Country,
    string? Region,
    string? City,
    double? Latitude,
    double? Longitude,
    string? TimeZone,
    TravelMode? Mode,
    string? Cuisine,
    string? StepKey,
    IReadOnlyList<PlanStopDto>? Stops,
    IReadOnlyList<string>? Exclude);

public sealed record StepAlternativeDto(
    CandidateStepDto Step,
    PlanLegDto? LegIn,
    PlanLegDto? LegOut,
    IReadOnlyList<string> Reasons,
    IReadOnlyList<string> Warnings);

public sealed record ReplaceStepResponseDto(string StepKey, IReadOnlyList<StepAlternativeDto> Alternatives, string? Note);
