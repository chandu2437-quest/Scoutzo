using System.Security.Cryptography;
using Scoutzo.BuildingBlocks.Markets;
using Scoutzo.BuildingBlocks.Security;
using Scoutzo.Modules.Collections.Contracts;
using Scoutzo.Modules.Experiences.Contracts;
using Scoutzo.Modules.Ingestion.Contracts;
using Scoutzo.Modules.Users.Contracts;
using Microsoft.Extensions.DependencyInjection;
using Scoutzo.Modules.Discovery.BusinessObjects;

namespace Scoutzo.Modules.Discovery.Managers;

/// <summary>
/// Occasion → criteria → ranked ideas (plan v3 §5). Resolves defaults (and lists them as assumptions), loads candidates
/// through the Experiences contract, adds the signed-in viewer's saved items, and ranks with <see cref="Scoring"/>.
/// </summary>
internal sealed class RecommendationManager(
    IExperienceQueries experiences,
    IPlacesProvider places,
    IMarkets markets,
    ICurrentUser currentUser,
    IServiceProvider services,
    TimeProvider time)
{
    public const int DefaultLimit = 12;
    public const int MaxLimit = 50;

    /// <summary>Used when the browser didn't send a time zone. A guess, and the response says so.</summary>
    private static readonly Dictionary<string, string> DefaultTimeZones = new(StringComparer.OrdinalIgnoreCase)
    {
        ["IN"] = "Asia/Kolkata",
        ["US"] = "America/New_York",
    };

    private static readonly Dictionary<string, CostLevel> CostLevels = new(StringComparer.OrdinalIgnoreCase)
    {
        ["free"] = CostLevel.Free,
        ["low"] = CostLevel.Low,
        ["medium"] = CostLevel.Medium,
        ["high"] = CostLevel.High,
    };

    /// <returns>Validation errors (field → messages); empty when the request is valid.</returns>
    public async Task<Dictionary<string, string[]>> ValidateAsync(RecommendRequest request, CancellationToken ct)
    {
        var errors = new Dictionary<string, string[]>();
        var vocabulary = await experiences.GetVocabularyAsync(ct);

        if (string.IsNullOrWhiteSpace(request.Occasion))
        {
            errors["occasion"] = ["occasion is required."];
        }
        else if (!vocabulary.Occasions.Any(o => o.Code == Normalize(request.Occasion)))
        {
            errors["occasion"] = [$"Unknown occasion. Use one of: {string.Join(", ", vocabulary.Occasions.Select(o => o.Code))}."];
        }

        if (request.Country is not null && markets.Find(request.Country.Trim()) is null)
        {
            errors["country"] = [$"country must be one of: {string.Join(", ", markets.All.Select(m => m.Country))}."];
        }

        if (request.TimeZone is not null && FindTimeZone(request.TimeZone) is null)
        {
            errors["timeZone"] = ["timeZone must be an IANA time zone, e.g. Asia/Kolkata."];
        }

        if (request.Setting is not null && ParseSetting(request.Setting) is null)
        {
            errors["setting"] = ["setting must be atHome or out."];
        }

        if (request.GoodFor is not null && !vocabulary.GoodFor.Any(g => g.Code == Normalize(request.GoodFor)))
        {
            errors["goodFor"] = [$"goodFor must be one of: {string.Join(", ", vocabulary.GoodFor.Select(g => g.Code))}."];
        }

        if (request.MaxCost is not null && !CostLevels.ContainsKey(request.MaxCost.Trim()))
        {
            errors["maxCost"] = ["maxCost must be free, low, medium or high."];
        }

        if (request.MaxMinutes is < 15 or > 24 * 60)
        {
            errors["maxMinutes"] = ["maxMinutes must be between 15 and 1440."];
        }

        if (request.Interests is { } interests)
        {
            if (interests.Count > 10)
            {
                errors["interests"] = ["Choose at most 10 interests."];
            }
            else if (interests.FirstOrDefault(i => !vocabulary.Categories.Any(c => c.Code == Normalize(i))) is { } unknown)
            {
                errors["interests"] = [$"Unknown interest '{unknown}'. Use category codes: {string.Join(", ", vocabulary.Categories.Select(c => c.Code))}."];
            }
        }

        if (request.Limit is < 1 or > MaxLimit)
        {
            errors["limit"] = [$"limit must be between 1 and {MaxLimit}."];
        }

        return errors;
    }

    /// <summary>Call only after <see cref="Validate"/> returned no errors.</summary>
    public async Task<RecommendResponse> RecommendAsync(RecommendRequest request, CancellationToken ct)
    {
        var assumptions = new List<string>();
        var vocabulary = await experiences.GetVocabularyAsync(ct);
        var names = vocabulary.Occasions.Concat(vocabulary.Categories).Concat(vocabulary.GoodFor)
            .GroupBy(v => v.Code).ToDictionary(g => g.Key, g => g.First().Name);

        var occasion = Normalize(request.Occasion)!;
        var market = markets.Find(request.Country?.Trim()) ?? markets.All[0];
        if (request.Country is null)
        {
            assumptions.Add($"Showing ideas for {market.Name}.");
        }

        var zone = request.TimeZone is { } requested ? FindTimeZone(requested)! : null;
        var fromBrowser = zone is not null;
        zone ??= FindTimeZone(DefaultTimeZones.GetValueOrDefault(market.Country, "UTC")) ?? TimeZoneInfo.Utc;
        var localTime = TimeZoneInfo.ConvertTime(time.GetUtcNow(), zone);
        if (!fromBrowser)
        {
            assumptions.Add($"Assuming {zone.Id.Replace('_', ' ')} time; your browser didn't share a time zone.");
        }

        // No interests picked for this search: a signed-in viewer's saved interests are the default (and we say so).
        var interests = (request.Interests ?? []).Select(i => Normalize(i)!).Distinct().ToList();
        if (interests.Count == 0 && await SavedInterestsAsync(vocabulary, ct) is { Count: > 0 } saved)
        {
            interests = saved;
            assumptions.Add($"Using the interests from your preferences: {string.Join(", ", saved.Select(i => names.GetValueOrDefault(i, i)))}.");
        }

        var criteria = new ResolvedCriteria(
            occasion,
            market.Country,
            zone.Id,
            fromBrowser,
            localTime,
            request.Setting is null ? null : ParseSetting(request.Setting),
            Normalize(request.GoodFor),
            request.MaxCost is null ? null : CostLevels[request.MaxCost.Trim()],
            request.MaxMinutes,
            interests);

        assumptions.Add("Times and costs are typical estimates, not prices or opening hours.");
        if (occasion == OccasionCodes.SurpriseMe)
        {
            assumptions.Add("Surprise Me mixes every occasion, freshly each day.");
        }

        var candidates = await experiences.GetCandidatesAsync(occasion == OccasionCodes.SurpriseMe ? null : occasion, market.Country, ct);
        var viewer = await ViewerAsync(ct);

        var scored = new List<(Recommendation Item, int Order)>();
        var excluded = 0;
        for (var i = 0; i < candidates.Count; i++)
        {
            if (Scoring.Score(candidates[i], criteria, viewer, names) is { } item)
            {
                // Ties keep editorial order; Surprise Me uses a daily shuffle instead.
                scored.Add((item, occasion == OccasionCodes.SurpriseMe ? DailyOrder(item.Experience.Id, localTime) : i));
            }
            else
            {
                excluded++;
            }
        }

        var results = scored
            .OrderByDescending(s => s.Item.Score)
            .ThenBy(s => s.Order)
            .Take(request.Limit ?? DefaultLimit)
            .Select(s => s.Item)
            .ToList();

        var provider = await places.GetStatusAsync(ct);
        var placesStatus = provider.IsConfigured
            ? new PlacesStatus(true, provider.ProviderName, $"Nearby places from {provider.ProviderName}.")
            : new PlacesStatus(false, null, "Specific places (restaurants, snack shops, venues) will appear once Scoutzo has a licensed places provider.");

        return new RecommendResponse(criteria, assumptions, results, excluded, placesStatus);
    }

    /// <summary>The signed-in viewer's saved ideas and their categories. Anonymous viewers get none.</summary>
    /// <summary>The signed-in viewer's saved interests that are still known categories (at most 10), or null.</summary>
    private async Task<List<string>?> SavedInterestsAsync(ExperienceVocabulary vocabulary, CancellationToken ct)
    {
        if (currentUser.UserId is not { } userId || services.GetService<IUserPreferencesQueries>() is not { } preferences)
        {
            return null;
        }

        var saved = await preferences.GetAsync(userId, ct);
        return saved?.Interests.Where(i => vocabulary.Categories.Any(c => c.Code == i)).Take(10).ToList();
    }

    private async Task<Scoring.Viewer> ViewerAsync(CancellationToken ct)
    {
        if (currentUser.UserId is not { } userId || services.GetService<ISavedItemsQueries>() is not { } saved)
        {
            return Scoring.Viewer.Anonymous;
        }

        var ids = await saved.GetSavedItemIdsAsync(userId, SavedItemType.Experience, ct);
        if (ids.Count == 0)
        {
            return Scoring.Viewer.Anonymous;
        }

        var savedExperiences = await experiences.GetSummariesAsync(ids, ct);
        return new Scoring.Viewer(ids.ToHashSet(), savedExperiences.SelectMany(e => e.Categories).ToHashSet());
    }

    /// <summary>Same order for everyone on the same local day, different each day.</summary>
    private static int DailyOrder(Guid id, DateTimeOffset localTime)
    {
        Span<byte> input = stackalloc byte[20];
        id.TryWriteBytes(input);
        BitConverter.TryWriteBytes(input[16..], DateOnly.FromDateTime(localTime.DateTime).DayNumber);
        return BitConverter.ToInt32(SHA256.HashData(input));
    }

    private static TimeZoneInfo? FindTimeZone(string id) =>
        id.Length <= 64 && TimeZoneInfo.TryFindSystemTimeZoneById(id.Trim(), out var zone) ? zone : null;

    private static ExperienceSetting? ParseSetting(string value) => value.Trim().ToLowerInvariant() switch
    {
        "athome" => ExperienceSetting.AtHome,
        "out" => ExperienceSetting.Out,
        _ => null,
    };

    private static string? Normalize(string? code) => string.IsNullOrWhiteSpace(code) ? null : code.Trim().ToLowerInvariant();
}
