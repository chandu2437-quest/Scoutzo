using System.Globalization;
using Scoutzo.Modules.Discovery.BusinessObjects;
using Scoutzo.Modules.Experiences.Contracts;
using Scoutzo.Modules.Ingestion.Contracts;

namespace Scoutzo.Modules.Discovery.Managers;

/// <summary>Replacing one step of a generated plan while the others stay exactly as they are.</summary>
internal sealed partial class ExperienceComposer
{
    public const int MaxAlternatives = 5;
    private const int ReplaceTries = 8;
    private const int MaxStops = 10;

    public async Task<Dictionary<string, string[]>> ValidateReplaceAsync(ReplaceStepRequest r, CancellationToken ct)
    {
        var errors = contexts.Validate(new ContextRequest(r.Country, r.Region, r.City, r.Latitude, r.Longitude, r.TimeZone));
        var template = string.IsNullOrWhiteSpace(r.TemplateSlug) ? null : await templates.GetAsync(r.TemplateSlug, null, ct);
        if (template is null)
        {
            errors["templateSlug"] = ["templateSlug must be an active template (see GET /api/experiences/templates)."];
            return errors;
        }

        var target = template.Steps.FirstOrDefault(s => s.Key == r.StepKey);
        if (target is null || target.Kind != TemplateStepKind.Place)
        {
            errors["stepKey"] = ["stepKey must be one of the template's place steps (screenings are changed from showtimes)."];
        }

        var stops = r.Stops ?? [];
        if (stops.Count is 0 or > MaxStops || stops.Any(s => s.Key is null || template.Steps.All(t => t.Key != s.Key))
            || stops.Select(s => s.Key).Distinct().Count() != stops.Count)
        {
            errors["stops"] = [$"stops must be 1–{MaxStops} distinct steps of the template."];
        }
        else if (stops.Where(s => s.Key != r.StepKey).Any(s => Local(s.Start) is not { } a || Local(s.End) is not { } b || b <= a
                     || s.Latitude is not (>= -90 and <= 90) || s.Longitude is not (>= -180 and <= 180)))
        {
            errors["stops"] = ["Every other stop needs its local start and end (yyyy-MM-ddTHH:mm) and its position."];
        }
        else if (stops.FirstOrDefault(s => s.Key == r.StepKey) is { } current && (Local(current.Start) is not { } cs || Local(current.End) is not { } ce || ce <= cs))
        {
            errors["stops"] = ["The step being changed needs its local start and end."];
        }

        if (r.Exclude is { } exclude && (exclude.Count > 50 || exclude.Any(x => string.IsNullOrWhiteSpace(x) || x.Length > 300)))
        {
            errors["exclude"] = ["exclude takes up to 50 place ids."];
        }

        if (r.Cuisine is not null && CuisineSearch.Find(await experiences.GetVocabularyAsync(ct), r.Cuisine) is null)
        {
            errors["cuisine"] = [$"Unknown cuisine '{r.Cuisine}'."];
        }

        return errors;
    }

