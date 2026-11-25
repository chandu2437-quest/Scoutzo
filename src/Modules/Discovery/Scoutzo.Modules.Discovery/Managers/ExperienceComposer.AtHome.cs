using System.Security.Cryptography;
using System.Text;
using Scoutzo.Modules.Availability.Contracts;
using Scoutzo.Modules.Catalog.Contracts;
using Scoutzo.Modules.Discovery.BusinessObjects;
using Scoutzo.Modules.Experiences.Contracts;

namespace Scoutzo.Modules.Discovery.Managers;

/// <summary>
/// At-home plans (movie night in): no venues or travel. The film comes from the catalog (popular titles, the viewer's language
/// first, optional genre, or the one asked for) and must be watchable in the viewer's country by the availability feed
/// (TMDB's watch providers, powered by JustWatch). Films included with a subscription, free or with ads come before ones only
/// to rent or buy. No prices: the feed has none. Up to three films, each its own candidate.
/// </summary>
internal sealed partial class ExperienceComposer
{
    /// <summary>Popular films asked for per language (the feed is checked for each, at most daily).</summary>
    private const int PoolPerLanguage = 8;

    private const int MaxPool = 12;

    /// <summary>Only well-liked films are suggested unprompted (TMDB average, 0–10).</summary>
    private const double MinSuggestedRating = 6.5;

    private const string StreamingSource = "JustWatch via TMDB";

    private static readonly HashSet<AccessType> Included = [AccessType.Subscription, AccessType.Free, AccessType.Ads];

    private async Task<(IReadOnlyList<ExperienceCandidate> Candidates, string? Note)> AtHomeAsync(ExperienceTemplateInfo template,
        ExperienceContext context, GenerateRequest r, DateOnly date, DateOnly today, DateTime nowLocal, CancellationToken ct)
    {
        var movie = template.Steps.FirstOrDefault(s => s.Kind == TemplateStepKind.Streaming);
        if (movie is null)
        {
            return ([], "This plan has no film step.");
        }

        var window = Window(template, r, date, today, nowLocal);
        if (window is null)
        {
            return ([], "It's too late to start this today. Pick another day or time.");
        }

        var pool = await FilmPoolAsync(r, ct);
        var mine = await MyServicesAsync(ct);
        if (pool.Count == 0)
        {
            return ([], r.TitleId is not null ? "That film isn't in our catalog." : "No films match these choices yet. Try another genre.");
        }

        var options = (await watchOptions.GetWatchOptionsAsync([.. pool.Select(p => p.Id)], context.Country, ct))
            .GroupBy(o => o.ItemId)
            .ToDictionary(g => g.Key, g => g.ToList());
        // Shorts and specials (known runtime under the film step's minimum) aren't a movie night.
        var watchable = pool
            .Where(p => options.ContainsKey(p.Id) && (p.RuntimeMinutes ?? movie.MinMinutes) >= movie.MinMinutes)
            .Select((p, i) => (Film: p, Options: options[p.Id], Order: i))
            .OrderByDescending(x => x.Options.Any(o => Included.Contains(o.AccessType) && mine.Contains(o.ProviderId)))
            .ThenByDescending(x => x.Options.Any(o => Included.Contains(o.AccessType)))
            .ThenBy(x => x.Order)
            .Take(MaxCandidates)
            .ToList();
        if (watchable.Count == 0)
        {
            return ([], r.TitleId is not null
                ? $"{pool[0].Title} isn't streaming in {context.Country} right now, as far as JustWatch knows."
                : $"We couldn't find these films streaming in {context.Country} right now. Try another genre.");
        }

        var expires = time.GetUtcNow().AddHours(2);
        var candidates = watchable.Select((w, i) => AtHomeCandidate(template, movie, context, r, date, window.Value.Start, w.Film, w.Options, mine,
            i switch { 0 => "Best match", 1 => "Another option", _ => "Third option" }, expires)).ToList();
        return (candidates, null);
    }

    /// <summary>The signed-in viewer's saved streaming services (provider ids); empty when signed out or none saved.</summary>
    private async Task<IReadOnlySet<string>> MyServicesAsync(CancellationToken ct) =>
        currentUser.UserId is { } userId && await userPreferences.GetAsync(userId, ct) is { StreamingServices: { Count: > 0 } services }
            ? services.ToHashSet()
            : new HashSet<string>();

    /// <summary>The film asked for, or popular films: the viewer's language first, then English.</summary>
    private async Task<List<CatalogItemSummary>> FilmPoolAsync(GenerateRequest r, CancellationToken ct)
    {
        if (r.TitleId is { } wanted)
        {
            return [.. await catalog.GetSummariesAsync([wanted], ct)];
        }

        var pool = new List<CatalogItemSummary>();
        foreach (var language in new[] { r.Language, "en" }.OfType<string>().Distinct())
        {
            pool.AddRange(await catalog.GetPopularAsync(new PopularTitlesQuery("movie", language, r.Genre, MinSuggestedRating, PoolPerLanguage), ct));
        }

        return [.. pool.DistinctBy(p => p.Id).Take(MaxPool)];
    }

