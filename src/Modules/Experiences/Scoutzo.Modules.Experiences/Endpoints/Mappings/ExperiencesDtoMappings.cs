using Scoutzo.Modules.Experiences.BusinessObjects;
using Scoutzo.Modules.Experiences.Contracts;
using Scoutzo.Modules.Experiences.Endpoints.Dtos;

namespace Scoutzo.Modules.Experiences.Endpoints.Mappings;

/// <summary>Explicit, compiler-checked mappings between the Experiences business objects and API DTOs.</summary>
internal static class ExperiencesDtoMappings
{
    public static ExperienceDetailsDto ToDto(this ExperienceDetails x) => new(
        x.Experience,
        x.Description,
        x.Price?.ToDto(),
        x.IsEditorial,
        x.Source.ToDto());

    public static ExperienceDetails ToModel(this ExperienceDetailsDto x) => new(
        x.Experience,
        x.Description,
        x.Price?.ToModel(),
        x.IsEditorial,
        x.Source.ToModel());

    public static ExperienceSourceDto ToDto(this ExperienceSource x) => new(
        x.Provider,
        x.ExternalId,
        x.Url,
        x.UpdatedAt);

    public static ExperienceSource ToModel(this ExperienceSourceDto x) => new(
        x.Provider,
        x.ExternalId,
        x.Url,
        x.UpdatedAt);

    public static ExperienceTagsDto ToDto(this ExperienceTags x) => new(
        [.. x.Categories.Select(i => i.ToDto())],
        [.. x.GoodFor.Select(i => i.ToDto())]);

    public static ExperienceTags ToModel(this ExperienceTagsDto x) => new(
        [.. x.Categories.Select(i => i.ToModel())],
        [.. x.GoodFor.Select(i => i.ToModel())]);

    public static OccasionDto ToDto(this Occasion x) => new(
        x.Code,
        x.Name,
        x.Tagline,
        x.IsDiscoveryMode);

    public static Occasion ToModel(this OccasionDto x) => new(
        x.Code,
        x.Name,
        x.Tagline,
        x.IsDiscoveryMode);

    public static PriceRangeDto ToDto(this PriceRange x) => new(
        x.Min,
        x.Max,
        x.Currency);

    public static PriceRange ToModel(this PriceRangeDto x) => new(
        x.Min,
        x.Max,
        x.Currency);

    public static TagValueDto ToDto(this TagValue x) => new(
        x.Code,
        x.Name);

    public static TagValue ToModel(this TagValueDto x) => new(
        x.Code,
        x.Name);

    public static ExperienceTemplateDto ToDto(this ExperienceTemplateInfo x) => new(
        x.Slug,
        x.Version,
        x.Name,
        x.Description,
        x.Setting,
        x.IdeaSlug,
        [.. x.Steps.Select(s => new TemplateStepDto(s.Key, s.Label, s.Kind, s.Capability, s.Required, s.FixedStart,
            s.MinMinutes, s.DefaultMinutes, s.MaxMinutes, s.PlaceSearch))],
        [.. x.Occasions.Select(o => new TemplateOccasionDto(o.Occasion, o.Priority))],
        [.. x.Rules.Select(r => new TemplateRuleDto(r.Rule, r.Parameters.ToDictionary(p => p.Name, p => p.Value), r.Blocking))]);
}
