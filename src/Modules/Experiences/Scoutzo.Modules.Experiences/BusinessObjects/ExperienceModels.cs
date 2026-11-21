using Scoutzo.Modules.Experiences.Contracts;

namespace Scoutzo.Modules.Experiences.BusinessObjects;

/// <summary>A provider-verified price range. Editorial ideas have none (only a <see cref="CostLevel"/> estimate).</summary>
public sealed record PriceRange(decimal? Min, decimal? Max, string Currency);

/// <summary>Where an experience record came from and when it was last updated there.</summary>
/// <param name="Provider">"quest" for editorial ideas, otherwise the provider id.</param>
public sealed record ExperienceSource(string Provider, string? ExternalId, string? Url, DateTimeOffset UpdatedAt);

/// <param name="IsEditorial">True for Scoutzo's own ideas: no venue, hours or price is implied.</param>
public sealed record ExperienceDetails(
    ExperienceSummary Experience,
    string Description,
    PriceRange? Price,
    bool IsEditorial,
    ExperienceSource Source);

/// <param name="Occasion">An occasion code; <c>surprise-me</c> mixes every occasion in a daily order.</param>
/// <param name="Country">ISO 3166-1 alpha-2: experiences for that country plus those that work anywhere.</param>
internal sealed record ExperienceQuery(
    string? Occasion,
    string? Category,
    ExperienceSetting? Setting,
    string? GoodFor,
    string? Country,
    string? Q,
    int Page,
    int PageSize);

/// <summary>A published experience as stored, with its tag codes (in no particular order).</summary>
internal sealed record ExperienceRecord(
    Guid Id,
    string Slug,
    ExperienceType Type,
    string Title,
    string Summary,
    string Description,
    ExperienceSetting Setting,
    int? DurationMinutes,
    CostLevel? CostLevel,
    decimal? PriceMin,
    decimal? PriceMax,
    string? Currency,
    string? CountryCode,
    string? LocationName,
    string? PlaceSearch,
    IReadOnlyList<IdeaStep> Steps,
    string SourceProvider,
    string? SourceExternalId,
    string? SourceUrl,
    DateTimeOffset SourceUpdatedAt,
    int EditorialRank,
    IReadOnlyList<string> Occasions,
    IReadOnlyList<string> Categories,
    IReadOnlyList<string> GoodFor);
