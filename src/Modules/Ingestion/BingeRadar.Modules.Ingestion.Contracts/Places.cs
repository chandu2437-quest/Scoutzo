namespace BingeRadar.Modules.Ingestion.Contracts;

/// <summary>Where to look for places, e.g. restaurants or snack shops near the viewer.</summary>
/// <param name="Categories">Experience category codes, e.g. "food", "snacks".</param>
/// <param name="Latitude">Only with the viewer's consent; never stored.</param>
public sealed record PlaceQuery(
    string Country,
    string? City,
    double? Latitude,
    double? Longitude,
    int? RadiusMeters,
    IReadOnlyList<string> Categories,
    int Limit);

/// <summary>Whether a place is open/available, as the provider reported it. Unknown is never shown as open.</summary>
public enum AvailabilityStatus
{
    Unknown,
    Open,
    Closed,
}

/// <summary>
/// A place normalised from a licensed provider. Every field comes from the provider, with its source and
/// retrieval time; nothing is filled in or guessed by Quest.
/// </summary>
public sealed record PlaceCandidate(
    string ProviderId,
    string ExternalId,
    string Name,
    string? Address,
    double? Latitude,
    double? Longitude,
    double? Rating,
    int? PriceLevel,
    string? Currency,
    string Region,
    AvailabilityStatus AvailabilityStatus,
    string SourceUrl,
    DateTimeOffset RetrievedAtUtc,
    DateTimeOffset? ValidUntilUtc,
    string? RawProviderReference);

/// <summary>
/// Adapter for a licensed places provider (plan v3 §6). Until one is licensed and configured, the registered
/// implementation reports <see cref="IsConfigured"/> = false and returns nothing, so the UI says so instead of
/// showing invented venues.
/// </summary>
public interface IPlacesProvider
{
    bool IsConfigured { get; }

    /// <summary>The provider's display name for credits, or null when none is configured.</summary>
    string? ProviderName { get; }

    Task<IReadOnlyList<PlaceCandidate>> SearchAsync(PlaceQuery query, CancellationToken cancellationToken);
}
