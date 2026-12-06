namespace Scoutzo.Modules.Ingestion.Contracts;

/// <summary>
/// Live data a licensed provider can supply for a country (provider integration spec v1.1 §5). A capability nobody
/// supplies is reported as unsupported, and the UI says so; it is never simulated.
/// </summary>
public enum LiveDataCapability
{
    /// <summary>Concerts, sports, comedy and other ticketed events near a place.</summary>
    EventSearch,

    /// <summary>Which cinemas show a movie, and when.</summary>
    Showtimes,

    /// <summary>A provider-checked link to buy tickets for one event occurrence or screening.</summary>
    BookingLinks,

    /// <summary>Ticket price ranges, as the provider reports them (never a guess; unknown is null, not zero).</summary>
    PriceRanges,

    /// <summary>Travel time and distance between two points for a mode and departure time (traffic-aware where supported).</summary>
    Routes,

    /// <summary>Forecasts, sunrise/sunset and official alerts for a location.</summary>
    Weather,

    /// <summary>Flight fares between two airports for given dates, as the provider found them (never a guess).</summary>
    FlightFares,

    /// <summary>Nightly hotel prices in a place for given dates, as the provider found them (never a guess).</summary>
    HotelPrices,
}

/// <summary>Whether one capability is available in a country, and from whom (shown as the source credit).</summary>
/// <param name="ProviderName">Display name, e.g. "Ticketmaster"; null when unsupported.</param>
/// <param name="Attribution">Credit text the provider's terms require, if any.</param>
public sealed record LiveDataSupport(LiveDataCapability Capability, bool Supported, string? ProviderName, string? Attribution);

/// <summary>Every capability for one country, in <see cref="LiveDataCapability"/> order.</summary>
public sealed record LiveDataCoverage(string Country, IReadOnlyList<LiveDataSupport> Capabilities);

/// <summary>
/// The regional provider registry: which live-data capabilities are switched on for a country. A provider counts only when
/// it is configured (credentials present), its feature flag <c>LiveData.{providerId}</c> is on and the country is in its
/// allowed list; the highest priority wins.
/// </summary>
public interface ILiveDataCoverage
{
    Task<LiveDataCoverage> GetCoverageAsync(string country, CancellationToken cancellationToken);
}
