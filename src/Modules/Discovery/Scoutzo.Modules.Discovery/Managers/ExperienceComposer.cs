using System.Security.Cryptography;
using System.Text;
using Scoutzo.BuildingBlocks.Security;
using Scoutzo.Modules.Availability.Contracts;
using Scoutzo.Modules.Users.Contracts;
using Scoutzo.Modules.Catalog.Contracts;
using Scoutzo.Modules.Discovery.BusinessObjects;
using Scoutzo.Modules.Experiences.Contracts;
using Scoutzo.Modules.Ingestion.Contracts;
using Microsoft.Extensions.Logging;

namespace Scoutzo.Modules.Discovery.Managers;

/// <summary>
/// Composes real, feasible plans for one experience template (Dynamic Experience spec §16, Routing &amp; Weather spec §3):
/// fixed-time anchors first (a screening), then nearby venues that are open for their whole slot, joined by travel times
/// from the routing provider (or labelled estimates) and checked against the template's rules and the forecast. Up to three
/// distinct candidates, best first. Nothing is invented: a missing capability makes the result "idea only", unknown hours
/// and prices are said to be unknown, and generations are not written to SQL.
/// </summary>
internal sealed partial class ExperienceComposer(
    IExperienceTemplates templates,
    IExperienceQueries experiences,
    ExperienceContextManager contexts,
    IPlacesProvider places,
    IShowtimeProvider showtimes,
    IWeatherProvider weather,
    ILiveDataCoverage coverage,
    ICatalogQueries catalog,
    IWatchOptions watchOptions,
    ICurrentUser currentUser,
    IUserPreferencesQueries userPreferences,
    NowShowingManager nowShowing,
    TravelTimes travel,
    TimeProvider time,
    ILogger<ExperienceComposer> logger)
{
    public const int MaxCandidates = 3;
    public const int DaysAhead = 6;
    private const int SearchRadius = 10_000;
    private const int PartnerRadius = 3_000;
    private const int Shortlist = 5;
    private const int TriesPerStep = 3;
    private const int DefaultArrivalBuffer = 15;
    private const int DefaultTravelBuffer = 10;

    public async Task<Dictionary<string, string[]>> ValidateAsync(GenerateRequest r, CancellationToken ct)
    {
        var errors = contexts.Validate(new ContextRequest(r.Country, r.Region, r.City, r.Latitude, r.Longitude, r.TimeZone));
        if (string.IsNullOrWhiteSpace(r.TemplateSlug) || await templates.GetAsync(r.TemplateSlug, null, ct) is null)
        {
            errors["templateSlug"] = ["templateSlug must be an active template (see GET /api/experiences/templates)."];
        }

        if (r.Date is not null && PlanClock.ParseDate(r.Date) is null)
        {
            errors["date"] = ["date must be yyyy-MM-dd."];
        }

        if ((r.Start is not null && PlanClock.ParseTime(r.Start) is null) || (r.End is not null && PlanClock.ParseTime(r.End) is null))
        {
            errors["start"] = ["start and end must be HH:mm."];
        }

        if (r.PartySize is < 1 or > 20)
        {
            errors["partySize"] = ["partySize must be 1–20."];
        }

        if (r.Budget is <= 0 or > 1_000_000)
        {
            errors["budget"] = ["budget must be a positive amount."];
        }

        if (r.Language is not null && (r.Language.Length != 2 || !r.Language.All(char.IsAsciiLetterLower)))
        {
            errors["language"] = ["language must be an ISO 639-1 code, e.g. en."];
        }

        if (r.Genre is not null && (r.Genre.Length is 0 or > 40 || !r.Genre.All(c => char.IsAsciiLetterLower(c) || c == '-')))
        {
            errors["genre"] = ["genre must be a genre code, e.g. comedy."];
        }

        if (r.Cuisine is not null && CuisineSearch.Find(await experiences.GetVocabularyAsync(ct), r.Cuisine) is null)
        {
            errors["cuisine"] = [$"Unknown cuisine '{r.Cuisine}'."];
        }

        return errors;
    }

    /// <summary>Call only after <see cref="ValidateAsync"/> returned no errors.</summary>
    public async Task<GenerateResponse> GenerateAsync(GenerateRequest r, CancellationToken ct)
    {
        var template = (await templates.GetAsync(r.TemplateSlug!, null, ct))!;
        var context = await contexts.ResolveAsync(new ContextRequest(r.Country, r.Region, r.City, r.Latitude, r.Longitude, r.TimeZone), ct);
        GenerateResponse Result(CandidateStatus status, IReadOnlyList<ExperienceCandidate> candidates, IReadOnlyList<ExperienceCapability> missing, string? note) =>
            new(context, template.Slug, template.Version, template.Name, status, candidates, missing, note);

        var zone = LocalClock.FindTimeZone(context.TimeZone)!;
        var nowLocal = TimeZoneInfo.ConvertTime(time.GetUtcNow(), zone).DateTime;
        var today = DateOnly.FromDateTime(nowLocal);
        var date = PlanClock.ParseDate(r.Date) ?? today;
        if (date < today || date > today.AddDays(DaysAhead))
        {
            return Result(CandidateStatus.IdeaOnly, [], [], $"Plans can be made for today and the next {DaysAhead} days.");
        }

        var missing = await MissingAsync(template, context.Country, ct);
        if (template.Setting == ExperienceSetting.AtHome)
        {
            var (films, filmNote) = await AtHomeAsync(template, context, r, date, today, nowLocal, ct);
            return Result(films.Count == 0 ? CandidateStatus.IdeaOnly
                : films.Any(f => f.Status == CandidateStatus.Ready) ? CandidateStatus.Ready : CandidateStatus.Partial,
                films, films.Count > 0 ? [] : [ExperienceCapability.Streaming], filmNote);
        }

        if (context.Latitude is not { } lat || context.Longitude is not { } lng)
        {
            return Result(CandidateStatus.IdeaOnly, [], missing, "Choose a city or share your location to plan this.");
        }

        if (missing.Contains(ExperienceCapability.Places))
        {
            return Result(CandidateStatus.IdeaOnly, [], missing, "Places aren't connected here yet, so this can only be an idea.");
        }

        var window = Window(template, r, date, today, nowLocal);
        if (window is null)
        {
            return Result(CandidateStatus.IdeaOnly, [], missing, "It's too late to start this today. Pick another day or time.");
        }

        var settings = new Settings(template, context, zone, date, window.Value.Start, window.Value.End,
            r.Mode ?? TravelMode.Car, CuisineSearch.Find(await experiences.GetVocabularyAsync(ct), r.Cuisine), (lat, lng),
            await ForecastAsync(template, context, lat, lng, date, today, ct));

        List<Draft> drafts;
        string? note = null;
        var anchor = template.Steps.FirstOrDefault(s => s.FixedStart && s.Kind == TemplateStepKind.Screening);
        if (anchor is not null && !missing.Contains(ExperienceCapability.Screenings))
        {
            (drafts, note) = await AroundScreeningAsync(settings, anchor, r.TitleId, ct);
        }
        else
        {
            drafts = await InSequenceAsync(settings, ct);
            if (anchor is not null)
            {
                // No showtimes here: venues only, without times (never a made-up screening).
                drafts = [.. drafts.Select(d => d.WithoutTimes(anchor.Key))];
                note = "Showtimes aren't available here, so this is an idea: pick a show on the cinema's site.";
            }
        }

        var candidates = Rank(drafts, settings, r).ToList();
        var status = candidates.Count == 0
            ? CandidateStatus.IdeaOnly
            : candidates.All(c => c.Status == CandidateStatus.IdeaOnly) ? CandidateStatus.IdeaOnly
            : candidates.Any(c => c.Status == CandidateStatus.Ready) ? CandidateStatus.Ready : CandidateStatus.Partial;
        note ??= candidates.Count == 0 ? $"Nothing nearby fits {template.Name.ToLowerInvariant()} at these times. Try another time or day." : null;
        return Result(status, candidates, missing, note);
    }

    // ------------------------------------------------------------------ composition

    /// <summary>Venues one after another, each open for its slot, joined by travel (activity &amp; food, market &amp; brunch ...).</summary>
    private async Task<List<Draft>> InSequenceAsync(Settings s, CancellationToken ct)
    {
        var steps = s.Template.Steps;
        var first = await SearchAsync(s, steps[0], s.Point, SearchRadius, 10, ct);
        var shortlist = first.OrderByDescending(p => VenueScore(p, s.Point)).Take(Shortlist).ToList();
        if (shortlist.Count == 0)
        {
            return [];
        }

        var centre = Centre(shortlist);
        var partners = new Dictionary<string, IReadOnlyList<PlaceCandidate>>();
        foreach (var step in steps.Skip(1).Where(st => st.Kind == TemplateStepKind.Place || st.Kind == TemplateStepKind.Screening))
        {
            partners[step.Key] = await SearchAsync(s, step, centre, PartnerRadius, 20, ct);
        }

        var drafts = new List<Draft>();
        foreach (var venue in shortlist)
        {
            var draft = new Draft(s);
            var at = s.Start;
            if (!draft.AddPlace(steps[0], venue, at, at.AddMinutes(steps[0].DefaultMinutes), required: true))
            {
                continue;
            }

            var ok = true;
            foreach (var step in steps.Skip(1))
            {
                var placed = false;
                foreach (var partner in Nearest(partners.GetValueOrDefault(step.Key) ?? [], draft.LastPoint, exclude: draft.VenueIds).Take(TriesPerStep))
                {
                    var leg = await LegAsync(s, draft.LastKey, step.Key, draft.LastPoint, Point(partner), draft.LastEnd, s.TravelBuffer, ct);
                    var start = PlanClock.RoundUp(draft.LastEnd.AddMinutes(leg.Minutes + leg.BufferMinutes), 5);
                    if (draft.AddPlace(step, partner, start, start.AddMinutes(step.DefaultMinutes), step.Required, leg))
                    {
                        placed = true;
                        break;
                    }
                }

                if (!placed)
                {
                    if (step.Required)
                    {
                        ok = false;
                        break;
                    }

                    draft.Skip(step, $"No {step.Label.ToLowerInvariant()} place open nearby at that time.");
                }
            }

            if (ok)
            {
                drafts.Add(draft);
            }
        }

        return drafts;
    }

    /// <summary>
    /// Dinner &amp; a movie: real screenings first (the anchor), then a restaurant near each cinema timed backwards from the show
    /// (dinner, travel, arrival buffer), then dessert after the film if somewhere is open.
    /// </summary>
    private async Task<(List<Draft> Drafts, string? Note)> AroundScreeningAsync(Settings s, TemplateStepInfo anchor, Guid? titleId, CancellationToken ct)
    {
        var film = await FilmAsync(s, titleId, ct);
        if (film is null)
        {
            return ([], "No films are listed at cinemas near you right now.");
        }

        ShowtimeResult? listing;
        try
        {
            listing = await showtimes.SearchAsync(new ShowtimeQuery(s.Context.Country, film.Value.Imdb, film.Value.Title, s.Date,
                s.Point.Lat, s.Point.Lng, 10), ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Showtimes failed while composing.");
            return ([], "Showtimes couldn't be loaded right now. Please try again shortly.");
        }

        if (listing?.FilmId is null || listing.Cinemas.Count == 0)
        {
            return ([], $"{film.Value.Title} isn't listed at cinemas near you on this date.");
        }

        var steps = s.Template.Steps;
        var before = steps.TakeWhile(st => st.Key != anchor.Key).ToList();
        var after = steps.SkipWhile(st => st.Key != anchor.Key).Skip(1).ToList();
        var dinner = before.FirstOrDefault();
        var earliestShow = s.Start.AddMinutes((dinner?.MinMinutes ?? 0) + DefaultTravelBuffer + s.ArrivalBuffer);
        var latestShow = s.End.AddMinutes(-anchor.MinMinutes);
        var shows = listing.Cinemas
            .Where(c => c.Latitude is not null && c.Longitude is not null)
            .Select(c => (Cinema: c, Show: c.Formats
                .SelectMany(f => f.Screenings.Select(x => (Format: f.Name, x.Start, x.End)))
                .Select(x => (x.Format, Start: ShowTime(s.Date, x.Start), End: x.End is null ? (DateTime?)null : ShowTime(s.Date, x.End)))
                .Where(x => x.Start >= earliestShow && x.Start <= latestShow)
                .OrderBy(x => x.Start)
                .FirstOrDefault()))
            .Where(x => x.Show.Format is not null)
            .OrderBy(x => NearbyPlacesManager.DistanceMeters(s.Point.Lat, s.Point.Lng, x.Cinema.Latitude!.Value, x.Cinema.Longitude!.Value))
            .Take(Shortlist)
            .ToList();
        if (shows.Count == 0)
        {
            return ([], $"No screenings of {film.Value.Title} near you fit those times.");
        }

        // Cinemas can be far apart: search around each one, sharing a search between cinemas within 2 km of each other.
        shows = shows.Take(MaxCandidates).ToList();
        var nearby = new NearbySearches(this, s, ct);

        var drafts = new List<Draft>();
        foreach (var (cinema, show) in shows)
        {
            var cinemaPoint = (cinema.Latitude!.Value, cinema.Longitude!.Value);
            var showEnd = show.End is { } e && e > show.Start ? e : show.Start.AddMinutes(anchor.DefaultMinutes);
            var draft = new Draft(s);
            if (dinner is not null)
            {
                var placed = false;
                foreach (var restaurant in Nearest(await nearby.AroundAsync(dinner, cinemaPoint), cinemaPoint, exclude: new HashSet<string>()).Take(TriesPerStep))
                {
                    var departure = show.Start.AddMinutes(-s.ArrivalBuffer - 20);
                    var leg = await LegAsync(s, dinner.Key, anchor.Key, Point(restaurant), cinemaPoint, departure, s.ArrivalBuffer, ct);
                    var dinnerEnd = RoundDown(show.Start.AddMinutes(-s.ArrivalBuffer - leg.Minutes), 5);
                    var dinnerStart = dinnerEnd.AddMinutes(-dinner.DefaultMinutes);
                    if (dinnerStart < s.Start)
                    {
                        dinnerStart = PlanClock.RoundUp(s.Start, 5);
                    }

                    if ((dinnerEnd - dinnerStart).TotalMinutes < dinner.MinMinutes)
                    {
                        continue;
                    }

                    if (draft.AddPlace(dinner, restaurant, dinnerStart, dinnerEnd, required: true))
                    {
                        draft.AddLeg(leg);
                        placed = true;
                        break;
                    }
                }

                if (!placed)
                {
                    continue;
                }
            }

            draft.AddScreening(anchor, cinema, film.Value, listing, show.Format!, show.Start, showEnd);
            foreach (var step in after)
            {
                var placed = false;
                foreach (var place in Nearest(await nearby.AroundAsync(step, cinemaPoint), cinemaPoint, exclude: draft.VenueIds).Take(TriesPerStep))
                {
                    var leg = await LegAsync(s, draft.LastKey, step.Key, draft.LastPoint, Point(place), draft.LastEnd, s.TravelBuffer, ct);
                    var start = PlanClock.RoundUp(draft.LastEnd.AddMinutes(leg.Minutes + leg.BufferMinutes), 5);
                    if (start.AddMinutes(step.MinMinutes) <= s.End.AddMinutes(60)
                        && draft.AddPlace(step, place, start, start.AddMinutes(step.DefaultMinutes), step.Required, leg))
                    {
                        placed = true;
                        break;
                    }
                }

                if (!placed)
                {
                    draft.Skip(step, $"No {step.Label.ToLowerInvariant()} place open nearby after the film.");
                }
            }

            drafts.Add(draft);
        }

        return (drafts, null);
    }

    // ------------------------------------------------------------------ ranking and output

    /// <summary>
    /// Spec §9 score: 0.30 preference match, 0.25 schedule fit, 0.20 budget fit (neutral: prices aren't published), 0.15
    /// travel, 0.10 quality. Distinct first venues; labels Best match, Value (cheaper price level), Another option.
    /// </summary>
    private IEnumerable<ExperienceCandidate> Rank(List<Draft> drafts, Settings s, GenerateRequest r)
    {
        var scored = drafts
            .Select(d => (Draft: d, Score: 0.30 + 0.25 * d.ScheduleFit(s.Start) + 0.20 * 0.5 + 0.15 * d.TravelFit + 0.10 * d.Quality))
            .OrderByDescending(x => x.Score).ThenBy(x => x.Draft.Key, StringComparer.Ordinal)
            .ToList();
        var picked = new List<(Draft Draft, string Label)>();
        var firstVenues = new HashSet<string>();
        foreach (var (draft, _) in scored)
        {
            if (picked.Count == MaxCandidates)
            {
                break;
            }

            if (firstVenues.Add(draft.FirstVenue))
            {
                picked.Add((draft, picked.Count switch { 0 => "Best match", 1 => "Another option", _ => "Third option" }));
            }
        }

        // "Value": the cheapest (by the provider's price level) of the others, when it is cheaper than the best match.
        if (picked.Count > 1)
        {
            var best = picked[0].Draft.PriceLevel ?? int.MaxValue;
            var value = picked.Skip(1).Where(p => p.Draft.PriceLevel < best).OrderBy(p => p.Draft.PriceLevel).FirstOrDefault();
            if (value.Draft is not null)
            {
                var i = picked.IndexOf(value);
                picked[i] = (value.Draft, "Value");
            }
        }

        var expires = time.GetUtcNow().Add(s.Template.Steps.Any(st => st.FixedStart) ? TimeSpan.FromMinutes(30) : TimeSpan.FromHours(2));
        return picked.Select(p => p.Draft.ToCandidate(p.Label, r.Budget, expires));
    }

    // ------------------------------------------------------------------ helpers

    private async Task<List<ExperienceCapability>> MissingAsync(ExperienceTemplateInfo template, string country, CancellationToken ct)
    {
        var supported = (await coverage.GetCoverageAsync(country, ct)).Capabilities.Where(c => c.Supported).Select(c => c.Capability).ToHashSet();
        var placesOn = (await places.GetStatusAsync(ct)).IsConfigured;
        return [.. template.Steps.Where(st => st.Required && st.Capability is not null).Select(st => st.Capability!.Value).Distinct()
            .Where(c => c switch
            {
                ExperienceCapability.Places => !placesOn,
                ExperienceCapability.Screenings => !supported.Contains(LiveDataCapability.Showtimes),
                ExperienceCapability.Events => !supported.Contains(LiveDataCapability.EventSearch),
                ExperienceCapability.Routes => !supported.Contains(LiveDataCapability.Routes),
                ExperienceCapability.Weather => !supported.Contains(LiveDataCapability.Weather),
                ExperienceCapability.Streaming => false, // the availability feed; an empty answer says so
                _ => true,
            })];
    }

    /// <summary>When the plan may run: requested or default start (never in the past), within the template's time window.</summary>
    internal static (DateTime Start, DateTime End)? Window(ExperienceTemplateInfo template, GenerateRequest r, DateOnly date, DateOnly today, DateTime nowLocal)
    {
        var windowRule = template.Rules.FirstOrDefault(x => x.Rule == "time-window");
        var windowStart = PlanClock.ParseTime(windowRule?.Parameters.FirstOrDefault(p => p.Name == "start")?.Value);
        var windowEnd = PlanClock.ParseTime(windowRule?.Parameters.FirstOrDefault(p => p.Name == "end")?.Value);
        var day = date.ToDateTime(TimeOnly.MinValue);
        var start = PlanClock.ParseTime(r.Start) is { } requested ? day.Add(requested.ToTimeSpan()) : day.Add((windowStart ?? new TimeOnly(18, 0)).ToTimeSpan());
        if (date == today && start < nowLocal.AddMinutes(15))
        {
            start = PlanClock.RoundUp(nowLocal.AddMinutes(15), 15);
        }

        if (windowStart is { } ws && start < day.Add(ws.ToTimeSpan()))
        {
            start = day.Add(ws.ToTimeSpan());
        }

        var end = PlanClock.ParseTime(r.End) is { } until ? day.Add(until.ToTimeSpan()) : start.AddHours(6);
        if (end <= start)
        {
            end = end.AddDays(1); // e.g. until 00:30
        }

        var cap = windowEnd is { } we ? day.Add(we.ToTimeSpan()) : day.AddHours(25); // 1 am next day at the latest
        end = end > cap ? cap : end;
        var minimum = template.Steps.Where(st => st.Required).Sum(st => st.MinMinutes);
        return end - start >= TimeSpan.FromMinutes(minimum) ? (start, end) : null;
    }

    private async Task<WeatherForecast?> ForecastAsync(ExperienceTemplateInfo template, ExperienceContext context, double lat, double lng,
        DateOnly date, DateOnly today, CancellationToken ct)
    {
        if (template.Setting == ExperienceSetting.AtHome)
        {
            return null;
        }

        try
        {
            return await weather.ForecastAsync(context.Country, lat, lng, date.DayNumber - today.DayNumber + 1, ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Weather failed while composing; continuing without it.");
            return null;
        }
    }

    private async Task<(Guid? Id, string Title, string? Imdb)?> FilmAsync(Settings s, Guid? titleId, CancellationToken ct)
    {
        if (titleId is { } id && (await catalog.GetSummariesAsync([id], ct)).FirstOrDefault() is { Kind: "movie" } chosen)
        {
            return (chosen.Id, chosen.Title, await catalog.GetExternalIdAsync(chosen.Id, "imdb", ct));
        }

        var showing = await nowShowing.GetAsync(new NowShowingRequest(s.Context.Country, s.Context.City, s.Point.Lat, s.Point.Lng), ct);
        if (showing.Titles.FirstOrDefault() is not { } popular)
        {
            return null;
        }

        return (popular.Id, popular.Title, await catalog.GetExternalIdAsync(popular.Id, "imdb", ct));
    }

    private async Task<IReadOnlyList<PlaceCandidate>> SearchAsync(Settings s, TemplateStepInfo step, (double Lat, double Lng) near, int radius,
        int limit, CancellationToken ct)
    {
        var phrase = step.PlaceSearch ?? step.Label.ToLowerInvariant();
        if (CuisineSearch.Applies(phrase))
        {
            phrase = CuisineSearch.Apply(phrase, s.Cuisine);
        }

        try
        {
            return [.. (await places.SearchAsync(new PlaceQuery(phrase, s.Context.Country, null, Math.Round(near.Lat, 3), Math.Round(near.Lng, 3),
                    radius, "en", limit), ct))
                .Where(p => p.Latitude is not null && p.Longitude is not null)];
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Places search failed while composing.");
            return [];
        }
    }

    private Task<PlanLeg> LegAsync(Settings s, string from, string to, (double, double) a, (double, double) b, DateTime departLocal,
        int buffer, CancellationToken ct) =>
        travel.LegAsync(s.Context.Country, from, to, a, b, s.Mode, PlanClock.ToUtc(departLocal, s.Zone) ?? time.GetUtcNow(), buffer, ct);

    private static double VenueScore(PlaceCandidate p, (double Lat, double Lng) from)
    {
        var distance = NearbyPlacesManager.DistanceMeters(from.Lat, from.Lng, p.Latitude!.Value, p.Longitude!.Value);
        return (p.Rating ?? 3.5) / 5 * 0.6 + Math.Max(0, 1 - distance / SearchRadius) * 0.4;
    }

    private static IEnumerable<PlaceCandidate> Nearest(IReadOnlyList<PlaceCandidate> list, (double Lat, double Lng) from, IReadOnlySet<string> exclude) =>
        list.Where(p => !exclude.Contains(p.ExternalId))
            .Select(p => (Place: p, Distance: NearbyPlacesManager.DistanceMeters(from.Lat, from.Lng, p.Latitude!.Value, p.Longitude!.Value)))
            .Where(x => x.Distance <= PartnerRadius)
            .OrderBy(x => x.Distance - (x.Place.Rating ?? 3.5) * 150) // a much better rating is worth a short extra walk
            .Select(x => x.Place);

    private static (double Lat, double Lng) Centre(IReadOnlyList<PlaceCandidate> list) =>
        (list.Average(p => p.Latitude!.Value), list.Average(p => p.Longitude!.Value));

    private static (double Lat, double Lng) Point(PlaceCandidate p) => (p.Latitude!.Value, p.Longitude!.Value);

    private static DateTime RoundDown(DateTime value, int minutes)
    {
        var ticks = TimeSpan.FromMinutes(minutes).Ticks;
        return new DateTime(value.Ticks / ticks * ticks, value.Kind);
    }

    /// <summary>A screening's local time on the plan date; times before 5 am belong to that night (after midnight).</summary>
    private static DateTime ShowTime(DateOnly date, string hhmm)
    {
        var t = PlanClock.ParseTime(hhmm)!.Value;
        var at = date.ToDateTime(t);
        return t.Hour < 5 ? at.AddDays(1) : at;
    }

    /// <summary>Place searches for a step around several points, reusing one when a point is within 2 km of an earlier one.</summary>
    private sealed class NearbySearches(ExperienceComposer composer, Settings s, CancellationToken ct)
    {
        private const int ShareWithinMeters = 2_000;
        private readonly List<(string Step, (double Lat, double Lng) At, IReadOnlyList<PlaceCandidate> Places)> done = [];

        public async Task<IReadOnlyList<PlaceCandidate>> AroundAsync(TemplateStepInfo step, (double Lat, double Lng) at)
        {
            var reuse = done.FirstOrDefault(d => d.Step == step.Key
                && NearbyPlacesManager.DistanceMeters(d.At.Lat, d.At.Lng, at.Lat, at.Lng) <= ShareWithinMeters);
            if (reuse.Places is not null)
            {
                return reuse.Places;
            }

            var found = await composer.SearchAsync(s, step, at, PartnerRadius, 20, ct);
            done.Add((step.Key, at, found));
            return found;
        }
    }

    /// <summary>Everything a composition needs, resolved once.</summary>
    private sealed record Settings(
        ExperienceTemplateInfo Template,
        ExperienceContext Context,
        TimeZoneInfo Zone,
        DateOnly Date,
        DateTime Start,
        DateTime End,
        TravelMode Mode,
        CuisineItem? Cuisine,
        (double Lat, double Lng) Point,
        WeatherForecast? Forecast)
    {
        public int ArrivalBuffer => Minutes("arrival-buffer") ?? DefaultArrivalBuffer;

        public int TravelBuffer => Minutes("travel-buffer") ?? DefaultTravelBuffer;

        public IReadOnlySet<string> OutdoorSteps { get; } = Template.Rules.FirstOrDefault(x => x.Rule == "outdoor")?.Parameters
            .FirstOrDefault(p => p.Name == "steps")?.Value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .ToHashSet() ?? [];

        private int? Minutes(string rule) =>
            int.TryParse(Template.Rules.FirstOrDefault(x => x.Rule == rule)?.Parameters.FirstOrDefault(p => p.Name == "minutes")?.Value, out var m) ? m : null;
    }

    /// <summary>A candidate being built: steps in order, legs between them, warnings and reasons.</summary>
    private sealed class Draft(Settings s)
    {
        private readonly List<CandidateStep> steps = [];
        private readonly List<PlanLeg> legs = [];
        private readonly List<string> warnings = [];
        private readonly List<string> reasons = [];
        private readonly List<double> ratings = [];
        private readonly List<int> priceLevels = [];
        private readonly HashSet<string> venues = [];
        private bool ideaOnly;

        public string LastKey { get; private set; } = "";

        public (double Lat, double Lng) LastPoint { get; private set; } = s.Point;

        public DateTime LastEnd { get; private set; } = s.Start;

        public IReadOnlySet<string> VenueIds => venues;

        public string FirstVenue => steps.FirstOrDefault(x => x.Place is not null)?.Place?.ExternalId ?? "";

        public string Key => string.Join('|', steps.Select(x => x.Place?.ExternalId ?? x.Screening?.CinemaId ?? x.Key)) + "|" + steps.FirstOrDefault()?.Start;

        public int? PriceLevel => priceLevels.Count == 0 ? null : (int)Math.Round(priceLevels.Average());

        public double Quality => ratings.Count == 0 ? 0.6 : ratings.Average() / 5;

        public double TravelFit => 1 - Math.Min(1, legs.Sum(l => l.Minutes) / 60.0);

        public double ScheduleFit(DateTime wanted) =>
            steps.FirstOrDefault()?.Start is { } first && DateTime.TryParse(first, out var at) ? 1 - Math.Min(1, Math.Abs((at - wanted).TotalMinutes) / 120) : 0.5;

        public void AddLeg(PlanLeg leg) => legs.Add(leg);

        /// <summary>Adds a venue for a slot when it isn't known to be closed then; unknown hours are kept with a warning.</summary>
        public bool AddPlace(TemplateStepInfo step, PlaceCandidate place, DateTime start, DateTime end, bool required, PlanLeg? leg = null)
        {
            var open = PlanClock.OpenThroughout(place.Periods, start, end);
            if (open == false)
            {
                return false;
            }

            if (leg is not null)
            {
                legs.Add(leg);
            }

            if (open is null)
            {
                warnings.Add($"{place.Name}: opening hours aren't listed. Check before you go.");
            }
            else
            {
                reasons.Add($"{place.Name} is open for your whole {step.Label.ToLowerInvariant()}.");
            }

            if (place.Rating is { } rating)
            {
                ratings.Add(rating);
            }

            if (place.PriceLevel is { } level)
            {
                priceLevels.Add(level);
            }

            Weather(step, place.Name, start, end);
            venues.Add(place.ExternalId);
            steps.Add(new CandidateStep(step.Key, step.Label, step.Kind, !required, true, PlanClock.Local(start), PlanClock.Local(end),
                new StepPlace(place.ExternalId, place.Name, place.Category, place.Address, place.Latitude, place.Longitude, place.Rating,
                    place.RatingCount, place.PriceLevel, place.SourceUrl, PlanClock.HoursOn(place.WeekdayHours, start)),
                null, [new StepEvidence(place.ProviderId == "google" ? "Google Maps" : place.ProviderId, ExperienceCapability.Places,
                    place.RetrievedAtUtc, place.SourceUrl)], null));
            (LastKey, LastPoint, LastEnd) = (step.Key, (place.Latitude!.Value, place.Longitude!.Value), end);
            return true;
        }

        public void AddScreening(TemplateStepInfo step, ProviderCinemaShowtimes cinema, (Guid? Id, string Title, string? Imdb) film,
            ShowtimeResult listing, string format, DateTime start, DateTime end)
        {
            var place = new StepPlace($"{listing.ProviderName}:{cinema.CinemaId}", cinema.Name, "Cinema",
                string.Join(", ", new[] { cinema.Address, cinema.City }.Where(x => !string.IsNullOrWhiteSpace(x))) is { Length: > 0 } a ? a : null,
                cinema.Latitude, cinema.Longitude, null, null, null,
                $"https://www.google.com/maps/search/?api=1&query={Uri.EscapeDataString(cinema.Name)}", null);
            steps.Add(new CandidateStep(step.Key, step.Label, step.Kind, false, true, PlanClock.Local(start), PlanClock.Local(end), place,
                new StepScreening(listing.FilmId!, cinema.CinemaId, format, start.ToString("HH:mm"), end.ToString("HH:mm"), film.Id, film.Title),
                [new StepEvidence(listing.ProviderName, ExperienceCapability.Screenings, listing.RetrievedAtUtc, null)],
                listing.IsTestData ? "Test data from the provider's sandbox." : null));
            reasons.Add($"{film.Title} at {cinema.Name}, {start:h:mm tt} ({format}).");
            (LastKey, LastPoint, LastEnd) = (step.Key, (cinema.Latitude!.Value, cinema.Longitude!.Value), end);
        }

        public void Skip(TemplateStepInfo step, string why) =>
            steps.Add(new CandidateStep(step.Key, step.Label, step.Kind, true, false, null, null, null, null, [], why));

        /// <summary>The same venues without any times: for an anchor we have no live data for (idea only).</summary>
        public Draft WithoutTimes(string anchorKey)
        {
            var copy = new Draft(s) { ideaOnly = true };
            copy.steps.AddRange(steps.Select(x => x with
            {
                Start = null,
                End = null,
                Kind = x.Key == anchorKey ? TemplateStepKind.Screening : x.Kind,
                Note = x.Key == anchorKey ? "Pick a show on the cinema's site." : x.Note,
            }));
            copy.legs.AddRange(legs);
            copy.ratings.AddRange(ratings);
            copy.priceLevels.AddRange(priceLevels);
            foreach (var v in venues)
            {
                copy.venues.Add(v);
            }

            return copy;
        }

        public ExperienceCandidate ToCandidate(string label, decimal? budget, DateTimeOffset expires)
        {
            var timed = steps.Where(x => x.Included && x.Start is not null).ToList();
            var start = timed.FirstOrDefault()?.Start;
            var end = timed.LastOrDefault()?.End;
            int? minutes = start is not null && end is not null ? (int)(DateTime.Parse(end) - DateTime.Parse(start)).TotalMinutes : null;
            var allWarnings = new List<string>(warnings);
            if (legs.Any(l => l.Source == TravelTimes.Estimate))
            {
                allWarnings.Add("Some travel times are estimates from distance: check the route.");
            }

            if (budget is not null)
            {
                allWarnings.Add("Prices aren't published by these providers, so we can't confirm this fits your budget.");
            }

            var cost = new CostEstimate(null, null, s.Context.Currency, false,
                "Prices aren't published for these places or tickets: check menus and the booking site. Price level shown where Google has one.");
            var status = ideaOnly ? CandidateStatus.IdeaOnly : allWarnings.Count > 0 ? CandidateStatus.Partial : CandidateStatus.Ready;
            var id = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{s.Template.Slug}:v{s.Template.Version}:{s.Date}:{Key}")))[..16].ToLowerInvariant();
            return new ExperienceCandidate(id, label, status, start, end, minutes, [.. steps], [.. legs], cost, Summary(),
                [.. reasons.Distinct()], [.. allWarnings.Distinct()], expires);
        }

        /// <summary>Outdoor steps: after sunset, rain likely, or an official warning in effect.</summary>
        private void Weather(TemplateStepInfo step, string name, DateTime start, DateTime end)
        {
            if (s.Forecast is not { } f || !s.OutdoorSteps.Contains(step.Key))
            {
                return;
            }

            var day = f.Days.FirstOrDefault(d => d.Date == start.ToString("yyyy-MM-dd"));
            if (day?.Sunset is { } sunset && PlanClock.ParseTime(sunset) is { } dusk && end.TimeOfDay > dusk.ToTimeSpan())
            {
                warnings.Add($"{step.Label} at {name} ends after sunset ({dusk:h:mm tt}).");
            }

            var hours = f.Hours.Where(h => string.CompareOrdinal(h.LocalTime, PlanClock.Local(start)[..13]) >= 0
                && string.CompareOrdinal(h.LocalTime, PlanClock.Local(end)) <= 0).ToList();
            if (hours.Count > 0 && hours.Max(h => h.ChanceOfRain) >= WeatherNowManager.RainAdvicePercent)
            {
                warnings.Add($"Rain likely during the {step.Label.ToLowerInvariant()} ({hours.Max(h => h.ChanceOfRain)}%).");
            }

            foreach (var alert in f.Alerts)
            {
                warnings.Add($"Official weather warning: {alert.Event ?? alert.Headline}.");
            }
        }

        private WeatherSummary? Summary()
        {
            if (s.Forecast is not { } f || steps.FirstOrDefault(x => x.Start is not null)?.Start is not { } first)
            {
                return null;
            }

            var hour = f.Hours.FirstOrDefault(h => h.LocalTime.StartsWith(first[..13], StringComparison.Ordinal));
            var day = f.Days.FirstOrDefault(d => d.Date == first[..10]);
            return hour is null
                ? null
                : new WeatherSummary(f.ProviderName, hour.TemperatureC, hour.ChanceOfRain, hour.Condition, day?.Sunset,
                    [.. f.Alerts.Select(a => a.Event ?? a.Headline)], f.RetrievedAtUtc);
        }
    }
}
