using Scoutzo.Modules.Availability.Contracts;
using Scoutzo.SharedKernel;

using Scoutzo.Modules.Availability.BusinessObjects;

namespace Scoutzo.Modules.Availability.Repositories;

/// <summary>
/// Deterministic sample offers for the Catalog stub's titles in US and IN.
/// Every offer carries <c>source = "stub"</c> so clients can label it as sample data; it is NOT real availability.
/// Deep links point at provider home or search pages, never at invented title URLs.
/// The change feed is derived from the offers, so the two always agree.
/// </summary>
internal sealed class SampleAvailabilityRepository(TimeProvider timeProvider) : IAvailabilityRepository
{
    private const string Source = "stub";
    private static readonly DateTimeOffset LastVerified = new(2026, 11, 19, 5, 30, 0, TimeSpan.Zero);

    // Same fixed ids as the Catalog stub (modules share ids, never implementation).
    private static readonly (Guid Id, string Title) Hit = (Guid.Parse("01933b5e-0000-7000-8000-000000000001"), "HIT: The First Case");
    private static readonly (Guid Id, string Title) Rrr = (Guid.Parse("01933b5e-0000-7000-8000-000000000002"), "RRR");
    private static readonly (Guid Id, string Title) CrashLanding = (Guid.Parse("01933b5e-0000-7000-8000-000000000003"), "Crash Landing on You");
    private static readonly (Guid Id, string Title) SquidGame = (Guid.Parse("01933b5e-0000-7000-8000-000000000004"), "Squid Game");
    private static readonly (Guid Id, string Title) Matrix = (Guid.Parse("01933b5e-0000-7000-8000-000000000005"), "The Matrix");
    private static readonly (Guid Id, string Title) StrangerThings = (Guid.Parse("01933b5e-0000-7000-8000-000000000006"), "Stranger Things");
    private static readonly (Guid Id, string Title) Drishyam2 = (Guid.Parse("01933b5e-0000-7000-8000-000000000007"), "Drishyam 2");
    private static readonly (Guid Id, string Title) Vikram = (Guid.Parse("01933b5e-0000-7000-8000-000000000008"), "Vikram");
    private static readonly (Guid Id, string Title) Panchayat = (Guid.Parse("01933b5e-0000-7000-8000-000000000009"), "Panchayat");
    private static readonly (Guid Id, string Title) Jawan = (Guid.Parse("01933b5e-0000-7000-8000-00000000000a"), "Jawan");

    private static readonly HashSet<Guid> KnownItems =
        [Hit.Id, Rrr.Id, CrashLanding.Id, SquidGame.Id, Matrix.Id, StrangerThings.Id, Drishyam2.Id, Vikram.Id, Panchayat.Id, Jawan.Id];

    private sealed record Provider(string Id, string Name, string HomeUrl, Func<string, string>? SearchUrl = null)
    {
        public string LinkFor(string title) => SearchUrl?.Invoke(Uri.EscapeDataString(title)) ?? HomeUrl;
    }

    private static readonly Provider Netflix = new("netflix", "Netflix", "https://www.netflix.com/", q => $"https://www.netflix.com/search?q={q}");
    private static readonly Provider PrimeVideo = new("prime-video", "Prime Video", "https://www.primevideo.com/");
    private static readonly Provider AppleTv = new("apple-tv", "Apple TV", "https://tv.apple.com/", q => $"https://tv.apple.com/search?term={q}");
    private static readonly Provider HboMax = new("hbo-max", "HBO Max", "https://www.hbomax.com/");
    private static readonly Provider Tubi = new("tubi", "Tubi", "https://tubitv.com/", q => $"https://tubitv.com/search/{q}");
    private static readonly Provider Aha = new("aha", "aha", "https://www.aha.video/");
    private static readonly Provider JioHotstar = new("jiohotstar", "JioHotstar", "https://www.hotstar.com/in");
    private static readonly Provider Zee5 = new("zee5", "ZEE5", "https://www.zee5.com/");
    private static readonly Provider SonyLiv = new("sonyliv", "Sony LIV", "https://www.sonyliv.com/");

    private static readonly Dictionary<string, IReadOnlyList<ProviderItem>> ProvidersByCountry = new()
    {
        ["US"] =
        [
            Dto(Netflix, AccessType.Subscription),
            Dto(PrimeVideo, AccessType.Subscription, AccessType.Rent, AccessType.Buy),
            Dto(AppleTv, AccessType.Subscription, AccessType.Rent, AccessType.Buy),
            Dto(HboMax, AccessType.Subscription),
            Dto(Tubi, AccessType.Ads),
            Dto(Aha, AccessType.Subscription),
        ],
        ["IN"] =
        [
            Dto(Netflix, AccessType.Subscription),
            Dto(PrimeVideo, AccessType.Subscription, AccessType.Rent, AccessType.Buy),
            Dto(JioHotstar, AccessType.Subscription, AccessType.Ads),
            Dto(Zee5, AccessType.Subscription),
            Dto(SonyLiv, AccessType.Subscription),
            Dto(Aha, AccessType.Subscription),
            Dto(AppleTv, AccessType.Rent, AccessType.Buy),
        ],
    };

