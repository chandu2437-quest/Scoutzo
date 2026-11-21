using Scoutzo.Modules.Ingestion.Contracts;

namespace Scoutzo.Api.Tests;

/// <summary>A watch-provider feed whose listing the test sets; counts calls.</summary>
public sealed class FakeWatchProviderFeed : IWatchProviderFeed
{
    public Dictionary<string, WatchProviderListing> Listings { get; } = [];

    public int Calls { get; private set; }

    public Task<WatchProviderListing?> GetAsync(string tmdbExternalId, CancellationToken cancellationToken)
    {
        Calls++;
        return Task.FromResult(Listings.GetValueOrDefault(tmdbExternalId));
    }

    public static WatchProviderListing Listing(params (string Country, string ProviderId, string Name, WatchOfferKind Kind)[] offers) =>
        new("tmdb-justwatch", [.. offers.GroupBy(o => o.Country).Select(g => new CountryWatchProviders(g.Key, $"https://www.themoviedb.org/watch?locale={g.Key}",
            [.. g.Select((o, i) => new WatchProviderOffer(o.ProviderId, o.Name, $"/logo{o.ProviderId}.jpg", o.Kind, i))]))]);
}

/// <summary>A clock the test moves forward.</summary>
public sealed class MovableTime(DateTimeOffset start) : TimeProvider
{
    public DateTimeOffset Now { get; set; } = start;

    public override DateTimeOffset GetUtcNow() => Now;
}
