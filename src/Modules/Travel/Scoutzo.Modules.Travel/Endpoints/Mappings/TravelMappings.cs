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
        new(d.Id, d.Slug, d.Name, d.Region, d.CountryCode, d.Latitude, d.Longitude, d.Styles, d.MinNights, d.MaxNights, d.BestMonths, d.Summary,
            d.Airport is { } a ? new TripAirportDto(a.Code, a.Name, a.Km) : null);

    public static TripCandidateDto ToDto(this TripCandidate c) => new(
        c.Destination.ToDto(), c.Score, c.Reasons,
        c.Travel.ToDto(),
        c.Nights,
        [.. c.Costs.Select(x => new TripCostEstimateDto(x.Component, x.Low, x.High, x.Currency, x.Basis))],
        c.LeftAfterKnownCosts, c.LeftPerPersonPerNight, c.Missing, c.InSeason,
        [.. c.TradeOffs.Select(t => new TripTradeOffDto(t.Code, t.Message))]);

    public static TripTravelDto ToDto(this TripTravel t) =>
        new((TripModeDto)(int)t.Mode, t.DistanceKm, t.OneWayMinutes, t.IsEstimate, t.Label, t.SearchUrl, t.RoadKm, t.RouteProvider);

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

    public static ItineraryQuery ToModel(this TripItineraryRequestDto r) => new(
        (r.Trip ?? new TripDiscoverRequestDto(null, null, null, null, null, null, null, null, null, null, null)).ToModel(),
        new Dictionary<string, string>(r.Choices ?? new Dictionary<string, string>()),
        (r.Avoid ?? []).Where(id => id is not null).ToHashSet(),
        r.LeaveAt,
        r.HomeBy);

    public static TripPlaceDto ToDto(this TripPlace p) => new(
        p.PlaceId, p.Name, p.Category, p.Address, p.Latitude, p.Longitude, p.Rating, p.RatingCount, p.PriceLevel,
        p.PriceRange is null ? null : new TripPriceRangeDto(p.PriceRange.Min, p.PriceRange.Max, p.PriceRange.Currency),
        p.MapsUrl, p.Photo is null ? null : new TripPlacePhotoDto(p.Photo.Name, p.Photo.AuthorName, p.Photo.AuthorUrl), p.HoursLine);

    public static TripItineraryResponseDto ToDto(this TripItinerary t) => new(
        new TripOriginResolvedDto(t.Origin.Label, t.Origin.Source),
        t.Destination.ToDto(), t.StartDate, t.StartDateAssumed, t.People, t.Travel.ToDto(),
        t.Stay?.ToDto(),
        [.. t.StayOptions.Select(ToDto)],
        [.. t.Days.Select(d => new TripItineraryDayDto(d.Day, d.Date, d.Title,
            [.. d.Items.Select(i => new TripItineraryItemDto(i.Slot, i.Kind, i.Title, i.Start, i.End, i.Place?.ToDto(), i.Hours, i.Note,
                i.Leg is null ? null : new TripLegDto(i.Leg.Minutes, i.Leg.DistanceMeters, i.Leg.Mode, i.Leg.Source),
                [.. i.Alternatives.Select(ToDto)], i.Chosen))]))],
        [.. t.Costs.Select(c => new TripCostLineDto(c.Component, c.Label, c.Low, c.High, c.Status, c.Basis))],
        t.KnownLow, t.KnownHigh, t.Currency,
        t.Budget is null ? null : new TripBudgetDto(t.Budget.GroupTotal, t.Budget.PerPerson, t.Budget.Currency, (BudgetBasisDto)(int)t.Budget.Basis),
        t.Warnings, t.Assumptions, t.PlacesSource, t.DistanceUnit);

    public static TripFaresQuery ToModel(this TripFaresRequestDto r) => new(
        (r.Country ?? "").Trim().ToUpperInvariant(), (r.From ?? "").Trim().ToUpperInvariant(), (r.To ?? "").Trim().ToUpperInvariant(), r.Depart, r.Return);

    public static TripFaresResponseDto ToDto(this TripFares f) => f.Answer is { } a
        ? new(true,
            [.. a.Fares.Select(x => new TripFareDto(x.Price, [.. x.Legs.Select(l => new TripFareLegDto(l.From, l.To, l.Departs, l.Arrives, l.Minutes, l.Stops, l.Airlines))]))],
            a.Currency, a.Complete, "perAdult", a.ProviderName, a.Attribution, a.RetrievedAtUtc)
        : new(false, [], null, false, "perAdult", null, null, null);

    public static TripStayPricesQuery ToModel(this TripStayPricesRequestDto r) => new(
        (r.Country ?? "").Trim().ToUpperInvariant(), (r.Destination ?? "").Trim().ToLowerInvariant(), r.CheckIn, r.CheckOut, r.People ?? 2);

    public static TripStayPricesResponseDto ToDto(this TripStayPrices p) => p.Answer is { } a
        ? new(true,
            [.. a.Hotels.Select(h => new TripStayPriceDto(h.Name, h.Stars, h.PerNight, h.Rating, h.Reviews, h.Seller, h.Latitude, h.Longitude))],
            a.Currency, a.PriceNote, a.Complete, p.Nights, p.Adults, p.Rooms, a.ProviderName, a.Attribution, a.RetrievedAtUtc)
        : new(false, [], null, null, false, p.Nights, p.Adults, p.Rooms, null, null, null);
}
