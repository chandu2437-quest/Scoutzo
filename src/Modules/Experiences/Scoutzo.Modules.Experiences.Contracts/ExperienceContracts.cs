namespace Scoutzo.Modules.Experiences.Contracts;

/// <summary>What kind of thing an experience is.</summary>
public enum ExperienceType
{
    /// <summary>An activity that can be done in many places (e.g. "Dinner and a movie"). Concrete venues come from providers.</summary>
    Idea,

    /// <summary>A specific venue from a licensed places provider.</summary>
    Place,

    /// <summary>A dated event from an event provider.</summary>
    Event,
}

/// <summary>Where the experience happens.</summary>
public enum ExperienceSetting
{
    AtHome,
    Out,
    Either,
}

/// <summary>
/// A rough, relative cost band (free, low, medium, high). It is an editorial estimate, never a price:
/// real prices come only from a provider listing, with its source and retrieval time.
/// </summary>
public enum CostLevel
{
    Free,
    Low,
    Medium,
    High,
}

/// <summary>Occasion codes (the homepage cards). <see cref="SurpriseMe"/> is a discovery mode, not a tag.</summary>
public static class OccasionCodes
{
    public const string Tonight = "tonight";
    public const string Weekend = "weekend";
    public const string MovieNight = "movie-night";
    public const string DateNight = "date-night";
    public const string StayIn = "stay-in";
    public const string Vacation = "vacation";
    public const string SurpriseMe = "surprise-me";
}

/// <summary>An experience as other modules (Discovery, Collections, Plans) see it.</summary>
/// <param name="DurationMinutes">Typical duration, an editorial estimate.</param>
/// <param name="CountryCode">ISO 3166-1 alpha-2, or null when the experience works anywhere.</param>
/// <param name="Steps">For combination ideas (e.g. dinner, then a movie): the steps in order, each with what to search for nearby.</param>
/// <param name="PlaceSearch">What to search a places provider for to do this idea nearby (e.g. "street food"); null for ideas done at home or far away.</param>
public sealed record ExperienceSummary(
    Guid Id,
    string Slug,
    ExperienceType Type,
    string Title,
    string Summary,
    ExperienceSetting Setting,
    int? DurationMinutes,
    CostLevel? CostLevel,
    IReadOnlyList<string> Occasions,
    IReadOnlyList<string> Categories,
    IReadOnlyList<string> GoodFor,
    string? CountryCode,
    string? LocationName,
    string? PlaceSearch,
    IReadOnlyList<IdeaStep> Steps);

/// <summary>One step of a combination idea, e.g. ("Dinner", "restaurant", 60).</summary>
/// <param name="Minutes">Typical time to allow for it (an editorial estimate).</param>
public sealed record IdeaStep(string Label, string PlaceSearch, int Minutes);

/// <summary>A code with its display name (an occasion, a category or a good-for value).</summary>
public sealed record VocabularyItem(string Code, string Name);

/// <summary>A cuisine people can prefer and filter restaurant searches by.</summary>
/// <param name="SearchTerm">Words put before "restaurant" in a place search, e.g. "South Indian".</param>
public sealed record CuisineItem(string Code, string Name, string SearchTerm);

/// <summary>The fixed codes experiences are tagged with (and cuisines for food ideas), in display order.</summary>
public sealed record ExperienceVocabulary(
    IReadOnlyList<VocabularyItem> Occasions,
    IReadOnlyList<VocabularyItem> Categories,
    IReadOnlyList<VocabularyItem> GoodFor,
    IReadOnlyList<CuisineItem> Cuisines);

/// <summary>Read side of the Experiences module for other modules.</summary>
public interface IExperienceQueries
{
    /// <returns>Summaries of the published experiences among <paramref name="ids"/>, in no particular order. Unknown ids are skipped.</returns>
    Task<IReadOnlyList<ExperienceSummary>> GetSummariesAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);

    /// <summary>
    /// Published experiences for an occasion (all occasions when null) that work in <paramref name="country"/>
    /// (or anywhere), in editorial order. Ranking is the caller's job.
    /// </summary>
    Task<IReadOnlyList<ExperienceSummary>> GetCandidatesAsync(string? occasion, string? country, CancellationToken cancellationToken);

    /// <summary>The occasion, category, good-for and cuisine codes, with display names.</summary>
    Task<ExperienceVocabulary> GetVocabularyAsync(CancellationToken cancellationToken);
}