    /// <summary>
    /// Up to five venues for the step, nearest the neighbouring stops first. Each is open for its whole slot (unknown hours are
    /// a warning), starts after the previous stop plus travel and buffer, and ends in time to reach the next stop (the arrival
    /// buffer before a screening). Locked stops never move; when nothing fits, the note says so. Call after
    /// <see cref="ValidateReplaceAsync"/>.
    /// </summary>
    public async Task<ReplaceStepResponse> ReplaceAsync(ReplaceStepRequest r, CancellationToken ct)
    {
        var template = (await templates.GetAsync(r.TemplateSlug!, null, ct))!;
        var context = await contexts.ResolveAsync(new ContextRequest(r.Country, r.Region, r.City, r.Latitude, r.Longitude, r.TimeZone), ct);
        var step = template.Steps.First(s => s.Key == r.StepKey);
        var order = template.Steps.Select((s, i) => (s.Key, i)).ToDictionary(x => x.Key, x => x.i);
        var stops = r.Stops!;
        var current = stops.FirstOrDefault(s => s.Key == step.Key);
        var locked = stops.Where(s => s.Key != step.Key).OrderBy(s => order[s.Key!]).ToList();
        var prev = locked.LastOrDefault(s => order[s.Key!] < order[step.Key]);
        var next = locked.FirstOrDefault(s => order[s.Key!] > order[step.Key]);
        var nextStep = next is null ? null : template.Steps.First(s => s.Key == next.Key);

        var zone = LocalClock.FindTimeZone(context.TimeZone)!;
        var nowLocal = TimeZoneInfo.ConvertTime(time.GetUtcNow(), zone).DateTime;
        var anchorTime = Local(current?.Start) ?? Local(prev?.End) ?? Local(next?.Start) ?? nowLocal;
        var date = DateOnly.FromDateTime(anchorTime);
        var today = DateOnly.FromDateTime(nowLocal);
        var minutes = current is not null
            ? Math.Clamp((int)(Local(current.End)!.Value - Local(current.Start)!.Value).TotalMinutes, step.MinMinutes, step.MaxMinutes)
            : step.DefaultMinutes;

        static (double, double) At(PlanStop s) => (s.Latitude!.Value, s.Longitude!.Value);
        var centre = (prev, next) switch
        {
            ({ } p, { } n) => ((p.Latitude!.Value + n.Latitude!.Value) / 2, (p.Longitude!.Value + n.Longitude!.Value) / 2),
            ({ } p, null) => At(p),
            (null, { } n) => At(n),
            _ when current is { Latitude: { } la, Longitude: { } lo } => (la, lo),
            _ => (context.Latitude ?? 0, context.Longitude ?? 0),
        };

        var settings = new Settings(template, context, zone, date, date.ToDateTime(TimeOnly.MinValue), date.ToDateTime(TimeOnly.MaxValue),
            r.Mode ?? TravelMode.Car, CuisineSearch.Find(await experiences.GetVocabularyAsync(ct), r.Cuisine), centre,
            date < today || date > today.AddDays(DaysAhead) ? null : await ForecastAsync(template, context, centre.Item1, centre.Item2, date, today, ct));
        var outBuffer = nextStep?.FixedStart == true ? settings.ArrivalBuffer : settings.TravelBuffer;

        var exclude = new HashSet<string>(r.Exclude ?? [], StringComparer.Ordinal);
        foreach (var id in stops.Select(s => s.PlaceId).OfType<string>())
        {
            exclude.Add(id);
        }

        var found = await SearchAsync(settings, step, centre, PartnerRadius, 20, ct);
        var alternatives = new List<StepAlternative>();
        var expires = time.GetUtcNow().AddHours(2);
        foreach (var place in Nearest(found, centre, exclude).Take(ReplaceTries))
        {
            if (alternatives.Count == MaxAlternatives)
            {
                break;
            }

            var point = Point(place);
            PlanLeg? legIn = prev is null ? null
                : await LegAsync(settings, prev.Key!, step.Key, At(prev), point, Local(prev.End)!.Value, settings.TravelBuffer, ct);
            PlanLeg? legOut = next is null ? null
                : await LegAsync(settings, step.Key, next.Key!, point, At(next), Local(next.Start)!.Value.AddMinutes(-30), outBuffer, ct);

            DateTime start, end;
            var earliest = legIn is null ? (DateTime?)null : PlanClock.RoundUp(Local(prev!.End)!.Value.AddMinutes(legIn.Minutes + legIn.BufferMinutes), 5);
            var latest = legOut is null ? (DateTime?)null : RoundDown(Local(next!.Start)!.Value.AddMinutes(-(legOut.Minutes + legOut.BufferMinutes)), 5);
            if (earliest is { } e)
            {
                start = e;
                end = latest is { } l && start.AddMinutes(minutes) > l ? l : start.AddMinutes(minutes);
            }
            else if (latest is { } l)
            {
                // Before a locked stop (dinner before the film): work backwards from it.
                end = l;
                start = end.AddMinutes(-minutes);
            }
            else
            {
                start = Local(current?.Start) ?? PlanClock.RoundUp(nowLocal, 5);
                end = start.AddMinutes(minutes);
            }

            if ((end - start).TotalMinutes < step.MinMinutes || start < nowLocal)
            {
                continue; // doesn't fit between the locked stops (or would already have started)
            }

            var draft = new Draft(settings);
            if (!draft.AddPlace(step, place, start, end, step.Required, legIn))
            {
                continue; // closed for part of the slot
            }

            if (legOut is not null)
            {
                draft.AddLeg(legOut);
            }

            var built = draft.ToCandidate("", null, expires);
            alternatives.Add(new StepAlternative(built.Steps[0] with { Optional = !step.Required }, legIn, legOut, built.Reasons, built.Warnings));
        }

        string? note = alternatives.Count > 0 ? null
            : found.Count == 0 ? $"No {step.Label.ToLowerInvariant()} places came back from the places provider nearby."
            : $"Nothing else nearby is open and fits between your other stops. Try another time or remove a stop.";
        return new ReplaceStepResponse(step.Key, alternatives, note);
    }

    private static DateTime? Local(string? value) =>
        DateTime.TryParseExact(value, "yyyy-MM-dd'T'HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var at) ? at : null;
}
