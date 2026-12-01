using Scoutzo.Modules.Ingestion.Contracts;

namespace Scoutzo.Modules.Ingestion.ExternalServices;

/// <summary>
/// The places adapter until a licensed provider (e.g. Google Places, Foursquare, Yelp) is chosen.
/// Returns no places, so nothing is ever invented; register a real client in IngestionModule.
/// </summary>
internal sealed class NotConfiguredPlacesClient : IPlacesClient
{
    public bool IsConfigured => false;

    public string? ProviderName => null;

    public Task<IReadOnlyList<PlaceCandidate>> SearchAsync(PlaceQuery query, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<PlaceCandidate>>([]);

    public Task<PlacePage> SearchPageAsync(PlaceQuery query, string? cursor, CancellationToken cancellationToken) =>
        Task.FromResult(new PlacePage([], null));

    public Task<PlaceExtras?> GetExtrasAsync(string externalId, CancellationToken cancellationToken) =>
        Task.FromResult<PlaceExtras?>(null);

    public Task<PlaceCandidate?> GetPlaceAsync(string externalId, CancellationToken cancellationToken) =>
        Task.FromResult<PlaceCandidate?>(null);

    public Task<PlaceCity?> FindCityAsync(string country, string? region, string city, CancellationToken cancellationToken) =>
        Task.FromResult<PlaceCity?>(null);

    public Task<string?> GetPhotoUriAsync(string photoName, int maxWidth, CancellationToken cancellationToken) =>
        Task.FromResult<string?>(null);
}
