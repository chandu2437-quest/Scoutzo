using Scoutzo.Modules.Travel.BusinessObjects;
using Scoutzo.Modules.Travel.Endpoints.Dtos;

namespace Scoutzo.Modules.Travel.Endpoints.Mappings;

internal static class TravelMappings
{
    public static TripQuery ToModel(this TripDiscoverRequestDto r) => new(
        (r.Country ?? "").Trim().ToUpperInvariant(),
        new TripOrigin((r.Origin?.City ?? "").Trim(), string.IsNullOrWhiteSpace(r.Origin?.Region) ? null : r.Origin.Region.Trim()),
        string.IsNullOrWhiteSpace(r.Destination) ? null : r.Destination.Trim().ToLowerInvariant(),
        r.Days ?? 3,
        r.People ?? 2,
        (TripMode)(int)(r.Mode ?? TripModeDto.Any),
        r.Budget?.Amount,
        (BudgetBasis)(int)(r.Budget?.Basis ?? BudgetBasisDto.Group),
        [.. (r.Styles ?? []).Select(s => (s ?? "").Trim().ToLowerInvariant()).Distinct()],
        r.StartDate,
        r.MaxTravelHours,
        (TripSort)(int)(r.Sort ?? TripSortDto.Best));

    public static DestinationDto ToDto(this Destination d) =>
        new(d.Id, d.Slug, d.Name, d.Region, d.CountryCode, d.Latitude, d.Longitude, d.Styles, d.MinNights, d.MaxNights, d.BestMonths, d.Summary);

    public static TripCandidateDto ToDto(this TripCandidate c) => new(
        c.Destination.ToDto(), c.Score, c.Reasons,
        new TripTravelDto((TripModeDto)(int)c.Travel.Mode, c.Travel.DistanceKm, c.Travel.OneWayMinutes, c.Travel.IsEstimate, c.Travel.Label, c.Travel.SearchUrl),
        c.Nights,
        [.. c.Costs.Select(x => new TripCostEstimateDto(x.Component, x.Low, x.High, x.Currency, x.Basis))],
        c.LeftAfterKnownCosts, c.LeftPerPersonPerNight, c.Missing, c.InSeason,
        [.. c.TradeOffs.Select(t => new TripTradeOffDto(t.Code, t.Message))]);

    public static TripDiscoverResponseDto ToDto(this TripDiscovery t) => new(
        t.Origin is null ? null : new TripOriginResolvedDto(t.Origin.Label, t.Origin.Source),
        t.Budget is null ? null : new TripBudgetDto(t.Budget.GroupTotal, t.Budget.PerPerson, t.Budget.Currency, (BudgetBasisDto)(int)t.Budget.Basis),
        t.Days, t.People,
        [.. t.Candidates.Select(ToDto)],
        [.. t.NearMisses.Select(ToDto)],
        t.Destination is null
            ? null
            : new TripDestinationPlanDto(t.Destination.Candidate.ToDto(),
                [.. t.Destination.Outline.Select(d => new OutlineDayDto(d.Day, d.Title, [.. d.Items.Select(i => new OutlineItemDto(i.Kind, i.Label))]))],
                t.Destination.SearchArea),
        [.. t.Widen.Select(w => new WidenSuggestionDto(w.Field, w.Value, w.Label))],
        t.Assumptions, t.DistanceUnit);

    public static TripOptionsDto ToDto(this TripOptions o) => new(
        o.Country, o.Currency, o.DistanceUnit, o.BudgetMin, o.BudgetMax, o.BudgetStep, o.BudgetDefault, o.DefaultDays, o.DefaultPeople,
        [.. o.Styles.Select(s => new TripStyleDto(s.Code, s.Label))],
        [.. o.Modes.Select(m => new TripModeOptionDto((TripModeDto)(int)m.Mode, m.Label, m.Note))]);
}