    private sealed record StubOffer(string Country, Guid ItemId, string Title, Offer Offer);

    private static readonly IReadOnlyList<StubOffer> Offers =
    [
        // HIT: The First Case
        O("IN", Hit, PrimeVideo, AccessType.Subscription, VideoQuality.Hd, D(2020, 4, 1), AvailableFromKind.Published),
        O("US", Hit, PrimeVideo, AccessType.Subscription, VideoQuality.Hd, D(2020, 4, 1), AvailableFromKind.Published),
        O("US", Hit, Tubi, AccessType.Ads, VideoQuality.Hd, D(2026, 11, 12), AvailableFromKind.FirstObserved),

        // RRR
        O("IN", Rrr, Zee5, AccessType.Subscription, VideoQuality.Uhd, D(2022, 5, 20), AvailableFromKind.Published, leaving: (D(2026, 12, 5), LeavingKind.Confirmed)),
        O("IN", Rrr, Netflix, AccessType.Subscription, VideoQuality.Uhd, D(2022, 5, 20), AvailableFromKind.Published),
        O("US", Rrr, Netflix, AccessType.Subscription, VideoQuality.Uhd, D(2022, 5, 20), AvailableFromKind.Published, leaving: (D(2026, 12, 15), LeavingKind.Predicted)),

        // Crash Landing on You
        O("US", CrashLanding, Netflix, AccessType.Subscription, VideoQuality.Hd, D(2019, 12, 14), AvailableFromKind.Published),
        O("IN", CrashLanding, Netflix, AccessType.Subscription, VideoQuality.Hd, D(2019, 12, 14), AvailableFromKind.Published),

        // Squid Game
        O("US", SquidGame, Netflix, AccessType.Subscription, VideoQuality.Uhd, D(2021, 9, 17), AvailableFromKind.Published),
        O("IN", SquidGame, Netflix, AccessType.Subscription, VideoQuality.Uhd, D(2021, 9, 17), AvailableFromKind.Published),

        // The Matrix
        O("US", Matrix, HboMax, AccessType.Subscription, VideoQuality.Uhd, D(2024, 6, 1), AvailableFromKind.FirstObserved, leaving: (D(2026, 11, 30), LeavingKind.Confirmed)),
        O("US", Matrix, AppleTv, AccessType.Rent, VideoQuality.Uhd, D(2023, 1, 10), AvailableFromKind.FirstObserved, price: (3.99m, "USD")),
        O("US", Matrix, AppleTv, AccessType.Buy, VideoQuality.Uhd, D(2023, 1, 10), AvailableFromKind.FirstObserved, price: (14.99m, "USD")),
        O("US", Matrix, PrimeVideo, AccessType.Rent, VideoQuality.Hd, D(2023, 1, 10), AvailableFromKind.FirstObserved, price: (3.99m, "USD")),
        O("IN", Matrix, PrimeVideo, AccessType.Rent, VideoQuality.Hd, D(2023, 3, 2), AvailableFromKind.FirstObserved, price: (120m, "INR")),
        O("IN", Matrix, AppleTv, AccessType.Buy, VideoQuality.Uhd, D(2023, 3, 2), AvailableFromKind.FirstObserved, price: (490m, "INR")),

        // Stranger Things
        O("US", StrangerThings, Netflix, AccessType.Subscription, VideoQuality.Uhd, D(2016, 7, 15), AvailableFromKind.Published),
        O("IN", StrangerThings, Netflix, AccessType.Subscription, VideoQuality.Uhd, D(2016, 7, 15), AvailableFromKind.Published),

        // Drishyam 2
        O("IN", Drishyam2, PrimeVideo, AccessType.Subscription, VideoQuality.Hd, D(2021, 2, 19), AvailableFromKind.Published),
        O("IN", Drishyam2, SonyLiv, AccessType.Subscription, VideoQuality.Hd, D(2026, 11, 15), AvailableFromKind.Published),
        O("US", Drishyam2, PrimeVideo, AccessType.Subscription, VideoQuality.Hd, D(2021, 2, 19), AvailableFromKind.Published),

        // Vikram: India only (shows the "not streaming in your country" case for US).
        O("IN", Vikram, JioHotstar, AccessType.Subscription, VideoQuality.Hd, D(2022, 7, 8), AvailableFromKind.Published),

        // Panchayat
        O("IN", Panchayat, PrimeVideo, AccessType.Subscription, VideoQuality.Hd, D(2020, 4, 3), AvailableFromKind.Published),
        O("US", Panchayat, PrimeVideo, AccessType.Subscription, VideoQuality.Hd, D(2020, 4, 3), AvailableFromKind.Published),

        // Jawan
        O("IN", Jawan, Netflix, AccessType.Subscription, VideoQuality.Uhd, D(2023, 11, 2), AvailableFromKind.Published),
        O("US", Jawan, Netflix, AccessType.Subscription, VideoQuality.Uhd, D(2023, 11, 2), AvailableFromKind.Published),
    ];

