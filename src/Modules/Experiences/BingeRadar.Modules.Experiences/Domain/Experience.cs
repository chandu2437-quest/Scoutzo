using BingeRadar.Modules.Experiences.Contracts;

namespace BingeRadar.Modules.Experiences.Domain;

/// <summary>
/// Something to do. Seeded experiences are editorial <see cref="ExperienceType.Idea"/>s with no venue, hours or price;
/// places and events arrive later from licensed providers, carrying their source and retrieval time.
/// </summary>
internal sealed class Experience
{
    private readonly List<ExperienceTag> _tags = [];

    private Experience()
    {
    }

    public Experience(
        Guid id, string slug, ExperienceType type, string title, string summary, string description,
        ExperienceSetting setting, int? durationMinutes, CostLevel? costLevel, int editorialRank,
        string sourceProvider, DateTimeOffset now)
    {
        Id = id;
        Slug = slug;
        Type = type;
        Title = title;
        Summary = summary;
        Description = description;
        Setting = setting;
        DurationMinutes = durationMinutes;
        CostLevel = costLevel;
        EditorialRank = editorialRank;
        SourceProvider = sourceProvider;
        SourceExternalId = slug;
        SourceUpdatedAt = now;
        IsPublished = true;
        CreatedAt = now;
        UpdatedAt = now;
    }

    public Guid Id { get; private set; }

    /// <summary>Stable, URL-friendly key.</summary>
    public string Slug { get; private set; } = "";

    public ExperienceType Type { get; private set; }

    public string Title { get; private set; } = "";

    public string Summary { get; private set; } = "";

    public string Description { get; private set; } = "";

    public ExperienceSetting Setting { get; private set; }

    public int? DurationMinutes { get; private set; }

    public CostLevel? CostLevel { get; private set; }

    /// <summary>Provider-verified price range; null for editorial ideas.</summary>
    public decimal? PriceMin { get; private set; }

    public decimal? PriceMax { get; private set; }

    /// <summary>ISO 4217 code for <see cref="PriceMin"/>/<see cref="PriceMax"/>.</summary>
    public string? Currency { get; private set; }

    /// <summary>ISO 3166-1 alpha-2, or null when the experience works anywhere.</summary>
    public string? CountryCode { get; private set; }

    public string? LocationName { get; private set; }

    /// <summary>Editorial search phrase for nearby places (e.g. "rooftop restaurant"); null when places don't apply.</summary>
    public string? PlaceSearch { get; private set; }

    public double? Latitude { get; private set; }

    public double? Longitude { get; private set; }

    /// <summary>Where the record came from: "quest" for editorial ideas, otherwise a provider id.</summary>
    public string SourceProvider { get; private set; } = "";

    public string? SourceExternalId { get; private set; }

    public string? SourceUrl { get; private set; }

    public DateTimeOffset SourceUpdatedAt { get; private set; }

    public bool IsPublished { get; private set; }

    /// <summary>Default order (lower first) before any personal ranking.</summary>
    public int EditorialRank { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public IReadOnlyList<ExperienceTag> Tags => _tags;

    public IEnumerable<string> TagCodes(string vocabulary) =>
        _tags.Where(t => t.Vocabulary == vocabulary).Select(t => t.Code);

    /// <summary>Combination steps as JSON (see <see cref="IdeaStep"/>); null for single-step ideas.</summary>
    public string? StepsJson { get; private set; }

    public void SetPlaceSearch(string? phrase) => PlaceSearch = phrase;

    public void SetSteps(IReadOnlyList<IdeaStep>? steps) =>
        StepsJson = steps is { Count: > 0 } ? System.Text.Json.JsonSerializer.Serialize(steps) : null;

    public IReadOnlyList<IdeaStep> Steps =>
        StepsJson is null ? [] : System.Text.Json.JsonSerializer.Deserialize<List<IdeaStep>>(StepsJson) ?? [];

    public void AddTag(string vocabulary, string code) => _tags.Add(new ExperienceTag(Id, vocabulary, code));
}

/// <summary>One tag of an experience: an occasion, a category or who it suits (see <see cref="TagVocabularies"/>).</summary>
internal sealed record ExperienceTag(Guid ExperienceId, string Vocabulary, string Code);

internal static class TagVocabularies
{
    public const string Occasion = "occasion";
    public const string Category = "category";
    public const string GoodFor = "good-for";
}
