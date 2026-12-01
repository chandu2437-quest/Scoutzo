using System.Text.RegularExpressions;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Scoutzo.Modules.Ingestion.Contracts;
using Scoutzo.Modules.Travel.BusinessObjects;
using Scoutzo.Modules.Travel.Repositories;

namespace Scoutzo.Modules.Travel.Managers;

/// <summary>
/// The day-by-day itinerary for one destination (spec V3 §6, acceptance test F): the journey out and back, a stay,
/// meals and things to see with times, the hops between them and a cost breakdown.
/// <list type="bullet">
/// <item>Deterministic: real places from the places provider (four searches per destination, kept in memory a few
/// minutes), placed greedily near the previous stop and only where the provider's regular hours cover the slot;
/// unknown hours are marked unverified, never assumed.</item>
/// <item>The traveller's picks and locks (<see cref="ItineraryQuery.Choices"/>) are never moved or dropped; the rest is
/// planned around them. Nothing is stored: every answer is recomposed from the request.</item>
/// <item>Costs: fuel is an estimate, meals use the provider's own price ranges where it publishes them, and everything
/// else is "not priced", never zero. No availability is checked and nothing is booked.</item>
/// </list>
/// </summary>
internal sealed partial class ItineraryManager(
    TripsManager trips,
    IPlacesProvider places,
    IMemoryCache cache,
    IOptions<TravelOptions> options,
    TimeProvider clock,
    ILogger<ItineraryManager> logger)
{
    public const int MaxChoices = 60;
    public const int MaxAvoid = 60;
    public const string StaySlot = "stay";

    /// <summary>Minutes kept free between arriving somewhere and the next thing starting.</summary>
    private const int Buffer = 10;

    /// <summary>A break for every two hours of driving.</summary>
    private const int BreakMinutes = 15;

    private const int WalkUpToMeters = 1_200;

    private static readonly TimeOnly Depart = new(8, 0);
    private static readonly TimeOnly EarliestLeave = new(3, 0);
    private static readonly TimeOnly LatestLeave = new(20, 0);
    private static readonly TimeOnly EarliestHome = new(6, 0);
    private static readonly TimeOnly CheckIn = new(15, 0);
    private static readonly TimeOnly CheckOut = new(10, 0);

    [GeneratedRegex(@"^(stay|d([1-9]|1[0-4])-(breakfast|morning|lunch|afternoon|dinner))$", RegexOptions.CultureInvariant)]
    private static partial Regex SlotPattern();

    [GeneratedRegex(@"^[A-Za-z0-9_-]{1,300}$", RegexOptions.CultureInvariant)]
    private static partial Regex PlaceIdPattern();

    /// <summary>Provider categories that answer a sights search but aren't somewhere to visit: they sell or explain visits.</summary>
    [GeneratedRegex(@"\b(tour (operator|agency)|travel agency|visitor cent(er|re)|tourist information)\b", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex NotASight();

    /// <summary>At most this many style searches per itinerary, on top of the four basic ones (each is a billed request).</summary>
    private const int MaxStyleSearches = 2;

    private const int CloseSightMeters = 35_000;

    public async Task<Dictionary<string, string[]>> ValidateAsync(ItineraryQuery q, CancellationToken ct)
    {
        var errors = await trips.ValidateAsync(q.Trip, ct);
        if (q.Trip.Destination is null)
        {
            errors["destination"] = ["Say which destination to plan (a slug from GET /api/trips/destinations)."];
        }

        // A day's grace either side of UTC, so "today" works in every zone.
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        if (q.Trip.StartDate is { } start && (start < today.AddDays(-1) || start > today.AddDays(365)))
        {
            errors["startDate"] = ["startDate must be from today to a year ahead."];
        }

        if (q.Choices.Count > MaxChoices || q.Choices.Any(c => !SlotPattern().IsMatch(c.Key) || !PlaceIdPattern().IsMatch(c.Value)))
        {
            errors["choices"] = [$"choices map a slot (\"stay\", \"d2-lunch\") to a place id, at most {MaxChoices}."];
        }

        if (q.LeaveAt is { } leave && (leave < EarliestLeave || leave > LatestLeave))
        {
            errors["leaveAt"] = [$"leaveAt must be between {EarliestLeave:HH\\:mm} and {LatestLeave:HH\\:mm}."];
        }

        if (q.HomeBy is { } home && home < EarliestHome)
        {
            errors["homeBy"] = [$"homeBy must be {EarliestHome:HH\\:mm} or later."];
        }

        if (q.Avoid.Count > MaxAvoid || q.Avoid.Any(id => !PlaceIdPattern().IsMatch(id)))
        {
            errors["avoid"] = [$"avoid lists place ids, at most {MaxAvoid}."];
        }

        return errors;
    }

    /// <summary>Null when the starting city can't be placed.</summary>
    public async Task<TripItinerary?> PlanAsync(ItineraryQuery q, CancellationToken ct)
    {
        var country = options.Value.Countries[q.Trip.Country];
        var discovery = await trips.DiscoverAsync(q.Trip, ct);
        if (discovery.Origin is not { } origin || discovery.Destination is not { } plan)
        {
            return null;
        }

        var candidate = plan.Candidate;
        var d = candidate.Destination;
        var days = q.Trip.Days;
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        var startDate = q.Trip.StartDate ?? NextSaturday(today);

        // Sights lean towards the styles the traveller picked that this place suits; otherwise what the place is known for.
        var picked = q.Trip.Styles.Where(d.Styles.Contains).ToList();
        var styles = (picked.Count > 0 ? picked : d.Styles).Where(s => TripStyles.SightSearch(s) is not null).Take(MaxStyleSearches).ToList();
        var pools = await PoolsAsync(d, q.Trip.Country, styles, ct);
        var known = pools.All.DistinctBy(p => p.ExternalId).ToDictionary(p => p.ExternalId);
        var warnings = new List<string>();

        // The traveller's picks: from what was found, otherwise looked up by id. One that can't be loaded is re-planned, and said.
        var chosen = new Dictionary<string, PlaceCandidate>();
        foreach (var (slot, id) in q.Choices.Where(c => c.Key == StaySlot || DayOf(c.Key) <= days))
        {
            if ((known.GetValueOrDefault(id) ?? await LookupAsync(pools, id, ct)) is { Latitude: not null, Longitude: not null } place)
            {
                chosen[slot] = place;
            }
            else
            {
                warnings.Add(slot == StaySlot
                    ? "The stay you picked couldn't be loaded, so another was chosen."
                    : "A place you picked couldn't be loaded, so that slot was planned again.");
            }
        }

        var nights = days - 1;
        var stay = nights == 0 ? null
            : chosen.GetValueOrDefault(StaySlot)
              ?? pools.Stays.Where(p => !q.Avoid.Contains(p.ExternalId)).OrderByDescending(Score).ThenBy(p => p.ExternalId, StringComparer.Ordinal).FirstOrDefault();
        chosen.Remove(StaySlot);

        var composer = new Composer(pools, chosen, q.Avoid, stay, (d.Latitude, d.Longitude), warnings, days);
        var travel = candidate.Travel;
        var drive = travel is { Mode: TripMode.Drive, OneWayMinutes: not null };
        var oneWay = drive ? travel.OneWayMinutes!.Value + BreakMinutes * (travel.OneWayMinutes.Value / 120) : 0;
        var driveNote = drive
            ? $"{travel.Label} ({(travel.RouteProvider is { } provider ? $"{provider} route" : "estimate from distance")})"
              + (oneWay > travel.OneWayMinutes ? $", plus {TripClock.Duration(oneWay - travel.OneWayMinutes!.Value)} of breaks." : ".")
            : null;
        var wayOut = travel.Mode switch { TripMode.Fly => $"Fly to {d.Name}", TripMode.Train => $"Train to {d.Name}", _ => $"Drive to {d.Name}" };
        var wayBack = travel.Mode switch { TripMode.Fly => $"Fly home to {origin.Label}", TripMode.Train => $"Train home to {origin.Label}", _ => $"Drive home to {origin.Label}" };
        var unknownTimes = $"{travel.Label}, so this day only holds what doesn't depend on them.";
        var leave = q.LeaveAt ?? Depart;
        // To be home by a time, a drive has to set off by then minus the drive. Null: no limit (or not a drive).
        var lastDate = startDate.AddDays(days - 1);
        DateTime? leaveBy = drive && q.HomeBy is { } homeBy ? lastDate.ToDateTime(homeBy).AddMinutes(-oneWay) : null;
        bool FitsBefore(TimeOnly ends) => leaveBy is not { } by || lastDate.ToDateTime(ends).AddMinutes(15) <= by;

        var result = new List<ItineraryDay>();
        for (var day = 1; day <= days; day++)
        {
            var date = startDate.AddDays(day - 1);
            var first = day == 1;
            var last = day == days;
            string Slot(string name) => $"d{day}-{name}";

            if (first)
            {
                composer.StartDay(date.ToDateTime(leave), at: null);
                if (drive)
                {
                    composer.Travel(Slot("out"), wayOut, date.ToDateTime(leave), oneWay, driveNote);
                    if (date.ToDateTime(leave).AddMinutes(oneWay) > date.ToDateTime(new TimeOnly(21, 15)))
                    {
                        warnings.Add("The drive takes most of the first day, so nothing else is planned for it.");
                    }
                }
                else
                {
                    composer.Travel(Slot("out"), wayOut, null, 0, unknownTimes);
                    composer.MoveTo(date.ToDateTime(days == 1 ? new TimeOnly(10, 0) : CheckIn));
                }
            }
            else
            {
                // An early start home (to be home by a time) begins the last day early and may leave no room for breakfast.
                var early = last && leaveBy is { } by && by < date.ToDateTime(new TimeOnly(10, 30));
                composer.StartDay(early ? TripClock.Later(date.ToDateTime(new TimeOnly(5, 0)), leaveBy!.Value.AddMinutes(-45)) : date.ToDateTime(new TimeOnly(8, 0)), composer.StayPoint);
                if (!early)
                {
                    composer.Stop(Slot("breakfast"), ItineraryKinds.Meal, "Breakfast", pools.Breakfast, new TimeOnly(8, 30), null, 45);
                }
            }

            if (days == 1)
            {
                // A day trip: each stop only if it ends in time to be home by the time asked for.
                if (FitsBefore(new TimeOnly(12, 0)))
                {
                    composer.Stop(Slot("morning"), ItineraryKinds.Activity, "Morning activity", pools.Sights, Depart, new TimeOnly(12, 0), 120);
                }

                if (FitsBefore(new TimeOnly(13, 30)))
                {
                    composer.Stop(Slot("lunch"), ItineraryKinds.Meal, "Lunch", pools.Food, new TimeOnly(12, 30), new TimeOnly(14, 30), 60);
                }

                if (FitsBefore(new TimeOnly(16, 0)))
                {
                    composer.Stop(Slot("afternoon"), ItineraryKinds.Activity, "Afternoon activity", pools.Sights, new TimeOnly(14, 0), new TimeOnly(16, 30), 120);
                }
            }
            else if (first)
            {
                if (drive)
                {
                    composer.Stop(Slot("morning"), ItineraryKinds.Activity, "Morning activity", pools.Sights, Depart, new TimeOnly(10, 45), 105);
                    composer.Stop(Slot("lunch"), ItineraryKinds.Meal, "Lunch", pools.Food, new TimeOnly(12, 30), new TimeOnly(14, 30), 60);
                }

                var afternoon = drive
                    && composer.Stop(Slot("afternoon"), ItineraryKinds.Activity, "Afternoon activity", pools.Sights, new TimeOnly(14, 0), new TimeOnly(15, 45), 120);
                composer.StayStop(Slot("checkin"), "Check in", CheckIn, 30,
                    "Check-in is usually from 3 pm: confirm with the stay. Availability and price aren't checked.");
                if (!afternoon && drive)
                {
                    composer.Stop(Slot("afternoon"), ItineraryKinds.Activity, "Afternoon activity", pools.Sights, CheckIn, new TimeOnly(17, 0), 90);
                }

                composer.Stop(Slot("dinner"), ItineraryKinds.Meal, "Dinner", pools.Food, new TimeOnly(19, 0), new TimeOnly(21, 15), 75);
            }
            else if (last)
            {
                // Check out at the usual time, or earlier when that's what being home in time needs.
                var checkOut = leaveBy is { } by && by.AddMinutes(-30) < date.ToDateTime(CheckOut)
                    ? TimeOnly.FromDateTime(TripClock.Later(date.ToDateTime(new TimeOnly(5, 0)), by.AddMinutes(-30)))
                    : CheckOut;
                composer.StayStop(Slot("checkout"), "Check out", checkOut, 15, "Check-out is usually by 11 am: confirm with the stay.");
                if (drive && oneWay <= 300)
                {
                    if (FitsBefore(new TimeOnly(12, 30)))
                    {
                        composer.Stop(Slot("morning"), ItineraryKinds.Activity, "Morning activity", pools.Sights, new TimeOnly(10, 30), null, 120);
                    }

                    if (FitsBefore(new TimeOnly(13, 30)))
                    {
                        composer.Stop(Slot("lunch"), ItineraryKinds.Meal, "Lunch", pools.Food, new TimeOnly(12, 30), new TimeOnly(14, 0), 60);
                    }
                }
            }
            else
            {
                composer.Stop(Slot("morning"), ItineraryKinds.Activity, "Morning activity", pools.Sights, new TimeOnly(9, 45), null, 150);
                composer.Stop(Slot("lunch"), ItineraryKinds.Meal, "Lunch", pools.Food, new TimeOnly(12, 30), null, 60);
                composer.Stop(Slot("afternoon"), ItineraryKinds.Activity, "Afternoon activity", pools.Sights, new TimeOnly(14, 0), null, 150);
                composer.Free(Slot("free"), date.ToDateTime(new TimeOnly(18, 45)));
                composer.Stop(Slot("dinner"), ItineraryKinds.Meal, "Dinner", pools.Food, new TimeOnly(19, 0), null, 75);
            }

            if (last)
            {
                if (drive)
                {
                    var setOff = composer.LeaveAt();
                    composer.Travel(Slot("home"), wayBack, setOff, oneWay, driveNote);
                    // Never silently late: if even this plan can't make the time asked for, say by how much and why.
                    if (q.HomeBy is { } wanted && setOff.AddMinutes(oneWay) > date.ToDateTime(wanted))
                    {
                        warnings.Add($"This gets you home about {TripClock.Clock(setOff.AddMinutes(oneWay))}, after the {TripClock.Clock(date.ToDateTime(wanted))} you asked for: "
                            + $"the drive home takes {TripClock.Duration(oneWay)} with breaks, so you'd need to set off by {TripClock.Clock(date.ToDateTime(wanted).AddMinutes(-oneWay))}.");
                    }
                }
                else
                {
                    composer.Travel(Slot("home"), wayBack, null, 0, unknownTimes);
                }
            }

            result.Add(new ItineraryDay(day, date, days == 1 ? "Day trip" : first ? "Travel out" : last ? "Head home" : "Explore", composer.EndDay()));
        }

        result = composer.WithAlternatives(result);
        var items = result.SelectMany(x => x.Items).ToList();

        if (pools.Source is null)
        {
            warnings.Add("Places aren't available right now, so this is the shape of the trip without venues.");
        }
        else if (pools.Failed)
        {
            warnings.Add("Some places couldn't be loaded. Try again in a moment.");
        }

        if (items.Count(i => i.Hours == HoursStatus.Unverified) is var unverified and > 0)
        {
            warnings.Add(unverified == 1
                ? "One place doesn't publish its opening hours: check before you go."
                : $"{unverified} places don't publish their opening hours: check before you go.");
        }

        var costs = Costs(candidate, country, items, stay, nights, q.Trip.People);
        var priced = costs.Where(c => c.Low is not null).ToList();
        decimal? knownLow = priced.Count == 0 ? null : priced.Sum(c => c.Low!.Value);
        decimal? knownHigh = priced.Count == 0 ? null : priced.Sum(c => c.High!.Value);
        if (discovery.Budget is { } budget && knownHigh > budget.GroupTotal)
        {
            warnings.Add("The costs known so far are already above your budget, before the parts that aren't priced.");
        }

        var assumptions = new List<string>();
        if (q.Trip.StartDate is null)
        {
            assumptions.Add($"No date was given, so this is planned for the next Saturday ({startDate:d MMM}). Opening hours depend on the day.");
        }

        if (drive)
        {
            assumptions.Add($"You leave at {(q.LeaveAt is null ? "about " : "")}{TripClock.Clock(startDate.ToDateTime(leave))}, with a {BreakMinutes}-minute break for every two hours of driving.");
            if (q.HomeBy is { } wanted)
            {
                assumptions.Add($"The last day is planned to have you home by {TripClock.Clock(lastDate.ToDateTime(wanted))}.");
            }
        }
        else if (q.LeaveAt is not null || q.HomeBy is not null)
        {
            assumptions.Add("Your leaving and home-by times aren't used: they shape a drive, and no flight or train times are known.");
        }

        if (pools.Styled.Count > 0)
        {
            var leaning = string.Join(" and ", styles.Select(s => TripStyles.Label(s).ToLowerInvariant()));
            assumptions.Add(picked.Count > 0
                ? $"Mornings lean towards what you picked: {leaning}."
                : $"Mornings lean towards what {d.Name} is known for: {leaning}.");
        }

        assumptions.Add("Times between stops are estimates from straight-line distance, not routes.");
        assumptions.Add("Opening hours are the regular hours each place publishes; holidays can differ.");
        assumptions.Add("Saving this is not a booking: no room, table or ticket is held, and availability isn't checked.");

        return new TripItinerary(origin, d, startDate, q.Trip.StartDate is null, q.Trip.People, travel,
            stay is null ? null : ToPlace(stay, null),
            [.. pools.Stays.Where(p => p.ExternalId != stay?.ExternalId && !q.Avoid.Contains(p.ExternalId))
                .OrderByDescending(Score).ThenBy(p => p.ExternalId, StringComparer.Ordinal).Take(5).Select(p => ToPlace(p, null))],
            result, costs, knownLow, knownHigh, country.Currency, discovery.Budget, [.. warnings.Distinct()], assumptions, pools.Source, country.DistanceUnit);
    }

    /// <summary>
    /// The breakdown for the whole group. Fuel: the drive's estimate. Meals: the provider's published price range per
    /// person at each planned restaurant, times the people; meals without one are counted as not priced. Everything else
    /// has no source yet and says so.
    /// </summary>
    private static List<CostLine> Costs(TripCandidate candidate, TravelCountryOptions country, List<ItineraryItem> items, PlaceCandidate? stay, int nights, int people)
    {
        var lines = new List<CostLine>();
        foreach (var fuel in candidate.Costs)
        {
            lines.Add(new CostLine(fuel.Component, "Fuel", fuel.Low, fuel.High, CostStatus.Estimate, fuel.Basis));
        }

        if (candidate.Travel.Mode == TripMode.Fly)
        {
            lines.Add(new CostLine("airfare", "Flights", null, null, CostStatus.NotPriced, "Fares aren't available yet. Check them with the airline or a flight search."));
        }
        else if (candidate.Travel.Mode == TripMode.Train)
        {
            lines.Add(new CostLine("train", "Train", null, null, CostStatus.NotPriced, "Fares aren't available yet."));
        }

        if (nights > 0)
        {
            lines.Add(new CostLine("stay", "Stay", null, null, CostStatus.NotPriced,
                $"{(nights == 1 ? "One night" : $"{nights} nights")}{(stay is null ? "" : $" at {stay.Name}")}: room prices and availability aren't checked."));
        }

        var meals = items.Where(i => i.Kind == ItineraryKinds.Meal).ToList();
        var ranged = meals.Where(i => i.Place?.PriceRange is { Min: not null, Max: not null } r && r.Currency == country.Currency).ToList();
        if (meals.Count > 0)
        {
            lines.Add(ranged.Count == 0
                ? new CostLine("food", "Food", null, null, CostStatus.NotPriced, "None of the planned restaurants publishes a price range.")
                : new CostLine("food", "Food",
                    ranged.Sum(i => i.Place!.PriceRange!.Min!.Value) * people, ranged.Sum(i => i.Place!.PriceRange!.Max!.Value) * people, CostStatus.Provider,
                    $"{ranged.Count} of {meals.Count} planned meals, from each restaurant's published price range per person, for {(people == 1 ? "one person" : $"{people} people")}."
                    + (ranged.Count < meals.Count ? " The other meals aren't priced." : "")));
        }

        if (items.Any(i => i.Kind == ItineraryKinds.Activity))
        {
            lines.Add(new CostLine("activities", "Activities", null, null, CostStatus.NotPriced, "Entry fees and tickets aren't available yet."));
        }

        if (candidate.Travel.Mode == TripMode.Drive)
        {
            lines.Add(new CostLine("tolls", "Tolls and parking", null, null, CostStatus.NotPriced, "Not known for this route."));
        }

        return lines;
    }

    private static DateOnly NextSaturday(DateOnly today)
    {
        var date = today.AddDays(1);
        while (date.DayOfWeek != DayOfWeek.Saturday)
        {
            date = date.AddDays(1);
        }

        return date;
    }

    private static int DayOf(string slot) => int.Parse(slot.AsSpan(1, slot.IndexOf('-') - 1), System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>Well rated by many: the rating weighted by how many rated it.</summary>
    private static double Score(PlaceCandidate p) => (p.Rating ?? 3.5) * Math.Log(1 + (p.RatingCount ?? 1));

    private static (double Lat, double Lng) Point(PlaceCandidate p) => (p.Latitude!.Value, p.Longitude!.Value);

    private static double Meters((double Lat, double Lng) a, (double Lat, double Lng) b) =>
        SeedDestinationsRepository.GreatCircleMeters(a.Lat, a.Lng, b.Lat, b.Lng);

    /// <summary>A hop between two stops, estimated from straight-line distance: walked when short, otherwise driven at a city pace.</summary>
    internal static ItineraryLeg Leg((double Lat, double Lng) a, (double Lat, double Lng) b)
    {
        var straight = Meters(a, b);
        var walk = straight <= WalkUpToMeters;
        var road = straight * (walk ? 1.25 : 1.35);
        return new ItineraryLeg(Math.Max(1, (int)Math.Ceiling(road / (walk ? 75 : 350))), (int)Math.Round(road), walk ? "walk" : "drive", "estimate");
    }

    private static TripPlace ToPlace(PlaceCandidate p, DateTime? day) => new(
        p.ExternalId, p.Name, p.Category, p.Address, p.Latitude!.Value, p.Longitude!.Value, p.Rating, p.RatingCount, p.PriceLevel, p.PriceRange,
        p.SourceUrl, p.Photo, day is { } on ? TripClock.HoursOn(p.WeekdayHours, on) : null);

    private sealed record Pools(
        IReadOnlyList<PlaceCandidate> Stays,
        IReadOnlyList<PlaceCandidate> Sights,
        IReadOnlyList<PlaceCandidate> Food,
        IReadOnlyList<PlaceCandidate> Breakfast,
        string? Source,
        bool Failed,
        IReadOnlySet<string> Styled)
    {
        public IEnumerable<PlaceCandidate> All => Stays.Concat(Sights).Concat(Food).Concat(Breakfast);
    }

    /// <summary>
    /// The destination's places: stays, sights, restaurants and breakfast spots, one search each, plus one per style
    /// (<paramref name="styles"/>, at most <see cref="MaxStyleSearches"/>), kept in memory for
    /// <c>Travel:PlacesCacheMinutes</c> so replacing a stop or changing the stay costs no new search. Sights drop tour
    /// sellers and visitor centres; <c>Styled</c> holds the ids the style searches found, which are planned first. Empty
    /// (source null) when no places provider is configured.
    /// </summary>
    private async Task<Pools> PoolsAsync(Destination d, string country, IReadOnlyList<string> styles, CancellationToken ct)
    {
        var key = $"travel:places:{d.Slug}:{string.Join(',', styles)}";
        if (cache.TryGetValue(key, out Pools? cached) && cached is not null)
        {
            return cached;
        }

        PlacesProviderStatus status;
        try
        {
            status = await places.GetStatusAsync(ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Couldn't reach the places provider for an itinerary.");
            return new Pools([], [], [], [], null, true, new HashSet<string>());
        }

        if (!status.IsConfigured)
        {
            return new Pools([], [], [], [], null, false, new HashSet<string>());
        }

        var failed = false;
        async Task<IReadOnlyList<PlaceCandidate>> SearchAsync(string text, int radius)
        {
            try
            {
                var found = await places.SearchAsync(new PlaceQuery(text, country, null, d.Latitude, d.Longitude, radius, "en", 20), ct);
                return [.. found.Where(p => p is { Latitude: not null, Longitude: not null }
                                            && p.BusinessStatus is not (PlaceBusinessStatus.ClosedPermanently or PlaceBusinessStatus.ClosedTemporarily))];
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                logger.LogWarning(ex, "A places search for an itinerary failed.");
                failed = true;
                return [];
            }
        }

        var stays = SearchAsync("hotels", 15_000);
        var sights = SearchAsync("tourist attractions", 25_000);
        var food = SearchAsync("restaurants", 10_000);
        var breakfast = SearchAsync("breakfast", 10_000);
        var styled = styles.Select(s => SearchAsync(TripStyles.SightSearch(s)!, 25_000)).ToList();
        await Task.WhenAll([stays, sights, food, breakfast, .. styled]);

        // One from each style in turn, so two styles share the days; then the general sights.
        var byStyle = styled.Select(s => s.Result.Where(IsSight).OrderByDescending(Score).ThenBy(p => p.ExternalId, StringComparer.Ordinal).ToList()).ToList();
        var leading = Enumerable.Range(0, byStyle.Count == 0 ? 0 : byStyle.Max(l => l.Count))
            .SelectMany(n => byStyle.Where(l => n < l.Count).Select(l => l[n]))
            .DistinctBy(p => p.ExternalId)
            .ToList();
        var allSights = leading.Concat((await sights).Where(IsSight)).DistinctBy(p => p.ExternalId).ToList();

        // The provider reaches well past the search radius. Keep to the destination itself when it has enough to see.
        var close = allSights.Where(p => Meters((d.Latitude, d.Longitude), Point(p)) <= CloseSightMeters).ToList();
        if (close.Count >= 6)
        {
            allSights = close;
            leading = [.. leading.Where(close.Contains)];
        }

        var pools = new Pools(await stays, allSights, await food, await breakfast, status.ProviderName ?? "places provider", failed,
            leading.Select(p => p.ExternalId).ToHashSet());
        if (!failed && options.Value.PlacesCacheMinutes > 0)
        {
            cache.Set(key, pools, TimeSpan.FromMinutes(options.Value.PlacesCacheMinutes));
        }

        return pools;
    }

    private static bool IsSight(PlaceCandidate p) => p.Category is null || !NotASight().IsMatch(p.Category);

    private async Task<PlaceCandidate?> LookupAsync(Pools pools, string id, CancellationToken ct)
    {
        if (pools.Source is null)
        {
            return null;
        }

        try
        {
            return await places.GetPlaceAsync(id, ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Couldn't load a picked place for an itinerary.");
            return null;
        }
    }

    /// <summary>
    /// Lays out the days one stop after another: a cursor in local time and the last known position. Each stop starts at
    /// its usual time or as soon as the traveller can get there, whichever is later.
    /// </summary>
    private sealed class Composer(
        Pools pools,
        Dictionary<string, PlaceCandidate> chosen,
        IReadOnlySet<string> avoid,
        PlaceCandidate? stay,
        (double Lat, double Lng) centre,
        List<string> warnings,
        int days)
    {
        private readonly HashSet<string> used = [.. chosen.Values.Select(p => p.ExternalId).Concat(stay is null ? [] : [stay.ExternalId])];

        /// <summary>
        /// The sights worth the trip, enough for its days and preferred over merely nearby ones: half from those
        /// matching the trip's styles (already in turn by style), half the best rated of the rest.
        /// </summary>
        private readonly HashSet<string> topSights =
        [
            .. pools.Sights.Where(p => pools.Styled.Contains(p.ExternalId)).Take(Math.Max(3, days * 3 / 2)).Select(p => p.ExternalId),
            .. pools.Sights.Where(p => !pools.Styled.Contains(p.ExternalId)).OrderByDescending(Score).ThenBy(p => p.ExternalId, StringComparer.Ordinal)
                .Take(pools.Styled.Count == 0 ? Math.Max(6, days * 3) : Math.Max(3, days * 3 / 2)).Select(p => p.ExternalId),
        ];

        private readonly Dictionary<string, IReadOnlyList<PlaceCandidate>> poolOf = [];
        private List<ItineraryItem> items = [];
        private DateTime cursor;
        private (double Lat, double Lng)? at;

        public (double Lat, double Lng)? StayPoint => stay is null ? null : Point(stay);

        public void StartDay(DateTime from, (double Lat, double Lng)? at)
        {
            items = [];
            cursor = from;
            this.at = at;
        }

        public void MoveTo(DateTime time) => cursor = TripClock.Later(cursor, time);

        /// <summary>When to set off home: a quarter of an hour after the last stop.</summary>
        public DateTime LeaveAt() => TripClock.RoundUp(cursor.AddMinutes(15), 5);

        public List<ItineraryItem> EndDay() => items;

        /// <summary>The journey. Without a start it has no times (no schedule is known). Afterwards the position is unknown.</summary>
        public void Travel(string slot, string title, DateTime? start, int minutes, string? note)
        {
            items.Add(new ItineraryItem(slot, ItineraryKinds.Travel, title, start, start?.AddMinutes(minutes), null, null, note, null, [], false));
            if (start is { } s)
            {
                cursor = s.AddMinutes(minutes);
            }

            at = null;
        }

        /// <summary>Check in or out at the stay (or a line without a place when none was found).</summary>
        public void StayStop(string slot, string title, TimeOnly target, int minutes, string note)
        {
            var leg = at is { } from && StayPoint is { } to && Meters(from, to) > 50 ? Leg(from, to) : null;
            var start = TripClock.Later(DateOnly.FromDateTime(cursor).ToDateTime(target), TripClock.RoundUp(cursor.AddMinutes(leg is null ? 0 : leg.Minutes + Buffer), 5));
            items.Add(new ItineraryItem(slot, ItineraryKinds.Stay, title, start, start.AddMinutes(minutes), stay is null ? null : ToPlace(stay, start), null,
                stay is null ? "No stay was found yet: choose one before you go." : note, leg, [], false));
            cursor = start.AddMinutes(minutes);
            at = StayPoint ?? at;
        }

        /// <summary>
        /// One meal or activity. False when it no longer fits (the day has moved past <paramref name="latest"/>) and the
        /// traveller hasn't picked a place for it.
        /// </summary>
        public bool Stop(string slot, string kind, string title, IReadOnlyList<PlaceCandidate> pool, TimeOnly target, TimeOnly? latest, int minutes)
        {
            var date = DateOnly.FromDateTime(cursor);
            var usual = date.ToDateTime(target);
            var isChosen = chosen.TryGetValue(slot, out var place);
            var soonest = TripClock.Later(usual, TripClock.RoundUp(cursor.AddMinutes(at is null ? 0 : 15), 5));
            if (latest is { } l && soonest > date.ToDateTime(l) && !isChosen)
            {
                return false;
            }

            poolOf[slot] = pool;
            place ??= Pick(pool, soonest, minutes, kind == ItineraryKinds.Activity, slot.EndsWith("-morning", StringComparison.Ordinal));
            if (place is null)
            {
                items.Add(new ItineraryItem(slot, kind, title, soonest, soonest.AddMinutes(minutes), null, null,
                    pool.Count == 0 ? "No place chosen yet." : "Nothing we found is open then: choose a place yourself.", null, [], false));
                cursor = soonest.AddMinutes(minutes);
                return true;
            }

            var leg = at is { } from ? Leg(from, Point(place)) : null;
            var start = TripClock.Later(usual, TripClock.RoundUp(cursor.AddMinutes(leg is null ? 0 : leg.Minutes + Buffer), 5));
            var end = start.AddMinutes(minutes);
            var open = TripClock.OpenThroughout(place.Periods, start, end);
            if (open == false)
            {
                warnings.Add($"{place.Name} isn't open for all of {TripClock.Clock(start)} to {TripClock.Clock(end)} on {start:dddd} by its regular hours.");
            }

            items.Add(new ItineraryItem(slot, kind, title, start, end, ToPlace(place, start),
                open switch { true => HoursStatus.Open, false => HoursStatus.Closed, null => HoursStatus.Unverified }, null, leg, [], isChosen));
            used.Add(place.ExternalId);
            cursor = end;
            at = Point(place);
            return true;
        }

        /// <summary>Free time until <paramref name="until"/> when there is at least an hour and a half of it; then back at the stay.</summary>
        public void Free(string slot, DateTime until)
        {
            if ((until - cursor).TotalMinutes < 90)
            {
                return;
            }

            items.Add(new ItineraryItem(slot, ItineraryKinds.Free, "Free time", cursor, until, null, null, "Rest, or wander near your stay.", null, [], false));
            cursor = until;
            at = StayPoint ?? at;
        }

        /// <summary>
        /// The best unused place that is not closed for the slot: of the few nearest to where the traveller is, the one
        /// with verified hours and the best rating. Sights prefer the destination's best ones: mornings go to the
        /// trip's styles and afternoons to the general sights, so a beach trip still sees the town.
        /// </summary>
        private PlaceCandidate? Pick(IReadOnlyList<PlaceCandidate> pool, DateTime start, int minutes, bool sights, bool styledFirst)
        {
            var from = at ?? StayPoint ?? centre;
            var eligible = pool
                .Where(p => !used.Contains(p.ExternalId) && !avoid.Contains(p.ExternalId))
                .Select(p => (Place: p, Open: TripClock.OpenThroughout(p.Periods, start, start.AddMinutes(minutes))))
                .Where(x => x.Open != false)
                .ToList();
            if (sights && eligible.Any(x => topSights.Contains(x.Place.ExternalId)))
            {
                eligible = [.. eligible.Where(x => topSights.Contains(x.Place.ExternalId))];
            }

            if (sights && eligible.Any(x => pools.Styled.Contains(x.Place.ExternalId) == styledFirst))
            {
                eligible = [.. eligible.Where(x => pools.Styled.Contains(x.Place.ExternalId) == styledFirst)];
            }

            return eligible
                .OrderBy(x => Meters(from, Point(x.Place)))
                .Take(sights ? 3 : 5)
                .OrderByDescending(x => x.Open == true)
                .ThenByDescending(x => Score(x.Place))
                .ThenBy(x => x.Place.ExternalId, StringComparer.Ordinal)
                .Select(x => x.Place)
                .FirstOrDefault();
        }

        /// <summary>Up to four other places per stop: unused anywhere in the trip, not closed for the slot, nearest first.</summary>
        public List<ItineraryDay> WithAlternatives(List<ItineraryDay> result) =>
        [
            .. result.Select(day => day with
            {
                Items =
                [
                    .. day.Items.Select(item =>
                    {
                        if (!poolOf.TryGetValue(item.Slot, out var pool) || item.Start is not { } start || item.End is not { } end)
                        {
                            return item;
                        }

                        var near = item.Place is { } p ? (p.Latitude, p.Longitude) : StayPoint ?? centre;
                        return item with
                        {
                            Alternatives =
                            [
                                .. pool.Where(x => !used.Contains(x.ExternalId) && !avoid.Contains(x.ExternalId) && TripClock.OpenThroughout(x.Periods, start, end) != false)
                                    .OrderBy(x => Meters(near, Point(x))).ThenBy(x => x.ExternalId, StringComparer.Ordinal)
                                    .Take(4).Select(x => ToPlace(x, start)),
                            ],
                        };
                    }),
                ],
            }),
        ];
    }
}