    private ExperienceCandidate AtHomeCandidate(ExperienceTemplateInfo template, TemplateStepInfo movie, ExperienceContext context,
        GenerateRequest r, DateOnly date, DateTime start, CatalogItemSummary film, List<WatchOption> options, IReadOnlySet<string> mine,
        string label, DateTimeOffset expires)
    {
        var steps = new List<CandidateStep>();
        var reasons = new List<string>();
        var warnings = new List<string>();
        var at = start;
        foreach (var step in template.Steps)
        {
            if (step.Key == movie.Key)
            {
                var minutes = film.RuntimeMinutes is int runtime && runtime > 0 ? runtime : step.DefaultMinutes;
                var names = options.Select(o => o.ProviderName).ToHashSet(StringComparer.OrdinalIgnoreCase);
                var offers = options
                    .Where(o => !IsChannelCopy(o.ProviderName, names))
                    .OrderByDescending(o => Included.Contains(o.AccessType) && mine.Contains(o.ProviderId))
                    .ThenByDescending(o => Included.Contains(o.AccessType))
                    .ThenBy(o => o.AccessType)
                    .DistinctBy(o => (o.ProviderName, o.AccessType))
                    .Select(o => new StreamingOffer(o.ProviderName, o.LogoPath, Access(o.AccessType), o.Link, mine.Contains(o.ProviderId)))
                    .ToList();
                var verified = options.Max(o => o.LastVerifiedAt);
                steps.Add(new CandidateStep(step.Key, step.Label, step.Kind, !step.Required, true, PlanClock.Local(at), PlanClock.Local(at.AddMinutes(minutes)),
                    null, null, [new StepEvidence(StreamingSource, ExperienceCapability.Streaming, verified, offers[0].Link)],
                    film.RuntimeMinutes is > 0 ? null : $"Runtime unknown: about {minutes / 60.0:0.#} h allowed.",
                    new StepStreaming(film.Id, film.Title, film.ReleaseYear, film.PosterPath, film.RuntimeMinutes, film.VoteAverage, offers)));
                at = at.AddMinutes(minutes);

                var included = offers.Where(o => o.Access is "subscription" or "free" or "ads").Select(o => o.Provider).Distinct().ToList();
                var yours = offers.Where(o => o.Yours && o.Access is "subscription" or "free" or "ads").Select(o => o.Provider).Distinct().ToList();
                reasons.Add(yours.Count > 0 ? $"On your {string.Join(", ", yours.Take(2))}"
                    : included.Count > 0
                    ? $"Streaming in {context.Country} on {string.Join(", ", included.Take(3))}"
                    : $"To rent or buy in {context.Country} on {string.Join(", ", offers.Select(o => o.Provider).Distinct().Take(3))}");
                if (included.Count == 0)
                {
                    warnings.Add("Only to rent or buy here, and the feed has no prices: check the price before you press play.");
                }

                if (film.VoteAverage > 0)
                {
                    reasons.Add($"Rated {film.VoteAverage:0.0}/10 on TMDB");
                }

                if (r.Language is { } lang && film.OriginalLanguage == lang && lang != "en")
                {
                    reasons.Add("In your language");
                }

                if (r.Genre is { } genre && film.Genres.Contains(genre))
                {
                    reasons.Add($"A {genre.Replace('-', ' ')} pick, as asked");
                }
            }
            else
            {
                // At-home steps (snacks): just time set aside; nothing to look up.
                steps.Add(new CandidateStep(step.Key, step.Label, step.Kind, !step.Required, true, PlanClock.Local(at),
                    PlanClock.Local(at.AddMinutes(step.DefaultMinutes)), null, null, [], null));
                at = at.AddMinutes(step.DefaultMinutes);
            }
        }

        var first = steps[0].Start!;
        var last = steps[^1].End!;
        var id = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{template.Slug}:v{template.Version}:{date}:{film.Id}:{first}")))[..16].ToLowerInvariant();
        var cost = new CostEstimate(null, null, context.Currency, false, warnings.Count == 0
            ? "Included with the services listed, if you have them. Rental prices aren't in the feed."
            : "Rental and purchase prices aren't in the feed: check them on the service.");
        return new ExperienceCandidate(id, label, warnings.Count > 0 ? CandidateStatus.Partial : CandidateStatus.Ready, first, last,
            (int)(at - start).TotalMinutes, steps, [], cost, null, reasons, warnings, expires);
    }

    /// <summary>"HBO Max Amazon Channel" when "HBO Max" itself is listed: the same service sold through another store.</summary>
    private static bool IsChannelCopy(string name, IReadOnlySet<string> names) =>
        name.EndsWith(" Channel", StringComparison.OrdinalIgnoreCase)
        && names.Any(other => other.Length < name.Length && !other.EndsWith(" Channel", StringComparison.OrdinalIgnoreCase)
            && name.StartsWith(other + " ", StringComparison.OrdinalIgnoreCase));

    private static string Access(AccessType type) => type switch
    {
        AccessType.Subscription => "subscription",
        AccessType.Free => "free",
        AccessType.Ads => "ads",
        AccessType.Rent => "rent",
        _ => "buy",
    };
}
