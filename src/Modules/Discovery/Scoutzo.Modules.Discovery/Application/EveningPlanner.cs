using Scoutzo.BuildingBlocks.Markets;
using Scoutzo.Modules.Experiences.Contracts;
using Scoutzo.Modules.Ingestion.Contracts;
using Microsoft.Extensions.Logging;

namespace Scoutzo.Modules.Discovery.Application;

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

/// <summary>
/// Builds real combinations for multi-step ideas (e.g. dinner, then a movie): finds venues for the main step near the
/// viewer or area, then the best-rated place for each other step near that venue, and lays out a suggested timeline.
/// Venues and their details come from the places provider. Times are a suggested schedule and travel times are
/// estimates from distance; showtimes are not known, and the response says so.
/// </summary>
internal sealed class EveningPlanner(
    IPlacesProvider places,
    IExperienceQueries experiences,
    IMarkets markets,
    ILogger<EveningPlanner> logger)
{
    public const int MaxOptions = 6;
    private const int SearchRadius = 10_000;
    private const int PairRadius = 1_500;
    private const int WalkUpTo = 1_200;           // metres: walk below this, otherwise drive
    private const double WalkMetersPerMinute = 75; // ~4.5 km/h
    private const double DriveMetersPerMinute = 350; // ~21 km/h in city traffic
    private const int DriveBufferMinutes = 10;     // parking, getting in and out

    public Dictionary<string, string[]> Validate(CombinationRequest r)
    {
        var errors = new Dictionary<string, string[]>();
        if (r.ExperienceId is null || r.ExperienceId == Guid.Empty)
        {
            errors["experienceId"] = ["experienceId is required."];
        }

        if (r.Country is not null && markets.Find(r.Country.Trim()) is null)
        {
            errors["country"] = [$"country must be one of: {string.Join(", ", markets.All.Select(m => m.Country))}."];
        }

        if ((r.Latitude is null) != (r.Longitude is null) || r.Latitude is < -90 or > 90 || r.Longitude is < -180 or > 180)
        {
            errors["latitude"] = ["Send a valid latitude and longitude, or neither."];
        }

        if (r.City?.Length > 100 || r.Area?.Length > 100)
        {
            errors["area"] = ["city and area can be at most 100 characters."];
        }

        if (r.StartTime is not null && !TimeOnly.TryParseExact(r.StartTime, "HH:mm", out _))
        {
            errors["startTime"] = ["startTime must be HH:mm, e.g. 19:00."];
        }

        if (r.Options is < 1 or > MaxOptions)
        {
            errors["options"] = [$"options must be between 1 and {MaxOptions}."];
        }

        if (r.Cuisine is not null && CuisineSearch.Find(experiences, r.Cuisine) is null)
        {
            errors["cuisine"] = [$"Unknown cuisine '{r.Cuisine}'."];
        }

        return errors;
    }

    /// <returns>Null when the experience doesn't exist.</returns>
    public async Task<CombinationResponse?> PlanAsync(CombinationRequest r, CancellationToken ct)
    {
        var idea = (await experiences.GetSummariesAsync([r.ExperienceId!.Value], ct)).FirstOrDefault();
        var cuisine = CuisineSearch.Find(experiences, r.Cuisine);
        if (idea is null)
        {
            return null;
        }

        if (idea.Steps.Count < 2)
        {
            return new CombinationResponse(false, null, null, idea.Steps, [], ["This idea is a single stop; see the places list instead."]);
        }

        if (!places.IsConfigured)
        {
            return new CombinationResponse(false, null, null, idea.Steps, [],
                ["Combinations will appear once Scoutzo is connected to a licensed places provider."]);
        }

        var market = markets.Find(r.Country?.Trim()) ?? markets.All[0];
        var city = string.IsNullOrWhiteSpace(r.City) ? null : r.City.Trim();
        var area = string.IsNullOrWhiteSpace(r.Area) ? null : r.Area.Trim();
        var lat = r.Latitude is { } la ? Math.Round(la, 3) : (double?)null;
        var lng = r.Longitude is { } lo ? Math.Round(lo, 3) : (double?)null;
        var where = area is null ? city : city is null || area.Contains(city, StringComparison.OrdinalIgnoreCase) ? area : $"{area}, {city}";
        var nearViewer = area is null && lat is not null;
        if (!nearViewer && where is null)
        {
            return new CombinationResponse(true, places.ProviderName, null, idea.Steps, [], ["Share your location or pick an area to plan this."]);
        }

        // The longest step anchors the plan (e.g. the cinema for dinner + a movie); the others are found near it.
        var anchorIndex = idea.Steps.Select((s, i) => (s, i)).OrderByDescending(x => x.s.Minutes).ThenBy(x => x.i).First().i;
        var anchorStep = idea.Steps[anchorIndex];

        try
        {
            var anchors = (await places.SearchAsync(new PlaceQuery(CuisineSearch.Apply(anchorStep.PlaceSearch, cuisine), market.Country, where,
                    nearViewer ? lat : null, nearViewer ? lng : null, SearchRadius, "en", 10), ct))
                .Where(p => p.Latitude is not null && p.Longitude is not null)
                .Select(p => WithDistance(p, lat, lng))
                .OrderBy(p => p.DistanceMeters ?? int.MaxValue)
                .Take(r.Options ?? 3)
                .ToList();

            // Cost: one search per other step, around all the anchors at once (not one per anchor), then pair locally.
            // Dinner + a movie is 2 searches, not 4.
            var partners = new Dictionary<int, IReadOnlyList<PlaceCandidate>>();
            if (anchors.Count > 0)
            {
                var centreLat = anchors.Average(a => a.Place.Latitude!.Value);
                var centreLng = anchors.Average(a => a.Place.Longitude!.Value);
                var spread = anchors.Max(a => NearbyPlacesService.DistanceMeters(centreLat, centreLng, a.Place.Latitude!.Value, a.Place.Longitude!.Value));
                var radius = (int)Math.Min(50_000, spread + PairRadius);
                for (var i = 0; i < idea.Steps.Count; i++)
                {
                    if (i != anchorIndex)
                    {
                        partners[i] = await places.SearchAsync(new PlaceQuery(CuisineSearch.Apply(idea.Steps[i].PlaceSearch, cuisine), market.Country, null,
                            Math.Round(centreLat, 3), Math.Round(centreLng, 3), radius, "en", 20), ct);
                    }
                }
            }

            // Each option prefers places the earlier options didn't use, so the choices are real alternatives.
            var used = new HashSet<string>();
            var options = anchors.Select(anchor =>
            {
                var stops = new NearbyPlace?[idea.Steps.Count];
                stops[anchorIndex] = anchor;
                foreach (var (i, candidates) in partners)
                {
                    var located = candidates
                        .Where(p => p.ExternalId != anchor.Place.ExternalId && p.Latitude is not null && p.Longitude is not null)
                        .Select(p => (Place: p, Meters: NearbyPlacesService.DistanceMeters(anchor.Place.Latitude!.Value, anchor.Place.Longitude!.Value, p.Latitude!.Value, p.Longitude!.Value)))
                        .ToList();
                    // Best-rated within walking range of the anchor; otherwise the closest within a short drive.
                    var unused = located.Where(x => !used.Contains(x.Place.ExternalId)).ToList();
                    var pool = unused.Any(x => x.Meters <= PairRadius * 2) ? unused : located;
                    var pick = pool.Where(x => x.Meters <= PairRadius).OrderByDescending(x => PairScore(x.Place, anchor.Place)).FirstOrDefault().Place
                               ?? pool.Where(x => x.Meters <= PairRadius * 2).OrderBy(x => x.Meters).FirstOrDefault().Place;
                    if (pick is not null)
                    {
                        used.Add(pick.ExternalId);
                    }
                    stops[i] = pick is null ? null : WithDistance(pick, lat, lng);
                }

                return stops.All(s => s is not null) ? Timeline(idea.Steps, stops!, r.StartTime) : null;
            }).ToList();

            var notes = new List<string>
            {
                "Times are a suggested schedule. Travel times are estimated from the distance between places, not live traffic.",
            };
            if (idea.Steps.Any(s => s.PlaceSearch.Contains("movie", StringComparison.OrdinalIgnoreCase)))
            {
                notes.Add("Scoutzo doesn't have showtimes yet: check the cinema's own site for a show around the suggested time.");
            }

            var found = options.OfType<CombinationOption>().ToList();
            if (found.Count == 0)
            {
                notes.Add("No complete combination was found nearby. Try another area.");
            }

            return new CombinationResponse(true, places.ProviderName, nearViewer ? "your location" : where, idea.Steps, found, notes);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Places provider {Provider} failed while planning a combination.", places.ProviderName);
            return new CombinationResponse(true, places.ProviderName, null, idea.Steps, [], ["Combinations couldn't be loaded right now. Please try again shortly."]);
        }
    }

    /// <summary>Good and close to the anchor: rating weighted by how many people rated it, minus distance.</summary>
    internal static double PairScore(PlaceCandidate p, PlaceCandidate anchor)
    {
        var rating = (p.Rating ?? 3.0) * Math.Log10((p.RatingCount ?? 0) + 10);
        var km = NearbyPlacesService.DistanceMeters(anchor.Latitude!.Value, anchor.Longitude!.Value, p.Latitude!.Value, p.Longitude!.Value) / 1000;
        return rating - (km * 1.5);
    }

    internal static CombinationOption Timeline(IReadOnlyList<IdeaStep> steps, IReadOnlyList<NearbyPlace> stops, string? startTime)
    {
        var at = startTime is not null && TimeOnly.TryParseExact(startTime, "HH:mm", out var s) ? s : new TimeOnly(19, 0);
        var result = new List<CombinationStop>();
        for (var i = 0; i < steps.Count; i++)
        {
            TravelLeg? leg = null;
            if (i > 0)
            {
                leg = Travel(stops[i - 1].Place, stops[i].Place);
                at = RoundUpToQuarter(at.AddMinutes(leg.Minutes));
            }

            var end = at.AddMinutes(steps[i].Minutes);
            var isMovie = steps[i].PlaceSearch.Contains("movie", StringComparison.OrdinalIgnoreCase);
            result.Add(new CombinationStop(steps[i].Label, stops[i], at.ToString("HH:mm"), end.ToString("HH:mm"), leg,
                isMovie ? $"Pick a show starting around {at.ToString("h:mm tt", System.Globalization.CultureInfo.InvariantCulture)}; showtimes aren't confirmed." : null));
            at = end;
        }

        return new CombinationOption(result);
    }

    internal static TravelLeg Travel(PlaceCandidate from, PlaceCandidate to)
    {
        var meters = (int)Math.Round(NearbyPlacesService.DistanceMeters(from.Latitude!.Value, from.Longitude!.Value, to.Latitude!.Value, to.Longitude!.Value));
        return meters <= WalkUpTo
            ? new TravelLeg(meters, Math.Max(2, (int)Math.Ceiling(meters / WalkMetersPerMinute)), "walk")
            : new TravelLeg(meters, (int)Math.Ceiling(meters / DriveMetersPerMinute) + DriveBufferMinutes, "drive");
    }

    private static TimeOnly RoundUpToQuarter(TimeOnly t)
    {
        var minutes = (int)Math.Ceiling(t.ToTimeSpan().TotalMinutes / 15) * 15;
        return TimeOnly.FromTimeSpan(TimeSpan.FromMinutes(minutes % (24 * 60)));
    }

    private static NearbyPlace WithDistance(PlaceCandidate p, double? lat, double? lng) =>
        new(p, lat is not null && p.Latitude is { } plat && p.Longitude is { } plng
            ? (int)Math.Round(NearbyPlacesService.DistanceMeters(lat.Value, lng!.Value, plat, plng))
            : null);
}
