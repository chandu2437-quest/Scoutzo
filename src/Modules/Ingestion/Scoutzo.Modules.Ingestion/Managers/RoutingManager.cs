using Scoutzo.Modules.Ingestion.Contracts;
using Scoutzo.Modules.Ingestion.ExternalServices.LiveData;

namespace Scoutzo.Modules.Ingestion.Managers;

/// <summary>Answers <see cref="IRoutingProvider"/> with the route adapter the registry allows for the country; null when none.</summary>
internal sealed class RoutingManager(LiveDataRegistry registry) : IRoutingProvider
{
    public async Task<RouteEstimate?> RouteAsync(RouteQuery query, CancellationToken cancellationToken) =>
        await registry.ResolveAsync(query.Country, LiveDataCapability.Routes) is IRouteSource source
            ? await source.RouteAsync(query, cancellationToken)
            : null;

    public async Task<string?> TimeZoneAtAsync(string country, double latitude, double longitude, CancellationToken cancellationToken) =>
        await registry.ResolveAsync(country, LiveDataCapability.Routes) is IRouteSource source
            ? await source.TimeZoneAtAsync(latitude, longitude, cancellationToken)
            : null;
}

/// <summary>Answers <see cref="IWeatherProvider"/> with the weather adapter the registry allows for the country; null when none.</summary>
internal sealed class WeatherManager(LiveDataRegistry registry) : IWeatherProvider
{
    public async Task<WeatherForecast?> ForecastAsync(string country, double latitude, double longitude, int days, CancellationToken cancellationToken) =>
        await registry.ResolveAsync(country, LiveDataCapability.Weather) is IWeatherSource source
            ? await source.ForecastAsync(latitude, longitude, days, cancellationToken)
            : null;
}

/// <summary>
/// Answers <see cref="ITravelPriceProvider"/> with the fares adapter the registry allows for the country; null when none.
/// A provider failure is null too (logged): prices are an extra, and the page keeps its links out.
/// </summary>
internal sealed class TravelPricesManager(LiveDataRegistry registry, Microsoft.Extensions.Logging.ILogger<TravelPricesManager> logger) : ITravelPriceProvider
{
    public async Task<FlightFares?> FlightFaresAsync(FlightFareQuery query, CancellationToken cancellationToken)
    {
        if (await registry.ResolveAsync(query.Country, LiveDataCapability.FlightFares) is not ITravelPriceSource source)
        {
            return null;
        }

        try
        {
            return await source.FlightFaresAsync(query, cancellationToken);
        }
        catch (Exception ex) when (ex is HttpRequestException or System.Text.Json.JsonException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            Log.Failed(logger, source.Name, "flight fares", ex);
            return null;
        }
    }

    public async Task<HotelPrices?> HotelPricesAsync(HotelPriceQuery query, CancellationToken cancellationToken)
    {
        if (await registry.ResolveAsync(query.Country, LiveDataCapability.HotelPrices) is not ITravelPriceSource source)
        {
            return null;
        }

        try
        {
            return await source.HotelPricesAsync(query, cancellationToken);
        }
        catch (Exception ex) when (ex is HttpRequestException or System.Text.Json.JsonException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            Log.Failed(logger, source.Name, "hotel prices", ex);
            return null;
        }
    }
}

internal static partial class Log
{
    [Microsoft.Extensions.Logging.LoggerMessage(Level = Microsoft.Extensions.Logging.LogLevel.Warning, Message = "{Provider} could not answer {What}")]
    public static partial void Failed(Microsoft.Extensions.Logging.ILogger logger, string provider, string what, Exception ex);
}
