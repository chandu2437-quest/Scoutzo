using Scoutzo.Modules.Experiences.Contracts;

namespace Scoutzo.Modules.Discovery.BusinessObjects;

/// <param name="StartTime">Local start, "HH:mm" (default 19:00).</param>
/// <param name="Options">How many alternative combinations (1–6, default 3). More options cost no extra provider calls.</param>
/// <param name="Cuisine">A cuisine code for the restaurant step(s), e.g. "south-indian"; other steps are unchanged.</param>
public sealed record CombinationRequest(
    Guid? ExperienceId,
    string? Country,
    string? City,
    string? Area,
    double? Latitude,
    double? Longitude,
    string? StartTime,
    int? Options,
    string? Cuisine = null);

/// <summary>Getting from one stop to the next, estimated from straight-line distance (not live routing or traffic).</summary>
/// <param name="Mode">walk | drive.</param>
public sealed record TravelLeg(int DistanceMeters, int Minutes, string Mode);

/// <param name="StartsAt">Local "HH:mm".</param>
/// <param name="EndsAt">Local "HH:mm".</param>
/// <param name="TimeNote">Shown with the time when it can't be confirmed (e.g. no showtimes available).</param>
public sealed record CombinationStop(
    string Label,
    NearbyPlace Place,
    string StartsAt,
    string EndsAt,
    TravelLeg? TravelFromPrevious,
    string? TimeNote);

public sealed record CombinationOption(IReadOnlyList<CombinationStop> Stops);

/// <param name="Notes">What the schedule assumes (estimated travel, no showtimes), to show with it.</param>
public sealed record CombinationResponse(
    bool Available,
    string? Provider,
    string? Near,
    IReadOnlyList<IdeaStep> Steps,
    IReadOnlyList<CombinationOption> Options,
    IReadOnlyList<string> Notes);
