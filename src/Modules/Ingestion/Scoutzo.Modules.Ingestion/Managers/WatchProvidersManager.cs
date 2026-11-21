using Scoutzo.Modules.Ingestion.Contracts;
using Scoutzo.Modules.Ingestion.ExternalServices.Tmdb;

namespace Scoutzo.Modules.Ingestion.Managers;

/// <summary>
/// The watch-provider feed for other modules: TMDB's per-country lists (powered by JustWatch), mapped to the contract.
/// One TMDB call per title; callers decide how often to ask.
/// </summary>
internal sealed class WatchProvidersManager(TmdbClient tmdb) : IWatchProviderFeed
{
    public const string Source = "tmdb-justwatch";

    public async Task<WatchProviderListing?> GetAsync(string tmdbExternalId, CancellationToken cancellationToken)
    {
        if (!tmdb.IsConfigured || !TryParse(tmdbExternalId, out var tv, out var id))
        {
            return null;
        }

        var result = await tmdb.GetWatchProvidersAsync(tv, id, cancellationToken);
        return result is null ? null : Map(result);
    }

    internal static WatchProviderListing Map(TmdbWatchProviders result) =>
        new(Source, [.. (result.Results ?? []).Select(c => new CountryWatchProviders(c.Key.ToUpperInvariant(), c.Value.Link,
        [
            .. Offers(c.Value.Flatrate, WatchOfferKind.Subscription),
            .. Offers(c.Value.Free, WatchOfferKind.Free),
            .. Offers(c.Value.Ads, WatchOfferKind.Ads),
            .. Offers(c.Value.Rent, WatchOfferKind.Rent),
            .. Offers(c.Value.Buy, WatchOfferKind.Buy),
        ]))]);

    private static IEnumerable<WatchProviderOffer> Offers(List<TmdbWatchProvider>? list, WatchOfferKind kind) =>
        (list ?? []).Where(p => !string.IsNullOrWhiteSpace(p.ProviderName))
            .Select(p => new WatchProviderOffer(p.ProviderId.ToString(System.Globalization.CultureInfo.InvariantCulture), p.ProviderName!, p.LogoPath, kind, p.DisplayPriority));

    /// <summary>"movie:603" → (false, 603); "tv:1399" → (true, 1399).</summary>
    internal static bool TryParse(string externalId, out bool tv, out int id)
    {
        var parts = externalId.Split(':');
        tv = parts.Length == 2 && parts[0] == "tv";
        id = 0;
        return parts.Length == 2 && (parts[0] is "movie" or "tv") && int.TryParse(parts[1], out id) && id > 0;
    }
}
