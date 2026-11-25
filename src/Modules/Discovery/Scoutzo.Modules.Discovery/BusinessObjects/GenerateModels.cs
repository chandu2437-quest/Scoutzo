using Scoutzo.Modules.Experiences.Contracts;
using Scoutzo.Modules.Ingestion.Contracts;

namespace Scoutzo.Modules.Discovery.BusinessObjects;

/// <summary>
/// Ask for real plans for one template (Dynamic Experience spec §15 GenerateRequest). Everything but the template and the
/// country is optional: the context resolver fills in where and when.
/// </summary>
/// <param name="Date">Local "yyyy-MM-dd": today up to 6 days ahead (forecasts and screenings).</param>
/// <param name="Start">Local "HH:mm" the plan may start; default: now (today) or the template's usual start.</param>
/// <param name="End">Local "HH:mm" the plan should end by (may be after midnight, e.g. "00:30"); default: 6 hours after start.</param>
/// <param name="Budget">Total for the party in the market's currency; providers rarely give prices, so it can't be guaranteed.</param>
/// <param name="TitleId">Dinner &amp; a movie: the movie (catalog id); default: the most popular film showing nearby. At-home
/// movie night: the film to watch; default: popular films streaming in the country.</param>
/// <param name="Language">At-home movie night: the viewer's language (ISO 639-1), whose films come first (then English).</param>
/// <param name="Genre">At-home movie night: a <c>genre</c> term code, e.g. <c>comedy</c>; default: any.</param>
public sealed record GenerateRequest(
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

public enum CandidateStatus
{
    /// <summary>Every required step has live evidence (venue open, screening listed).</summary>
    Ready,

    /// <summary>Usable, with warnings (hours not listed, rain likely, travel estimated).</summary>
    Partial,

    /// <summary>A required capability is missing (e.g. no showtimes here): what to do, never a live itinerary.</summary>
    IdeaOnly,
}

/// <summary>A venue from the places provider, as reported (only its id may be kept).</summary>
/// <param name="HoursToday">The provider's wording for the plan's weekday, e.g. "Monday: 11:00 AM – 10:00 PM".</param>
public sealed record StepPlace(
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

/// <summary>A screening from the showtimes provider (ids are the provider's, for its booking link).</summary>
public sealed record StepScreening(string FilmId, string CinemaId, string Format, string Start, string? End, Guid? TitleId, string Title);

/// <summary>
/// A film to watch at home: the catalog title and the ways to watch it in the country, from the availability feed (TMDB's
/// watch providers, powered by JustWatch). No prices: the feed has none.
/// </summary>
/// <param name="RuntimeMinutes">The provider's runtime; null when unknown (the step then uses the template's default length).</param>
public sealed record StepStreaming(Guid TitleId, string Title, int? Year, string? PosterPath, int? RuntimeMinutes, double Rating,
    IReadOnlyList<StreamingOffer> Offers);

/// <param name="Access">subscription | free | ads | rent | buy.</param>
/// <param name="Link">Where to watch (the feed's page for the title in the country).</param>
/// <param name="Yours">One of the signed-in viewer's saved streaming services.</param>
public sealed record StreamingOffer(string Provider, string? LogoPath, string Access, string Link, bool Yours = false);

/// <summary>Where a step's facts came from and when (spec §13 evidence envelope, trimmed to what we show).</summary>
public sealed record StepEvidence(string Provider, ExperienceCapability Capability, DateTimeOffset ObservedAtUtc, string? SourceUrl);

/// <param name="Start">Local "yyyy-MM-ddTHH:mm"; null for idea-only steps.</param>
/// <param name="Included">An optional step that couldn't be fitted (e.g. no dessert place open) is listed with a note.</param>
public sealed record CandidateStep(
    string Key,
    string Label,
    TemplateStepKind Kind,
    bool Optional,
    bool Included,
    string? Start,
    string? End,
    StepPlace? Place,
    StepScreening? Screening,
    IReadOnlyList<StepEvidence> Evidence,
    string? Note,
    StepStreaming? Streaming = null);

/// <summary>Travel between two steps.</summary>
/// <param name="Source">The routing provider's name, or "estimate" (straight-line distance, labelled as such).</param>
public sealed record PlanLeg(
    string From,
    string To,
    TravelMode Mode,
    int DistanceMeters,
    int Minutes,
    int BufferMinutes,
    string Source,
    bool TrafficAware);

/// <summary>Money for the party. Providers rarely give prices, so this is usually incomplete and says so.</summary>
public sealed record CostEstimate(decimal? Min, decimal? Max, string Currency, bool Complete, string Note);

/// <summary>The forecast for the plan's start hour at its first stop.</summary>
public sealed record WeatherSummary(
    string Provider,
    double TemperatureC,
    int ChanceOfRain,
    string Condition,
    string? Sunset,
    IReadOnlyList<string> Alerts,
    DateTimeOffset RetrievedAtUtc);

/// <param name="Id">Stable for the same template version, date and venues (so a re-generation keeps the selection).</param>
/// <param name="Label">"Best match", "Value" or "Another option".</param>
public sealed record ExperienceCandidate(
    string Id,
    string Label,
    CandidateStatus Status,
    string? Start,
    string? End,
    int? DurationMinutes,
    IReadOnlyList<CandidateStep> Steps,
    IReadOnlyList<PlanLeg> Legs,
    CostEstimate Cost,
    WeatherSummary? Weather,
    IReadOnlyList<string> Reasons,
    IReadOnlyList<string> Warnings,
    DateTimeOffset ExpiresAtUtc);

/// <param name="Missing">Capabilities the template needs that aren't available here (why it's idea-only).</param>
public sealed record GenerateResponse(
    ExperienceContext Context,
    string TemplateSlug,
    int TemplateVersion,
    string TemplateName,
    CandidateStatus Status,
    IReadOnlyList<ExperienceCandidate> Candidates,
    IReadOnlyList<ExperienceCapability> Missing,
    string? Note);
