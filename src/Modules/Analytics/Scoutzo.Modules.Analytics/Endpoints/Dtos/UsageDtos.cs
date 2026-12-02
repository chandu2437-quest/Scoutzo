namespace Scoutzo.Modules.Analytics.Endpoints.Dtos;

/// <param name="Name">idea_planned | trip_searched | trip_opened | plan_started | plan_saved | plan_scheduled | plan_shared | calendar_added | outbound_click.</param>
/// <param name="Surface">home | occasion | idea | title | movies | places | plan | shared-plan | builder | trips.</param>
/// <param name="Target">Outbound clicks only: maps | directions | website | booking | showtimes | streaming | hotel | flight | car | reference.</param>
/// <param name="Provider">Outbound clicks only: whose site, as a slug ("google-maps").</param>
/// <param name="Country">The viewer's market (US, IN) when known.</param>
public sealed record UsageEventDto(string? Name, string? Surface, string? Target, string? Provider, string? Country);

public sealed record UsageCountDto(string Name, string Surface, string? Target, string? Provider, string? Country, long Count);

/// <param name="Since">When this process started counting. Counts are per process and are lost on restart.</param>
public sealed record UsageSummaryDto(DateTimeOffset Since, long Total, IReadOnlyList<UsageCountDto> Events);
