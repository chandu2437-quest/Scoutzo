namespace Scoutzo.Modules.Availability.Contracts;

/// <summary>
/// One way to watch a title in a country, from the licensed availability feed (TMDB's watch providers, powered by
/// JustWatch). Never inferred; no prices (the feed has none).
/// </summary>
/// <param name="Link">Where to watch: the feed's page for the title in that country.</param>
/// <param name="LogoPath">The provider's logo (a TMDB image path), when known.</param>
/// <param name="LastVerifiedAt">When the feed last confirmed it.</param>
public sealed record WatchOption(
    Guid ItemId,
    string ProviderId,
    string ProviderName,
    string? LogoPath,
    AccessType AccessType,
    string Link,
    DateTimeOffset LastVerifiedAt);

/// <summary>Where titles can be watched, for other modules (e.g. Discovery plans a night in around a film that's streaming).</summary>
public interface IWatchOptions
{
    /// <returns>
    /// The current ways to watch each title in <paramref name="country"/> (titles with none, or unknown, are simply absent).
    /// Titles are re-checked with the feed at most once a day.
    /// </returns>
    Task<IReadOnlyList<WatchOption>> GetWatchOptionsAsync(IReadOnlyCollection<Guid> itemIds, string country, CancellationToken cancellationToken);
}
