namespace Scoutzo.Modules.Experiences.Contracts;

/// <summary>The kinds of live data a template step can need (Dynamic Experience spec §12 typed capabilities).</summary>
public enum ExperienceCapability
{
    /// <summary>Venues with opening hours (Google Places).</summary>
    Places,

    /// <summary>Cinema screenings (a showtimes provider).</summary>
    Screenings,

    /// <summary>Ticketed events (an events provider).</summary>
    Events,

    /// <summary>Where a title streams in the viewer's country.</summary>
    Streaming,

    /// <summary>Travel times between stops (a routes provider; until then labelled estimates from distance).</summary>
    Routes,

    /// <summary>Forecast and daylight.</summary>
    Weather,
}

/// <summary>What a step is.</summary>
public enum TemplateStepKind
{
    /// <summary>A venue (restaurant, park, museum ...), found with the step's place search.</summary>
    Place,

    /// <summary>A cinema screening: a fixed start from the showtimes provider.</summary>
    Screening,

    /// <summary>A ticketed event: a fixed start from the events provider.</summary>
    Event,

    /// <summary>A title to stream at home.</summary>
    Streaming,

    /// <summary>Something at home that needs no provider (snacks, setting up).</summary>
    AtHome,
}

/// <summary>One step of a template, in order.</summary>
/// <param name="Key">Stable within the template, e.g. "dinner"; plans and replacements refer to it.</param>
/// <param name="Capability">The live data the step needs; null when it needs none (at home).</param>
/// <param name="Required">An optional step (e.g. dessert) can be dropped without making the plan infeasible.</param>
/// <param name="FixedStart">An anchor: its start comes from evidence (a screening, an event) and other steps fit around it.</param>
/// <param name="PlaceSearch">For place steps: the editorial search phrase, e.g. "restaurant".</param>
public sealed record TemplateStepInfo(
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

/// <summary>An occasion the template suits; lower priority shows first.</summary>
public sealed record TemplateOccasionInfo(string Occasion, int Priority);

/// <summary>A named parameter of a rule, e.g. ("minutes", "15").</summary>
public sealed record RuleParameter(string Name, string Value);

/// <summary>A rule the composer enforces, e.g. "arrival-buffer" (15 minutes) or "time-window" (08:00–14:00).</summary>
/// <param name="Blocking">True: a candidate that breaks it is rejected. False: it is kept with a warning.</param>
public sealed record TemplateRuleInfo(string Rule, IReadOnlyList<RuleParameter> Parameters, bool Blocking);

/// <summary>
/// A versioned recipe for a real-world experience (spec §10–§14): ordered steps with durations and the live data each needs,
/// the occasions it suits and the rules a composed candidate must meet. Without the evidence its steps need, an experience
/// is shown as "Idea only", never as a live plan.
/// </summary>
/// <param name="IdeaSlug">The editorial idea it plans (its page, photo and description), so existing idea links keep working.</param>
public sealed record ExperienceTemplateInfo(
    Guid Id,
    string Slug,
    int Version,
    string Name,
    string Description,
    ExperienceSetting Setting,
    string? IdeaSlug,
    IReadOnlyList<TemplateStepInfo> Steps,
    IReadOnlyList<TemplateOccasionInfo> Occasions,
    IReadOnlyList<TemplateRuleInfo> Rules);

/// <summary>The active experience templates (the composer's recipes).</summary>
public interface IExperienceTemplates
{
    /// <summary>Active templates, for one occasion (in its priority order) or all (by slug).</summary>
    Task<IReadOnlyList<ExperienceTemplateInfo>> ListActiveAsync(string? occasion, CancellationToken cancellationToken);

    /// <summary>One template by slug: the given version, or the active one; null when unknown.</summary>
    Task<ExperienceTemplateInfo?> GetAsync(string slug, int? version, CancellationToken cancellationToken);
}