    private static readonly IReadOnlyList<(string Country, AvailabilityChange Change)> Changes = DeriveChanges();

    public Task<ItemAvailability?> GetItemAvailabilityAsync(Guid itemId, string country, CancellationToken cancellationToken)
    {
        if (!KnownItems.Contains(itemId))
        {
            return Task.FromResult<ItemAvailability?>(null);
        }

        var offers = Offers
            .Where(o => o.ItemId == itemId && o.Country == country)
            .Select(o => o.Offer)
            .ToList();

        return Task.FromResult<ItemAvailability?>(new ItemAvailability(itemId, country, offers));
    }

    public Task<IReadOnlyList<ProviderItem>> GetProvidersAsync(string country, CancellationToken cancellationToken) =>
        Task.FromResult(ProvidersByCountry.GetValueOrDefault(country) ?? []);

    public Task<PagedResult<AvailabilityChange>> GetChangesAsync(AvailabilityChangeQuery query, CancellationToken cancellationToken)
    {
        // Default window: the last 30 days, plus every upcoming departure.
        var since = query.Since ?? DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime).AddDays(-30);

        var matches = Changes
            .Where(c => c.Country == query.Country && c.Change.EffectiveDate >= since)
            .Select(c => c.Change)
            .Where(c => query.Type is null || c.ChangeType == query.Type);

        // Departures read best soonest-first; anything else newest-first.
        var ordered = (query.Type == AvailabilityChangeType.Leaving
                ? matches.OrderBy(c => c.EffectiveDate)
                : matches.OrderByDescending(c => c.EffectiveDate))
            .ThenBy(c => c.Title, StringComparer.Ordinal)
            .ThenBy(c => c.ProviderId, StringComparer.Ordinal)
            .ToList();

        var page = ordered.Skip((query.Page - 1) * query.PageSize).Take(query.PageSize).ToList();
        return Task.FromResult(new PagedResult<AvailabilityChange>(page, query.Page, query.PageSize, ordered.Count));
    }

    private static List<(string, AvailabilityChange)> DeriveChanges()
    {
        var changes = new List<(string Country, AvailabilityChange Change)>();
        foreach (var (country, itemId, title, offer) in Offers)
        {
            if (offer.AvailableFrom is { } from)
            {
                var kind = offer.AvailableFromKind == AvailableFromKind.Published ? ChangeDateKind.Published : ChangeDateKind.FirstObserved;
                changes.Add((country, new AvailabilityChange(
                    itemId, title, offer.ProviderId, offer.ProviderName, AvailabilityChangeType.Added, from, kind, At(from))));
            }

            if (offer is { LeavingOn: { } leaving, LeavingKind: { } leavingKind })
            {
                var kind = leavingKind == LeavingKind.Confirmed ? ChangeDateKind.Confirmed : ChangeDateKind.Predicted;
                var observed = leavingKind == LeavingKind.Confirmed ? At(D(2026, 11, 10)) : At(D(2026, 11, 18));
                changes.Add((country, new AvailabilityChange(
                    itemId, title, offer.ProviderId, offer.ProviderName, AvailabilityChangeType.Leaving, leaving, kind, observed)));
            }
        }

        // Rent and buy offers from one provider are one change, not two.
        return changes
            .DistinctBy(c => (c.Country, c.Change.ItemId, c.Change.ProviderId, c.Change.ChangeType, c.Change.EffectiveDate))
            .ToList();
    }

    private static StubOffer O(
        string country, (Guid Id, string Title) item, Provider provider, AccessType accessType, VideoQuality quality,
        DateOnly? availableFrom, AvailableFromKind availableFromKind,
        (decimal Amount, string Currency)? price = null,
        (DateOnly On, LeavingKind Kind)? leaving = null) =>
        new(country, item.Id, item.Title, new Offer(
            provider.Id, provider.Name, accessType, price?.Amount, price?.Currency, quality, provider.LinkFor(item.Title),
            availableFrom, availableFromKind, leaving?.On, leaving?.Kind, Source, LastVerified));

    private static ProviderItem Dto(Provider provider, params AccessType[] accessTypes) =>
        new(provider.Id, provider.Name, LogoPath: null, accessTypes);

    private static DateOnly D(int year, int month, int day) => new(year, month, day);

    private static DateTimeOffset At(DateOnly date) => new(date.ToDateTime(new TimeOnly(6, 0)), TimeSpan.Zero);
}
