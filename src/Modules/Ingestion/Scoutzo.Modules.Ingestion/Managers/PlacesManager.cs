using Scoutzo.Modules.Ingestion.Contracts;
using Scoutzo.Modules.Ingestion.ExternalServices;

namespace Scoutzo.Modules.Ingestion.Managers;

/// <summary>
/// Places for other modules (<see cref="IPlacesProvider"/>), from the configured provider client. Without one, nothing is
/// returned and the status says so, so callers explain it instead of showing invented venues.
/// </summary>
internal sealed class PlacesManager(IPlacesClient client) : IPlacesProvider
{
    public Task<PlacesProviderStatus> GetStatusAsync(CancellationToken cancellationToken) =>
        Task.FromResult(new PlacesProviderStatus(client.IsConfigured, client.ProviderName));

    public Task<IReadOnlyList<PlaceCandidate>> SearchAsync(PlaceQuery query, CancellationToken cancellationToken) =>
        client.SearchAsync(query, cancellationToken);

    public Task<PlacePage> SearchPageAsync(PlaceQuery query, string? cursor, CancellationToken cancellationToken) =>
        client.SearchPageAsync(query, cursor, cancellationToken);

    public Task<PlaceExtras?> GetExtrasAsync(string externalId, CancellationToken cancellationToken) =>
        client.GetExtrasAsync(externalId, cancellationToken);

    public Task<PlaceCandidate?> GetPlaceAsync(string externalId, CancellationToken cancellationToken) =>
        client.GetPlaceAsync(externalId, cancellationToken);

    public Task<PlaceCity?> FindCityAsync(string country, string? region, string city, CancellationToken cancellationToken) =>
        client.FindCityAsync(country, region, city, cancellationToken);

    public Task<string?> GetPhotoUriAsync(string photoName, int maxWidth, CancellationToken cancellationToken) =>
        client.GetPhotoUriAsync(photoName, maxWidth, cancellationToken);
}
