namespace Scoutzo.Modules.Analytics.BusinessObjects;

/// <summary>
/// One anonymous usage event: what happened, on which screen and, for a link out, what kind of link and whose.
/// Every value comes from a fixed list (or is a short slug our own code sets): never a user, an address, an id,
/// a search text or a position.
/// </summary>
/// <param name="Name">One of <see cref="UsageEvents.Names"/>.</param>
/// <param name="Surface">The screen, one of <see cref="UsageEvents.Surfaces"/>.</param>
/// <param name="Target">For <see cref="UsageEvents.OutboundClick"/>: the kind of link, one of <see cref="UsageEvents.Targets"/>.</param>
/// <param name="Provider">For a link out: whose site, as a slug ("google-maps", "booking-com").</param>
/// <param name="Country">The viewer's market (US, IN) when known.</param>
public sealed record UsageEvent(string Name, string Surface, string? Target, string? Provider, string? Country);

/// <summary>How often one kind of event happened since this process started.</summary>
public sealed record UsageCount(UsageEvent Event, long Count);

public sealed record UsageSummary(DateTimeOffset Since, long Total, IReadOnlyList<UsageCount> Events);

/// <summary>The fixed vocabulary of usage events (spec: anonymised funnel metrics and outbound clicks).</summary>
public static class UsageEvents
{
    public const string Flag = "Analytics.Events";

    public const string OutboundClick = "outbound_click";

    /// <summary>Funnel steps, in the order people take them, then the link out.</summary>
    public static readonly IReadOnlyList<string> Names =
    [
        "idea_planned",   // "Plan it for real" produced a plan for an idea
        "trip_searched",  // a trips search was run
        "trip_opened",    // a destination was opened
        "plan_started",   // something was handed to the Plan Builder
        "plan_saved",
        "plan_scheduled",
        "plan_shared",
        "calendar_added",
        OutboundClick,
    ];

    public static readonly IReadOnlyList<string> Surfaces =
        ["home", "occasion", "idea", "title", "movies", "places", "plan", "shared-plan", "builder", "trips"];

    public static readonly IReadOnlyList<string> Targets =
        ["maps", "directions", "website", "booking", "showtimes", "streaming", "hotel", "flight", "car", "reference"];
}
