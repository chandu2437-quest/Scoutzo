using Scoutzo.BuildingBlocks.Markets;
using Scoutzo.BuildingBlocks.Security;
using Scoutzo.Modules.Discovery.BusinessObjects;
using Scoutzo.Modules.Experiences.Contracts;
using Scoutzo.Modules.Ingestion.Contracts;
using Scoutzo.Modules.Users.Contracts;
using Microsoft.Extensions.Logging;

namespace Scoutzo.Modules.Discovery.Managers;

/// <summary>
/// Home's "Food near you" and "Things to do" rows: one places search each, chosen from the viewer's local time and, when
/// signed in, their recent searches and saved preferences (recent first). The web asks only when a row scrolls into view.
/// Every result comes from the places provider; the reasons say why these were picked.
/// </summary>
internal sealed class HomePlacesManager(
    IPlacesProvider places,
    IExperienceQueries experiences,
    IMarkets markets,
    ICurrentUser currentUser,
    IUserPreferencesQueries preferences,
    IRecentSearches recentSearches,
    TimeProvider time,
    ILogger<HomePlacesManager> logger)
{
    public const int Limit = 10;
    private const int RadiusMeters = 8_000;

    /// <summary>Recent searches count for this long.</summary>
    private static readonly TimeSpan RecentWindow = TimeSpan.FromDays(14);

    /// <summary>Kinds of places to do things, the hours they suit (local, end exclusive, may pass midnight) and a heading noun.</summary>
    private static readonly IReadOnlyList<(string Category, string Phrase, string Noun, int From, int To)> Activities =
    [
        ("outdoors", "park", "Parks", 6, 19),
        ("culture", "museum", "Museums and galleries", 10, 18),
        ("games", "bowling alley", "Games and bowling", 11, 23),
        ("social", "board game cafe", "Board game cafés", 11, 23),
        ("active", "sports complex", "Sports and fitness", 6, 21),
        ("creative", "art workshop", "Art and craft workshops", 10, 20),
        ("wellness", "spa", "Spas and wellness", 9, 21),
        ("learning", "workshop", "Workshops and classes", 9, 20),
        ("music", "live music venue", "Live music", 18, 24),
        ("movies", "movie theater", "Cinemas", 10, 24),
        ("nightlife", "lounge bar", "Nightlife", 19, 2),
    ];

    /// <summary>When nothing personal fits: what suits each part of the day.</summary>
    private static readonly string[] DefaultMorning = ["outdoors", "active"];
    private static readonly string[] DefaultDay = ["culture", "games", "outdoors"];
    private static readonly string[] DefaultEvening = ["games", "movies", "music"];
    private static readonly string[] DefaultLate = ["movies", "nightlife"];

    public Dictionary<string, string[]> Validate(HomePlacesRequest request)
    {
        var errors = new Dictionary<string, string[]>();
        if (request.Kind is null)
        {
            errors["kind"] = ["kind must be food or activity."];
        }

        if (request.Country is not null && markets.Find(request.Country.Trim()) is null)
        {
            errors["country"] = [$"country must be one of: {string.Join(", ", markets.All.Select(m => m.Country))}."];
        }

        if ((request.Latitude is null) != (request.Longitude is null))
        {
            errors["latitude"] = ["Send both latitude and longitude, or neither."];
        }
        else if (request.Latitude is < -90 or > 90 || request.Longitude is < -180 or > 180)
        {
            errors["latitude"] = ["latitude/longitude are out of range."];
        }

        if (request.City?.Length > 100)
        {
            errors["city"] = ["city can be at most 100 characters."];
        }

        if (request.TimeZone is not null && LocalClock.FindTimeZone(request.TimeZone) is null)
        {
            errors["timeZone"] = ["timeZone must be an IANA time zone, e.g. Asia/Kolkata."];
        }

        return errors;
    }

    /// <summary>Call only after <see cref="Validate"/> returned no errors.</summary>
    public async Task<HomePlacesResponse> GetAsync(HomePlacesRequest request, CancellationToken ct)
    {
        var market = markets.Find(request.Country?.Trim()) ?? markets.All[0];
        var zone = LocalClock.Resolve(request.TimeZone, market.Country, out var fromBrowser);
        var hour = TimeZoneInfo.ConvertTime(time.GetUtcNow(), zone).Hour;
        var signals = await SignalsAsync(ct);
        var vocabulary = await experiences.GetVocabularyAsync(ct);

        var search = request.Kind == HomePlacesKind.Food
            ? FoodFor(hour, PickCuisine(signals, vocabulary))
            : await ActivityForAsync(hour, signals, vocabulary, ct);
        var reasons = new List<string> { search.Reason };
        if (!fromBrowser)
        {
            reasons.Add($"Assuming {zone.Id.Replace('_', ' ')} time.");
        }

        var lat = request.Latitude is { } la ? Math.Round(la, 3) : (double?)null;
        var lng = request.Longitude is { } lo ? Math.Round(lo, 3) : (double?)null;
        var city = string.IsNullOrWhiteSpace(request.City) ? null : request.City.Trim();
        var near = lat is not null ? "near you" : city is not null ? $"in {city}" : null;
        var title = request.Kind == HomePlacesKind.Food ? Capitalise($"{search.Noun} {near ?? "near you"}") : search.Noun;

        var provider = await places.GetStatusAsync(ct);
        if (!provider.IsConfigured)
        {
            return new HomePlacesResponse(false, null, title, null, null, [], reasons,
                "Places will appear once Scoutzo is connected to a licensed places provider.");
        }

        if (near is null)
        {
            return new HomePlacesResponse(true, provider.ProviderName, title, search.Phrase, null, [], reasons,
                "Share your location or pick a city to see places.");
        }

        IReadOnlyList<PlaceCandidate> found;
        try
        {
            found = await places.SearchAsync(
                new PlaceQuery(search.Phrase, market.Country, lat is null ? city : null, lat, lng, RadiusMeters, "en", Limit, false, null, null), ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Places provider {Provider} failed for a home row.", provider.ProviderName);
            return new HomePlacesResponse(true, provider.ProviderName, title, search.Phrase, near, [], reasons,
                "Places couldn't be loaded right now. Please try again shortly.");
        }

        var results = found
            .Select((p, index) => (Place: new NearbyPlace(p, lat is not null && p.Latitude is { } plat && p.Longitude is { } plng
                ? (int)Math.Round(NearbyPlacesManager.DistanceMeters(lat.Value, lng!.Value, plat, plng))
                : null), Index: index))
            .OrderBy(x => x.Place.DistanceMeters ?? int.MaxValue).ThenBy(x => x.Index)
            .Select(x => x.Place)
            .ToList();

        return new HomePlacesResponse(true, provider.ProviderName, title, search.Phrase, near, results, reasons,
            results.Count == 0 ? "Nothing found nearby right now." : null);
    }

    /// <summary>Somewhere to eat for the hour; restaurant meals take the cuisine when there is one.</summary>
    internal static HomeSearch FoodFor(int hour, (CuisineItem Cuisine, string Reason)? cuisine)
    {
        var (noun, phrase, reason) = hour switch
        {
            >= 5 and < 11 => ("breakfast", "breakfast", "It's breakfast time where you are."),
            >= 11 and < 15 => ("lunch", "lunch restaurant", "It's lunchtime where you are."),
            >= 15 and < 18 => ("coffee and snacks", "cafe", "An afternoon break: coffee and snacks."),
            >= 18 and < 23 => ("dinner", "dinner restaurant", "It's dinner time where you are."),
            _ => ("late-night food", "late night food", "Still hungry? Places open late."),
        };

        if (cuisine is { } c && CuisineSearch.Applies(phrase))
        {
            return new HomeSearch($"{c.Cuisine.Name} {noun}", CuisineSearch.Apply(phrase, c.Cuisine), c.Reason);
        }

        return new HomeSearch(noun, phrase, reason);
    }

    /// <summary>Something to do that suits the hour: from recent ideas, then saved interests, then the time of day.</summary>
    internal static HomeSearch ActivityFor(int hour, IEnumerable<(string Category, string Reason)> personal)
    {
        foreach (var (category, reason) in personal)
        {
            if (Activities.FirstOrDefault(a => a.Category == category && Suits(a, hour)) is { Phrase: not null } fit)
            {
                return new HomeSearch(fit.Noun, fit.Phrase, reason);
            }
        }

        var defaults = hour switch
        {
            >= 6 and < 10 => DefaultMorning,
            >= 10 and < 17 => DefaultDay,
            >= 17 and < 22 => DefaultEvening,
            _ => DefaultLate,
        };
        var pick = defaults.Select(c => Activities.First(a => a.Category == c)).FirstOrDefault(a => Suits(a, hour));
        pick = pick.Phrase is null ? Activities.First(a => a.Category == "movies") : pick;
        return new HomeSearch(pick.Noun, pick.Phrase, "A good fit for this time of day.");
    }

    private async Task<HomeSearch> ActivityForAsync(int hour, Signals signals, ExperienceVocabulary vocabulary, CancellationToken ct)
    {
        var personal = new List<(string Category, string Reason)>();
        if (signals.RecentIdeaIds.Count > 0)
        {
            var ideas = (await experiences.GetSummariesAsync(signals.RecentIdeaIds, ct)).ToDictionary(e => e.Id);
            foreach (var id in signals.RecentIdeaIds)
            {
                if (ideas.TryGetValue(id, out var idea))
                {
                    personal.AddRange(idea.Categories.Select(c => (c, $"Because you looked at “{idea.Title}”.")));
                }
            }
        }

        var names = vocabulary.Categories.ToDictionary(c => c.Code, c => c.Name);
        personal.AddRange(signals.Interests.Select(i => (i, $"From your interests: {names.GetValueOrDefault(i, i)}.")));
        return ActivityFor(hour, personal);
    }

    /// <summary>The most recent cuisine searched, else the first favourite.</summary>
    private static (CuisineItem Cuisine, string Reason)? PickCuisine(Signals signals, ExperienceVocabulary vocabulary)
    {
        if (signals.RecentCuisines.Select(code => CuisineSearch.Find(vocabulary, code)).FirstOrDefault(c => c is not null) is { } recent)
        {
            return (recent, $"You recently looked for {recent.Name}.");
        }

        return signals.SavedCuisines.Select(code => CuisineSearch.Find(vocabulary, code)).FirstOrDefault(c => c is not null) is { } saved
            ? (saved, $"From your favourite cuisines: {saved.Name}.")
            : null;
    }

    private async Task<Signals> SignalsAsync(CancellationToken ct)
    {
        if (currentUser.UserId is not { } userId)
        {
            return Signals.None;
        }

        var since = time.GetUtcNow() - RecentWindow;
        var recent = (await recentSearches.GetAsync(userId, ct)).Where(s => s.SearchedAt >= since).ToList();
        var saved = await preferences.GetAsync(userId, ct);
        return new Signals(
            [.. recent.Where(s => s.Kind == RecentSearchKinds.Cuisine).Select(s => s.Value)],
            [.. recent.Where(s => s.Kind == RecentSearchKinds.Idea).Select(s => Guid.TryParse(s.Value, out var id) ? id : Guid.Empty).Where(id => id != Guid.Empty).Take(5)],
            saved?.Cuisines ?? [],
            saved?.Interests ?? []);
    }

    private static bool Suits((string Category, string Phrase, string Noun, int From, int To) activity, int hour) =>
        activity.From < activity.To ? hour >= activity.From && hour < activity.To : hour >= activity.From || hour < activity.To;

    private static string Capitalise(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];

    private sealed record Signals(
        IReadOnlyList<string> RecentCuisines,
        IReadOnlyList<Guid> RecentIdeaIds,
        IReadOnlyList<string> SavedCuisines,
        IReadOnlyList<string> Interests)
    {
        public static readonly Signals None = new([], [], [], []);
    }
}
