using Scoutzo.Modules.Availability.BusinessObjects;
using Scoutzo.Modules.Availability.Repositories;
using Scoutzo.SharedKernel;

namespace Scoutzo.Modules.Availability.Managers;

/// <summary>
/// Where a title can be watched in a country, the providers there, and what's arriving or leaving. Availability is never
/// inferred: it comes only from the repository's data source, with its source and verification time.
/// </summary>
internal sealed class AvailabilityManager(IAvailabilityRepository availability)
{
    /// <returns>The title's offers in <paramref name="country"/> (possibly none), or null for an unknown title.</returns>
    public Task<ItemAvailability?> GetItemAvailabilityAsync(Guid itemId, string country, CancellationToken cancellationToken) =>
        availability.GetItemAvailabilityAsync(itemId, country, cancellationToken);

    public Task<IReadOnlyList<ProviderItem>> GetProvidersAsync(string country, CancellationToken cancellationToken) =>
        availability.GetProvidersAsync(country, cancellationToken);

    /// <summary>Additions and departures, newest effective date first.</summary>
    public Task<PagedResult<AvailabilityChange>> GetChangesAsync(AvailabilityChangeQuery query, CancellationToken cancellationToken) =>
        availability.GetChangesAsync(query, cancellationToken);
}
