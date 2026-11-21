using Scoutzo.SharedKernel;

using Scoutzo.Modules.Availability.BusinessObjects;

namespace Scoutzo.Modules.Availability.Repositories;

/// <summary>
/// Streaming availability storage. Today only <see cref="SampleAvailabilityRepository"/> (labelled sample offers); a database
/// one fed by a licensed availability provider replaces it later without changing the manager or endpoints.
/// </summary>
internal interface IAvailabilityRepository
{
    /// <returns>The title's offers in <paramref name="country"/> (possibly none), or null for an unknown title.</returns>
    Task<ItemAvailability?> GetItemAvailabilityAsync(Guid itemId, string country, CancellationToken cancellationToken);

    Task<IReadOnlyList<ProviderItem>> GetProvidersAsync(string country, CancellationToken cancellationToken);

    /// <summary>Additions and departures, newest effective date first.</summary>
    Task<PagedResult<AvailabilityChange>> GetChangesAsync(AvailabilityChangeQuery query, CancellationToken cancellationToken);
}
