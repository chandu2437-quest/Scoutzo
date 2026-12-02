using Scoutzo.Modules.Analytics.BusinessObjects;
using Scoutzo.Modules.Analytics.Endpoints.Dtos;

namespace Scoutzo.Modules.Analytics.Endpoints.Mappings;

internal static class UsageMappings
{
    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    public static UsageEvent ToModel(this UsageEventDto dto) =>
        new(Clean(dto.Name) ?? "", Clean(dto.Surface) ?? "", Clean(dto.Target), Clean(dto.Provider), Clean(dto.Country)?.ToUpperInvariant());

    public static UsageSummaryDto ToDto(this UsageSummary summary) =>
        new(summary.Since, summary.Total,
            [.. summary.Events.Select(c => new UsageCountDto(c.Event.Name, c.Event.Surface, c.Event.Target, c.Event.Provider, c.Event.Country, c.Count))]);
}
