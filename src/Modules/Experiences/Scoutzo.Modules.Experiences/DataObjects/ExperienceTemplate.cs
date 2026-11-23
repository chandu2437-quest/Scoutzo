using Scoutzo.Modules.Experiences.Contracts;

namespace Scoutzo.Modules.Experiences.DataObjects;

internal enum TemplateStatus
{
    Draft,
    Active,
    Retired,
}

/// <summary>
/// A versioned experience template (Dynamic Experience spec §14). A new version is a new row; at most one version of a slug
/// is <see cref="TemplateStatus.Active"/>. Seeded by migrations, never edited in place once active.
/// </summary>
internal sealed class ExperienceTemplate
{
    private ExperienceTemplate()
    {
    }

    public ExperienceTemplate(Guid id, string slug, int version, TemplateStatus status, string name, string description,
        ExperienceSetting setting, string? ideaSlug, DateTimeOffset createdAt)
    {
        Id = id;
        Slug = slug;
        Version = version;
        Status = status;
        Name = name;
        Description = description;
        Setting = setting;
        IdeaSlug = ideaSlug;
        CreatedAt = createdAt;
    }

    public Guid Id { get; private set; }

    public string Slug { get; private set; } = "";

    public int Version { get; private set; }

    public TemplateStatus Status { get; private set; }

    public string Name { get; private set; } = "";

    public string Description { get; private set; } = "";

    public ExperienceSetting Setting { get; private set; }

    /// <summary>The editorial idea this template plans (links, photo, description); null for template-only experiences.</summary>
    public string? IdeaSlug { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public List<ExperienceTemplateStep> Steps { get; private set; } = [];

    public List<ExperienceTemplateOccasion> Occasions { get; private set; } = [];

    public List<ExperienceTemplateRule> Rules { get; private set; } = [];
}

internal sealed record ExperienceTemplateStep(
    Guid TemplateId,
    string StepKey,
    int SortOrder,
    string Label,
    TemplateStepKind Kind,
    ExperienceCapability? Capability,
    bool Required,
    bool FixedStart,
    int MinMinutes,
    int DefaultMinutes,
    int MaxMinutes,
    string? PlaceSearch);

internal sealed record ExperienceTemplateOccasion(Guid TemplateId, string OccasionCode, int Priority);

/// <param name="ParametersJson">A JSON object of string values, e.g. {"minutes":"15"}.</param>
internal sealed record ExperienceTemplateRule(Guid TemplateId, string RuleCode, string ParametersJson, bool Blocking);
