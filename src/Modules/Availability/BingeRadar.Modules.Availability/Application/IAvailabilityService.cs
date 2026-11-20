using BingeRadar.SharedKernel;

namespace BingeRadar.Modules.Availability.Application;

/// <summary>Operations behind the Availability HTTP endpoints. Layer 2 uses <see cref="StubAvailabilityService"/>.</summary>
internal interface IAvailabilityService
{
    /// <returns>The title's offers in <paramref name="country"/> (possibly none), or null for an unknown title.</returns>
    Task<ItemAvailability?> GetItemAvailabilityAsync(Guid itemId, string country, CancellationToken cancellationToken);

    Task<IReadOnlyList<ProviderDto>> GetProvidersAsync(string country, CancellationToken cancellationToken);

    /// <summary>Additions and departures, newest effective date first.</summary>
    Task<PagedResult<AvailabilityChange>> GetChangesAsync(AvailabilityChangeQuery query, CancellationToken cancellationToken);
}
