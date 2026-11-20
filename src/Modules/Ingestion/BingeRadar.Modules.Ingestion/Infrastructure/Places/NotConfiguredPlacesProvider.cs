using BingeRadar.Modules.Ingestion.Contracts;

namespace BingeRadar.Modules.Ingestion.Infrastructure.Places;

/// <summary>
/// The places adapter until a licensed provider (e.g. Google Places, Foursquare, Yelp) is chosen.
/// Returns no places, so nothing is ever invented; replace the registration in IngestionModule with a real adapter.
/// </summary>
internal sealed class NotConfiguredPlacesProvider : IPlacesProvider
{
    public bool IsConfigured => false;

    public string? ProviderName => null;

    public Task<IReadOnlyList<PlaceCandidate>> SearchAsync(PlaceQuery query, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<PlaceCandidate>>([]);

    public Task<PlaceExtras?> GetExtrasAsync(string externalId, CancellationToken cancellationToken) =>
        Task.FromResult<PlaceExtras?>(null);

    public Task<string?> GetPhotoUriAsync(string photoName, int maxWidth, CancellationToken cancellationToken) =>
        Task.FromResult<string?>(null);
}
