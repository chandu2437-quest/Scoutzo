using Scoutzo.Modules.Ingestion.Contracts;

namespace Scoutzo.Modules.Ingestion.ExternalServices;

/// <summary>A licensed places provider's API (Google Places today). Returns only what the provider reports.</summary>
internal interface IPlacesClient
{
    bool IsConfigured { get; }

    /// <summary>For attribution, e.g. "Google Maps"; null when not configured.</summary>
    string? ProviderName { get; }

    Task<IReadOnlyList<PlaceCandidate>> SearchAsync(PlaceQuery query, CancellationToken cancellationToken);

    Task<PlacePage> SearchPageAsync(PlaceQuery query, string? cursor, CancellationToken cancellationToken);

    Task<PlaceExtras?> GetExtrasAsync(string externalId, CancellationToken cancellationToken);

    Task<PlaceCandidate?> GetPlaceAsync(string externalId, CancellationToken cancellationToken);

    Task<PlaceCity?> FindCityAsync(string country, string? region, string city, CancellationToken cancellationToken);

    Task<string?> GetPhotoUriAsync(string photoName, int maxWidth, CancellationToken cancellationToken);
}
