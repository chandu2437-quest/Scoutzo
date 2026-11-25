using Scoutzo.Modules.Ingestion.Contracts;

namespace Scoutzo.Modules.Discovery.BusinessObjects;

/// <summary>A stop of the plan being changed, as the page has it (only what timing and travel need; venues aren't re-trusted).</summary>
/// <param name="Start">Local "yyyy-MM-ddTHH:mm".</param>
public sealed record PlanStop(string? Key, string? Start, string? End, string? PlaceId, double? Latitude, double? Longitude);

/// <summary>
/// Other venues for one step of a generated plan, with every other stop locked (Dynamic Experience spec §16 step 8 and the
/// "replace restaurant with movie locked" acceptance test). Stateless: the page sends its current stops.
/// </summary>
/// <param name="StepKey">The template step to change; a place step. It may be an optional step that was skipped.</param>
/// <param name="Stops">The plan's included stops with their times; the target's current venue is excluded from the answer.</param>
/// <param name="Exclude">Place ids already shown or turned down.</param>
public sealed record ReplaceStepRequest(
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
    IReadOnlyList<PlanStop>? Stops,
    IReadOnlyList<string>? Exclude);

/// <summary>One venue for the step, timed to fit between the locked stops, with travel in and out.</summary>
public sealed record StepAlternative(CandidateStep Step, PlanLeg? LegIn, PlanLeg? LegOut, IReadOnlyList<string> Reasons, IReadOnlyList<string> Warnings);

public sealed record ReplaceStepResponse(string StepKey, IReadOnlyList<StepAlternative> Alternatives, string? Note);
