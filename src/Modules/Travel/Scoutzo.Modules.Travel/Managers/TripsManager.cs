using System.Globalization;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Scoutzo.Modules.Ingestion.Contracts;
using Scoutzo.Modules.Travel.BusinessObjects;
using Scoutzo.Modules.Travel.Repositories;

namespace Scoutzo.Modules.Travel.Managers;

/// <summary>
/// Trip discovery (spec V3 §4–5): from a starting city, which catalogue destinations fit the days, the way of travelling,
/// the trip styles and the budget. Deterministic: a straight-line prefilter in the repository, hard constraints, then a
/// weighted score; the best few drives (and a chosen destination) then get a real road route from the routing provider.
/// Only what can be worked out is shown as a number (driving time and fuel, labelled as a route or an estimate);
/// stay, food, activities, airfare and train fares have no licensed source yet, so they are listed as missing, never as
/// zero, and nothing claims to fit the budget.
/// </summary>
internal sealed class TripsManager(
    IDestinationsRepository destinations,
    IPlacesProvider places,
    IRoutingProvider routing,
    IMemoryCache cache,
    IOptions<TravelOptions> options,
    TimeProvider clock,
    ILogger<TripsManager> logger)
{
    public const int MaxDays = 14;
    public const int MaxPeople = 20;
    public const int MaxCandidates = 30;
    public const int MaxNearMisses = 6;

    /// <summary>Closer than this is the starting city itself, not a trip.</summary>
    private const double SamePlaceMeters = 30_000;

    /// <summary>Flying only makes sense beyond this straight-line distance.</summary>
    private const double FlyFromMeters = 300_000;

    /// <summary>Drives up to this much over the limit are shown as near misses, with the trade-off stated.</summary>
    private const double NearMissFactor = 1.35;

    /// <summary>An airport further than this from the destination (straight line) is a trade-off, not a detail.</summary>
    private const int FarAirportKm = 250;

    private const double WakingHoursPerDay = 14;

    public TripOptions? Options(string country)
    {
        if (!options.Value.Countries.TryGetValue(country, out var c))
        {
            return null;
        }

        return new TripOptions(country.ToUpperInvariant(), c.Currency, c.DistanceUnit, c.BudgetMin, c.BudgetMax, c.BudgetStep, c.BudgetDefault,
            DefaultDays: 3, DefaultPeople: 2, TripStyles.All,
            [
                (TripMode.Any, "Any", null),
                (TripMode.Drive, "Drive", "Time and fuel are estimates from distance."),
                (TripMode.Fly, "Fly", "Flight times and fares aren't available yet."),
                (TripMode.Train, "Train", "Train times and fares aren't available yet."),
            ]);
    }

    /// <summary>The catalogue for a country, optionally narrowed to names or regions containing <paramref name="search"/>.</summary>
    public async Task<IReadOnlyList<Destination>> DestinationsAsync(string country, string? search, CancellationToken ct)
    {
        var all = await destinations.ListAsync(country.ToUpperInvariant(), ct);
        var q = search?.Trim();
        return string.IsNullOrEmpty(q)
            ? all
            : [.. all.Where(d => d.Name.Contains(q, StringComparison.OrdinalIgnoreCase) || d.Region.Contains(q, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(d => d.Name.StartsWith(q, StringComparison.OrdinalIgnoreCase))];
    }

    public async Task<Dictionary<string, string[]>> ValidateAsync(TripQuery q, CancellationToken ct)
    {
        var errors = new Dictionary<string, string[]>();
        if (!options.Value.Countries.ContainsKey(q.Country))
        {
            errors["country"] = [$"Trips aren't available in '{q.Country}' yet."];
            return errors;
        }

        if (q.Origin.City.Length is 0 or > 80)
        {
            errors["origin.city"] = ["Say which city the trip starts from (up to 80 characters)."];
        }

        if (q.Origin.Region is { Length: > 80 })
        {
            errors["origin.region"] = ["The region can be up to 80 characters."];
        }

        if (q.Days is < 1 or > MaxDays)
        {
            errors["days"] = [$"days must be between 1 and {MaxDays}."];
        }

        if (q.People is < 1 or > MaxPeople)
        {
            errors["people"] = [$"people must be between 1 and {MaxPeople}."];
        }

        if (q.BudgetAmount is <= 0 or > 100_000_000)
        {
            errors["budget.amount"] = ["The budget must be more than zero."];
        }

        if (q.Styles.Count > TripStyles.All.Count || q.Styles.Any(s => !TripStyles.IsKnown(s)))
        {
            errors["styles"] = ["styles must be from: " + string.Join(", ", TripStyles.All.Select(s => s.Code)) + "."];
        }

        if (q.MaxTravelHours is < 0.5 or > 24)
        {
            errors["maxTravelHours"] = ["maxTravelHours must be between 0.5 and 24."];
        }

        if (q.Destination is { } slug && errors.Count == 0
            && (await destinations.ListAsync(q.Country, ct)).All(d => d.Slug != slug))
        {
            errors["destination"] = ["Unknown destination. Use a slug from GET /api/trips/destinations."];
        }

        return errors;
    }

    public async Task<TripDiscovery> DiscoverAsync(TripQuery q, CancellationToken ct)
    {
        var country = options.Value.Countries[q.Country];
        var budget = q.BudgetAmount is { } amount
            ? new TripBudget(
                q.BudgetBasis == BudgetBasis.Group ? amount : amount * q.People,
                q.BudgetBasis == BudgetBasis.Group ? Math.Round(amount / q.People, 2) : amount,
                country.Currency, q.BudgetBasis)
            : null;

        var catalogue = await destinations.ListAsync(q.Country, ct);
        var origin = await ResolveOriginAsync(q, catalogue, ct);
        if (origin is null)
        {
            return new TripDiscovery(null, budget, q.Days, q.People, [], [], null, [],
                [$"We couldn't place \"{q.Origin.City}\". Choose a starting city from the list."], country.DistanceUnit);
        }

        var maxHours = q.MaxTravelHours ?? DefaultMaxOneWayHours(q.Days);
        var driveReachMeters = maxHours * country.DriveKmPerHour / country.RoadFactor * 1000;
        // Driving: only what a drive could reach (plus the near-miss band). Flying or trains: anywhere in the country.
        var radius = q.Mode == TripMode.Drive ? driveReachMeters * NearMissFactor : 20_000_000;
        var near = await destinations.WithinAsync(q.Country, origin.Latitude, origin.Longitude, radius, options.Value.CandidateCap, ct);

        var month = q.StartDate?.Month ?? clock.GetUtcNow().Month;
        var context = new Scope(q, country, origin, budget, maxHours, month);

        var inScope = near
            .Where(n => n.DistanceMeters >= SamePlaceMeters)
            .Where(n => q.Styles.Count == 0 || n.Destination.Styles.Intersect(q.Styles).Any())
            .ToList();
        var all = inScope.Select(n => Evaluate(context, n, required: false)).OfType<TripCandidate>().ToList();

        // Route the shortlist (spec: spatial prefilter, then routes for the top few): the best drives that fit get the
        // provider's road time and distance, and are judged again on those.
        var shortlist = Sort(all.Where(c => c.TradeOffs.Count == 0 && c.Travel.Mode == TripMode.Drive), q.Sort)
            .Take(options.Value.RouteTop).Select(c => c.Destination.Slug).ToHashSet();
        if (shortlist.Count > 0)
        {
            var routed = await Task.WhenAll(inScope.Where(n => shortlist.Contains(n.Destination.Slug))
                .Select(async n => (Near: n, Route: await RouteAsync(context, n.Destination, ct))));
            foreach (var (n, route) in routed.Where(r => r.Route is not null))
            {
                all.RemoveAll(c => c.Destination.Slug == n.Destination.Slug);
                if (Evaluate(context, n, required: false, route) is { } again)
                {
                    all.Add(again);
                }
            }
        }

        var candidates = Sort(all.Where(c => c.TradeOffs.Count == 0), q.Sort).Take(MaxCandidates).ToList();
        var nearMisses = Sort(all.Where(c => c.TradeOffs.Count > 0), q.Sort).Take(MaxNearMisses).ToList();

        TripDestinationPlan? chosen = null;
        if (q.Destination is { } slug && catalogue.FirstOrDefault(d => d.Slug == slug) is { } destination)
        {
            var meters = SeedDestinationsRepository.GreatCircleMeters(origin.Latitude, origin.Longitude, destination.Latitude, destination.Longitude);
            var estimated = Evaluate(context, new DestinationNear(destination, meters), required: true)!;
            var road = estimated.Travel.Mode == TripMode.Drive ? await RouteAsync(context, destination, ct) : null;
            var candidate = road is null ? estimated : Evaluate(context, new DestinationNear(destination, meters), required: true, road)!;
            chosen = new TripDestinationPlan(candidate, Outline(candidate, q.Days), $"{destination.Name}, {destination.Region}");
        }

        return new TripDiscovery(origin, budget, q.Days, q.People, candidates, nearMisses, chosen,
            candidates.Count == 0 ? Widen(context, nearMisses) : [],
            Assumptions(context, candidates.Concat(nearMisses).Append(chosen?.Candidate).Any(c => c is { Travel: { Mode: TripMode.Drive, IsEstimate: false } })),
            country.DistanceUnit);
    }

    /// <summary>How far one way is reasonable for the trip's length: 2.5 h for a day trip, 4 h for two days, up to 10 h.</summary>
    internal static double DefaultMaxOneWayHours(int days) => Math.Min(10, 1 + 1.5 * days);

    private sealed record Scope(TripQuery Query, TravelCountryOptions Country, ResolvedOrigin Origin, TripBudget? Budget, double MaxHours, int Month);

    /// <summary>
    /// One destination against the request. Null when it can't be offered that way at all (too close to fly);
    /// otherwise a candidate whose <c>TradeOffs</c> say what doesn't fit. <paramref name="required"/> = the traveller
    /// chose this destination, so it is always evaluated, by the nearest sensible way of travelling.
    /// </summary>
    private static TripCandidate? Evaluate(Scope s, DestinationNear near, bool required, RoadRoute? route = null)
    {
        var q = s.Query;
        var d = near.Destination;
        var nights = q.Days - 1;
        var roadKm = route?.Km ?? near.DistanceMeters / 1000 * s.Country.RoadFactor;
        var driveMinutes = (int)Math.Round((route?.Minutes ?? roadKm / s.Country.DriveKmPerHour * 60) / 5) * 5;
        var withinDrive = driveMinutes <= s.MaxHours * 60;
        var canFly = near.DistanceMeters >= FlyFromMeters && q.Days >= 2;

        var mode = q.Mode switch
        {
            TripMode.Any => withinDrive || !canFly ? TripMode.Drive : TripMode.Fly,
            TripMode.Fly => canFly || !required ? TripMode.Fly : TripMode.Drive,
            var m => m,
        };
        if (mode == TripMode.Fly && !canFly)
        {
            return null;
        }

        var tradeOffs = new List<TripTradeOff>();
        var costs = new List<CostEstimate>();
        var missing = new List<string>();
        var distanceKm = (int)Math.Round(near.DistanceMeters / 1000);
        TripTravel travel;
        decimal? knownMid = null;

        if (mode == TripMode.Drive)
        {
            travel = new TripTravel(TripMode.Drive, distanceKm, driveMinutes, IsEstimate: route is null,
                $"About {Duration(driveMinutes)} drive each way", null, route is null ? null : (int)Math.Round(route.Km), route?.Provider);
            if (!withinDrive)
            {
                if (!required && driveMinutes > s.MaxHours * 60 * NearMissFactor)
                {
                    return null;
                }

                tradeOffs.Add(new TripTradeOff("travel-time",
                    $"About {Duration(driveMinutes - (int)(s.MaxHours * 60))} longer each way than the {Hours(s.MaxHours)} limit for {Days(q.Days)}."));
            }

            var cars = (int)Math.Ceiling(q.People / (double)s.Country.PeoplePerCar);
            var mid = (decimal)(roadKm * 2 / 100) * s.Country.FuelCostPer100Km * cars;
            var step = s.Country.BudgetStep / 20;
            var low = RoundTo(mid * 0.85m, step);
            var high = Math.Max(low, RoundTo(mid * 1.15m, step));
            costs.Add(new CostEstimate("fuel", low, high, s.Country.Currency,
                $"Round trip{(route is null ? "" : $" of about {Distance(roadKm * 2, s.Country.DistanceUnit)} by road")}, {(cars == 1 ? "one car" : $"{cars} cars")}; {s.Country.FuelAssumption}."));
            knownMid = RoundTo(mid, step);
            missing.Add("tolls and parking");
            if (s.Budget is { } b && high > b.GroupTotal)
            {
                tradeOffs.Add(new TripTradeOff("budget", "Fuel alone is likely more than your budget."));
            }
        }
        else if (mode == TripMode.Fly)
        {
            travel = new TripTravel(TripMode.Fly, distanceKm, null, IsEstimate: false, "Flight times and fares aren't available yet",
                "https://www.google.com/travel/flights?q="
                + Uri.EscapeDataString($"Flights from {s.Origin.Label} to {(d.Airport is { } into ? into.Code : $"{d.Name}, {d.Region}")}"));
            missing.Add("airfare");
            if (d.Airport is { Km: > FarAirportKm } far)
            {
                tradeOffs.Add(new TripTradeOff("airport",
                    $"The nearest airport with airline flights is {far.Name} ({far.Code}), about {Distance(far.Km, s.Country.DistanceUnit)} from {d.Name} in a straight line."));
            }
        }
        else
        {
            travel = new TripTravel(TripMode.Train, distanceKm, null, IsEstimate: false, "Train times and fares aren't available yet", null);
            missing.Add("train fare");
        }

        missing.AddRange(nights > 0 ? ["stay", "food", "activities"] : ["food", "activities"]);

        decimal? left = null, leftEach = null;
        if (s.Budget is { } budget && knownMid is { } known && budget.GroupTotal > known)
        {
            left = budget.GroupTotal - known;
            leftEach = Math.Round(left.Value / q.People / Math.Max(1, nights), 0);
        }

        var inSeason = d.BestMonths.Contains(s.Month);
        var reasons = new List<string>();
        var matched = q.Styles.Count == 0 ? d.Styles : [.. d.Styles.Intersect(q.Styles)];
        reasons.Add(string.Join(", ", matched.Take(3).Select(TripStyles.Label)));
        if (mode == TripMode.Fly && d.Airport is { } airport)
        {
            reasons.Add($"Fly into {airport.Code}");
        }
        if (inSeason)
        {
            reasons.Add($"Usually good in {CultureInfo.InvariantCulture.DateTimeFormat.GetMonthName(s.Month)}");
        }

        var staysFit = nights >= d.MinNights && nights <= d.MaxNights;
        if (staysFit && nights > 0)
        {
            reasons.Add($"Suits {(nights == 1 ? "one night" : $"{nights} nights")}");
        }
        else if (nights < d.MinNights)
        {
            reasons.Add($"Better with {d.MinNights}+ nights");
        }

        return new TripCandidate(d, Score(q, d, travel, inSeason, staysFit), reasons, travel, nights, costs, left, leftEach, missing, inSeason, tradeOffs);
    }

    /// <summary>
    /// Spec V3 §5 weights: interests 30, budget 25, usable time 20, season 15, evidence 10. A part that isn't known (no
    /// styles picked; budget fit, since stays aren't priced; travel time when flying) is left out and the rest rescaled,
    /// so an unknown never counts as a good or a bad fit.
    /// </summary>
    private static int Score(TripQuery q, Destination d, TripTravel travel, bool inSeason, bool staysFit)
    {
        var parts = new List<(double Weight, double Value)>();
        if (q.Styles.Count > 0)
        {
            parts.Add((30, d.Styles.Intersect(q.Styles).Count() / (double)q.Styles.Count));
        }

        if (travel.OneWayMinutes is { } minutes)
        {
            var waking = q.Days * WakingHoursPerDay;
            parts.Add((20, Math.Clamp((waking - minutes / 30.0) / waking, 0, 1) * (staysFit ? 1 : 0.7)));
        }

        parts.Add((15, inSeason ? 1 : 0.3));
        parts.Add((10, travel.Mode != TripMode.Drive ? 0.2 : travel.IsEstimate ? 0.6 : 1));
        return (int)Math.Round(parts.Sum(p => p.Weight * p.Value) / parts.Sum(p => p.Weight) * 100);
    }

    private static IEnumerable<TripCandidate> Sort(IEnumerable<TripCandidate> candidates, TripSort sort) => sort switch
    {
        TripSort.TravelTime => candidates.OrderBy(c => c.Travel.OneWayMinutes ?? int.MaxValue).ThenBy(c => c.Travel.DistanceKm),
        TripSort.Cost => candidates.OrderBy(c => c.Costs.Count == 0 ? decimal.MaxValue : c.Costs.Sum(x => x.High)).ThenByDescending(c => c.Score),
        _ => candidates.OrderByDescending(c => c.Score).ThenBy(c => c.Travel.DistanceKm),
    };

    /// <summary>One-tap ways to widen a search that found nothing. Each is a choice; nothing is relaxed without it.</summary>
    private static List<WidenSuggestion> Widen(Scope s, IReadOnlyList<TripCandidate> nearMisses)
    {
        var q = s.Query;
        var list = new List<WidenSuggestion>();
        if (q.Styles.Count > 0)
        {
            list.Add(new WidenSuggestion("styles", "", "Any kind of trip"));
        }

        if (q.Mode is TripMode.Drive or TripMode.Any && q.Days < MaxDays)
        {
            list.Add(new WidenSuggestion("days", (q.Days + 1).ToString(CultureInfo.InvariantCulture), $"Try {Days(q.Days + 1)}"));
        }

        if (q.Mode == TripMode.Drive)
        {
            var hours = Math.Min(24, Math.Ceiling(s.MaxHours) + 2);
            list.Add(new WidenSuggestion("maxTravelHours", hours.ToString(CultureInfo.InvariantCulture), $"Drive up to {Hours(hours)} each way"));
            list.Add(new WidenSuggestion("mode", "any", "Any way of travelling"));
        }

        if (s.Budget is { } b && nearMisses.Where(c => c.TradeOffs.Any(t => t.Code == "budget")).Select(c => c.Costs.Sum(x => x.High)).DefaultIfEmpty().Min() is var need and > 0)
        {
            var raised = RoundTo(need * 1.5m, s.Country.BudgetStep);
            var value = b.Basis == BudgetBasis.Group ? raised : Math.Ceiling(raised / q.People);
            list.Add(new WidenSuggestion("budget", value.ToString(CultureInfo.InvariantCulture), "Raise the budget"));
        }

        return list;
    }

    private static List<string> Assumptions(Scope s, bool anyRouted)
    {
        var list = new List<string>
        {
            anyRouted
                ? "Drives marked as a route use the routing provider's road time for a typical morning; the rest, and all fuel costs, are estimates, not quotes."
                : "Drive times and fuel are estimates from straight-line distance, not routes or quotes.",
            "Stay, food and activity prices aren't available yet, so nothing here claims to fit your budget.",
            "\"Usually good in\" is editorial guidance on the season, not a forecast.",
        };
        if (s.Query.MaxTravelHours is null && s.Query.Mode is TripMode.Drive or TripMode.Any)
        {
            list.Add($"For {Days(s.Query.Days)}, drives are limited to about {Hours(s.MaxHours)} each way.");
        }

        if (s.Origin.Source != "catalogue")
        {
            list.Add($"Starting point: {s.Origin.Label} ({s.Origin.Source}).");
        }

        return list;
    }

    /// <summary>A day-by-day outline of kinds of things, never venues or times: the shape of the trip before places are picked.</summary>
    internal static List<OutlineDay> Outline(TripCandidate c, int days)
    {
        var d = c.Destination;
        var ideas = d.Styles.Select(StyleIdea).ToList();
        var next = 0;
        string Idea() => ideas[next++ % ideas.Count];
        var there = new OutlineItem("travel", $"Travel to {d.Name}: {LowerFirst(c.Travel.Label)}");
        var home = new OutlineItem("travel", "Travel home");

        if (days == 1)
        {
            return [new OutlineDay(1, "Day trip", [there, new OutlineItem("activity", Idea()), new OutlineItem("meal", "Lunch"), new OutlineItem("activity", Idea()), home])];
        }

        var outline = new List<OutlineDay>
        {
            new(1, "Travel out", [there, new OutlineItem("stay", "Check in"), new OutlineItem("activity", Idea()), new OutlineItem("meal", "Dinner")]),
        };
        for (var day = 2; day < days; day++)
        {
            outline.Add(new OutlineDay(day, "Explore",
                [new OutlineItem("activity", Idea()), new OutlineItem("meal", "Lunch"), new OutlineItem("activity", Idea()), new OutlineItem("meal", "Dinner")]));
        }

        outline.Add(new OutlineDay(days, "Head home", [new OutlineItem("meal", "Breakfast"), new OutlineItem("stay", "Check out"), new OutlineItem("activity", Idea()), home]));
        return outline;
    }

    private static string StyleIdea(string style) => style switch
    {
        "beach" => "Beach time",
        "nature" => "A walk or hike outdoors",
        "city" => "Explore a neighbourhood",
        "mountains" => "A viewpoint or mountain trail",
        "heritage" => "A historic site or museum",
        "food" => "A local food spot or market",
        _ => "Something to see",
    };

    /// <summary>
    /// The starting city: a catalogue city by name first (no provider call), otherwise the places provider's city lookup,
    /// remembered for a day (an hour when unknown). Null when neither knows it.
    /// </summary>
    private async Task<ResolvedOrigin?> ResolveOriginAsync(TripQuery q, IReadOnlyList<Destination> catalogue, CancellationToken ct)
    {
        var city = q.Origin.City.Trim();
        if (catalogue.FirstOrDefault(d => string.Equals(d.Name, city, StringComparison.OrdinalIgnoreCase)
                                          || string.Equals(d.Slug, city, StringComparison.OrdinalIgnoreCase)) is { } known)
        {
            return new ResolvedOrigin(known.Name, known.Latitude, known.Longitude, "catalogue");
        }

        var key = $"travel:origin:{q.Country}:{q.Origin.Region?.Trim().ToLowerInvariant()}:{city.ToLowerInvariant()}";
        if (cache.TryGetValue(key, out ResolvedOrigin? cached))
        {
            return cached;
        }

        try
        {
            var status = await places.GetStatusAsync(ct);
            if (!status.IsConfigured)
            {
                return null;
            }

            var found = await places.FindCityAsync(q.Country, q.Origin.Region, city, ct);
            var origin = found is null
                ? null
                : new ResolvedOrigin(found.Name, Math.Round(found.Latitude, 2), Math.Round(found.Longitude, 2), status.ProviderName ?? "places provider");
            cache.Set(key, origin, origin is null ? TimeSpan.FromHours(1) : TimeSpan.FromDays(1));
            return origin;
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Couldn't look up a trip's starting city.");
            return null;
        }
    }

    /// <summary>A road route from the routing provider: distance and typical duration one way.</summary>
    private sealed record RoadRoute(double Km, double Minutes, string Provider);

    /// <summary>
    /// The provider's road route from the starting point to a destination, for a morning departure, kept in memory
    /// (<c>Travel:CacheMinutes</c>). Null when no provider covers the country or it fails: callers keep the labelled estimate.
    /// </summary>
    private async Task<RoadRoute?> RouteAsync(Scope s, Destination d, CancellationToken ct)
    {
        var key = string.Create(CultureInfo.InvariantCulture, $"travel:route:{s.Query.Country}:{s.Origin.Latitude:0.00},{s.Origin.Longitude:0.00}:{d.Slug}");
        if (cache.TryGetValue(key, out RoadRoute? cached))
        {
            return cached;
        }

        RoadRoute? route = null;
        try
        {
            // About 8 am local on the day after tomorrow (a typical morning; the answer is reused for other dates).
            var day = clock.GetUtcNow().UtcDateTime.Date.AddDays(2);
            var departure = new DateTimeOffset(day, TimeSpan.Zero).Add(s.Query.Country == "IN" ? TimeSpan.FromHours(2.5) : TimeSpan.FromHours(14));
            var found = await routing.RouteAsync(
                new RouteQuery(s.Query.Country, s.Origin.Latitude, s.Origin.Longitude, d.Latitude, d.Longitude, TravelMode.Car, departure), ct);
            if (found is { DistanceMeters: > 0 })
            {
                route = new RoadRoute(found.DistanceMeters / 1000.0, (found.TypicalDurationSeconds ?? found.DurationSeconds) / 60.0, found.ProviderName);
            }
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Couldn't route a trip; using the estimate.");
        }

        cache.Set(key, route, TimeSpan.FromMinutes(route is null ? 10 : Math.Max(10, options.Value.CacheMinutes)));
        return route;
    }

    private static decimal RoundTo(decimal value, decimal step) => Math.Max(step, Math.Round(value / step, MidpointRounding.AwayFromZero) * step);

    private static string Duration(int minutes) =>
        minutes < 60 ? $"{minutes} min" : minutes % 60 == 0 ? $"{minutes / 60} h" : $"{minutes / 60} h {minutes % 60} min";

    private static string Distance(double km, string unit) =>
        unit == "mi" ? $"{Math.Round(km / 1.609344 / 5) * 5:0} mi" : $"{Math.Round(km / 5) * 5:0} km";

    private static string Hours(double hours) => hours.ToString("0.#", CultureInfo.InvariantCulture) + " h";

    private static string Days(int days) => days == 1 ? "a day trip" : $"{days} days";

    private static string LowerFirst(string text) => char.ToLowerInvariant(text[0]) + text[1..];
}
