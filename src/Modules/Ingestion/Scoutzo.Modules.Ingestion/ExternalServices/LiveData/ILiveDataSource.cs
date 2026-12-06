using Microsoft.Extensions.Configuration;
using Scoutzo.Modules.Ingestion.Contracts;

namespace Scoutzo.Modules.Ingestion.ExternalServices.LiveData;

/// <summary>
/// One live-data provider adapter (Ticketmaster, a showtimes feed, ...), registered with DI as <see cref="ILiveDataSource"/>.
/// Each adapter owns its credentials, mapping, retries, quota and terms; the registry only decides whether it may be used.
/// Capability interfaces (event search, showtimes, booking links) are added beside this as real adapters arrive.
/// </summary>
internal interface ILiveDataSource
{
    /// <summary>Stable lowercase id, e.g. "ticketmaster": the config key and the feature flag <c>LiveData.{Id}</c>.</summary>
    string Id { get; }

    /// <summary>Display name for the source credit, e.g. "Ticketmaster".</summary>
    string Name { get; }

    /// <summary>Credit text required by the provider's terms, if any.</summary>
    string? Attribution { get; }

    /// <summary>What this adapter implements. Granting a country happens in configuration, not here.</summary>
    IReadOnlySet<LiveDataCapability> Capabilities { get; }

    /// <summary>Credentials for this country are present (e.g. an API key in user-secrets or Key Vault).</summary>
    bool IsConfiguredFor(string country);
}

/// <summary>An adapter that supplies <see cref="LiveDataCapability.Showtimes"/> (and booking links, if it says so).</summary>
internal interface IShowtimeSource : ILiveDataSource
{
    Task<ShowtimeResult> SearchAsync(ShowtimeQuery query, CancellationToken cancellationToken);

    Task<NowShowingResult> NowShowingAsync(string country, double latitude, double longitude, CancellationToken cancellationToken);

    /// <summary>Null when the provider has no link for the screening.</summary>
    Task<string?> GetBookingUrlAsync(BookingLinkQuery query, CancellationToken cancellationToken);
}

/// <summary>An adapter that supplies <see cref="LiveDataCapability.Routes"/>.</summary>
internal interface IRouteSource : ILiveDataSource
{
    Task<RouteEstimate?> RouteAsync(RouteQuery query, CancellationToken cancellationToken);

    Task<string?> TimeZoneAtAsync(double latitude, double longitude, CancellationToken cancellationToken);
}

/// <summary>An adapter that supplies <see cref="LiveDataCapability.Weather"/>.</summary>
internal interface IWeatherSource : ILiveDataSource
{
    Task<WeatherForecast> ForecastAsync(double latitude, double longitude, int days, CancellationToken cancellationToken);
}

/// <summary>An adapter that supplies <see cref="LiveDataCapability.FlightFares"/> and <see cref="LiveDataCapability.HotelPrices"/>.</summary>
internal interface ITravelPriceSource : ILiveDataSource
{
    /// <summary>Null when the provider can't answer (unknown airport, quota used up).</summary>
    Task<FlightFares?> FlightFaresAsync(FlightFareQuery query, CancellationToken cancellationToken);

    /// <summary>Null when the provider can't answer (place not found, quota used up).</summary>
    Task<HotelPrices?> HotelPricesAsync(HotelPriceQuery query, CancellationToken cancellationToken);
}

/// <summary>
/// <c>LiveData:Providers:{id}</c>: where each provider may be used (its licence's territories) and its priority. A provider
/// with no entry, or no countries, is never used. Switching one on also needs <c>FeatureManagement:LiveData.{id}</c>.
/// </summary>
internal sealed class LiveDataOptions
{
    public const string Section = "LiveData";

    public Dictionary<string, LiveDataProviderOptions> Providers { get; init; } = new(StringComparer.OrdinalIgnoreCase);

    public const string InvalidMessage =
        "LiveData settings are incomplete: each provider needs countries (ISO 3166-1 alpha-2, e.g. US), and each flag "
        + "FeatureManagement:LiveData.{id} that is on needs LiveData:Providers:{id}.";

    /// <summary>What's wrong with the settings (empty when nothing is): checked when the app starts.</summary>
    public static IReadOnlyList<string> Problems(LiveDataOptions options, IConfiguration configuration)
    {
        var problems = new List<string>();
        foreach (var (id, provider) in options.Providers)
        {
            if (provider.Countries.Length == 0 || provider.Countries.Any(c => c is not { Length: 2 } || !c.All(char.IsAsciiLetterUpper)))
            {
                problems.Add($"LiveData:Providers:{id}:Countries");
            }
        }

        foreach (var flag in configuration.GetSection("FeatureManagement").GetChildren().Where(f => f.Key.StartsWith("LiveData.", StringComparison.Ordinal)))
        {
            if (bool.TryParse(flag.Value, out var on) && on && !options.Providers.ContainsKey(flag.Key["LiveData.".Length..]))
            {
                problems.Add($"LiveData:Providers:{flag.Key["LiveData.".Length..]}");
            }
        }

        return problems;
    }
}

internal sealed class LiveDataProviderOptions
{
    /// <summary>ISO 3166-1 alpha-2 countries the provider's licence covers, e.g. ["US"].</summary>
    public string[] Countries { get; init; } = [];

    /// <summary>Lower wins when two providers offer the same capability in a country.</summary>
    public int Priority { get; init; } = 100;
}
