using Scoutzo.Modules.Availability.BusinessObjects;
using Scoutzo.SharedKernel;

namespace Scoutzo.Modules.Availability.Repositories;

/// <summary>
/// Streaming offers with their history (first observed, last verified, removed), from a licensed feed. SQL Server when a
/// database is configured; otherwise nothing is stored (<see cref="IsPersistent"/> is false) and offers are only shown live.
/// </summary>
internal interface IAvailabilityRepository
{
    bool IsPersistent { get; }

    /// <returns>When the title was last fetched from <paramref name="source"/>, or null if never.</returns>
    Task<DateTimeOffset?> GetLastCheckAsync(Guid itemId, string source, CancellationToken cancellationToken);

    /// <summary>
    /// Records a fetch: offers new since the last check are first observed now (or marked as already there on the first ever
    /// check), ones still listed are re-verified, and ones no longer listed are marked removed.
    /// </summary>
    Task SaveCheckAsync(Guid itemId, string source, IReadOnlyList<FeedOffer> current, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>The title's current (not removed) offers in a country.</summary>
    Task<IReadOnlyList<OfferRecord>> GetCurrentAsync(Guid itemId, string country, CancellationToken cancellationToken);

    /// <summary>Providers with at least one current offer in a country.</summary>
    Task<IReadOnlyList<ProviderItem>> GetProvidersAsync(string country, CancellationToken cancellationToken);

    /// <summary>Offers that appeared after we started tracking the title (never ones there at the first check), newest first.</summary>
    Task<PagedResult<OfferRecord>> GetAddedAsync(string country, DateTimeOffset since, int page, int pageSize, CancellationToken cancellationToken);
}
