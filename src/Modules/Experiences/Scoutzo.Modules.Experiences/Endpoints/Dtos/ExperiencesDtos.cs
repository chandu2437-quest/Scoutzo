using Scoutzo.Modules.Experiences.Contracts;

namespace Scoutzo.Modules.Experiences.Endpoints.Dtos;

// The Experiences API's request and response shapes. Business objects never reach the API: the endpoints map
// to and from these (Endpoints/Mappings). Names end in "Dto"; the OpenAPI document drops the suffix.

public sealed record ExperienceDetailsDto(
    ExperienceSummary Experience,
    string Description,
    PriceRangeDto? Price,
    bool IsEditorial,
    ExperienceSourceDto Source);

public sealed record ExperienceSourceDto(
    string Provider,
    string? ExternalId,
    string? Url,
    DateTimeOffset UpdatedAt);

public sealed record ExperienceTagsDto(
    IReadOnlyList<TagValueDto> Categories,
    IReadOnlyList<TagValueDto> GoodFor);

public sealed record OccasionDto(
    string Code,
    string Name,
    string Tagline,
    bool IsDiscoveryMode);

public sealed record PriceRangeDto(
    decimal? Min,
    decimal? Max,
    string Currency);

public sealed record TagValueDto(
    string Code,
    string Name);

public sealed record TemplateStepDto(
    string Key,
    string Label,
    TemplateStepKind Kind,
    ExperienceCapability? Capability,
    bool Required,
    bool FixedStart,
    int MinMinutes,
    int DefaultMinutes,
    int MaxMinutes,
    string? PlaceSearch);

public sealed record TemplateOccasionDto(
    string Occasion,
    int Priority);

public sealed record TemplateRuleDto(
    string Rule,
    IReadOnlyDictionary<string, string> Parameters,
    bool Blocking);

public sealed record ExperienceTemplateDto(
    string Slug,
    int Version,
    string Name,
    string Description,
    ExperienceSetting Setting,
    string? IdeaSlug,
    IReadOnlyList<TemplateStepDto> Steps,
    IReadOnlyList<TemplateOccasionDto> Occasions,
    IReadOnlyList<TemplateRuleDto> Rules);
