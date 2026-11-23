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
