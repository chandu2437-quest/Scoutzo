namespace Scoutzo.Modules.Ingestion.Contracts;

/// <summary>How a provider offers a title, as the feed reports it.</summary>
public enum WatchOfferKind
{
    Subscription,
    Free,
    Ads,
    Rent,
    Buy,
}

/// <param name="ProviderId">The feed's provider id, e.g. "8" (Netflix at TMDB).</param>
/// <param name="LogoPath">The feed's image path for the logo (TMDB image path), or null.</param>
/// <param name="DisplayPriority">The feed's order for this country (lower first).</param>
public sealed record WatchProviderOffer(string ProviderId, string ProviderName, string? LogoPath, WatchOfferKind Kind, int DisplayPriority);

/// <param name="Country">ISO 3166-1 alpha-2.</param>
/// <param name="Link">The feed's page for this title in this country (it leads to the services); not a per-provider deep link.</param>
public sealed record CountryWatchProviders(string Country, string? Link, IReadOnlyList<WatchProviderOffer> Offers);

/// <param name="Source">For attribution and records, e.g. "tmdb-justwatch".</param>
/// <param name="Countries">Every country the feed lists for the title.</param>
public sealed record WatchProviderListing(string Source, IReadOnlyList<CountryWatchProviders> Countries);

/// <summary>
/// Where a title is streaming, per country, from a licensed feed (TMDB's watch providers, powered by JustWatch). Never
/// invented: without configuration <see cref="GetAsync"/> returns null.
/// </summary>
public interface IWatchProviderFeed
{
    /// <param name="tmdbExternalId">The catalog's TMDB external id, e.g. "movie:603" or "tv:1399".</param>
    /// <returns>The listing (possibly with no countries), or null when the feed isn't configured or doesn't know the title.</returns>
    Task<WatchProviderListing?> GetAsync(string tmdbExternalId, CancellationToken cancellationToken);
}
