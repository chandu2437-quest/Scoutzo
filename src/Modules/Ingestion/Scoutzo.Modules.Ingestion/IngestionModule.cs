using System.Net.Http.Headers;
using Scoutzo.BuildingBlocks.Http;
using Scoutzo.BuildingBlocks.Modules;
using Scoutzo.BuildingBlocks.Settings;
using Scoutzo.Modules.Ingestion.Contracts;
using Scoutzo.Modules.Ingestion.Endpoints;
using Scoutzo.Modules.Ingestion.ExternalServices;
using Scoutzo.Modules.Ingestion.ExternalServices.AirScraper;
using Scoutzo.Modules.Ingestion.ExternalServices.GooglePlaces;
using Scoutzo.Modules.Ingestion.ExternalServices.LiveData;
using Scoutzo.Modules.Ingestion.ExternalServices.Here;
using Scoutzo.Modules.Ingestion.ExternalServices.MovieGlu;
using Scoutzo.Modules.Ingestion.ExternalServices.WeatherApi;
using Scoutzo.Modules.Ingestion.ExternalServices.Tmdb;
using Scoutzo.Modules.Ingestion.Managers;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Microsoft.FeatureManagement;

namespace Scoutzo.Modules.Ingestion;

/// <summary>Adapters for external data providers (TMDB, Watchmode, ...). Writes to other modules only via their Contracts.</summary>
public sealed class IngestionModule : IModule
{
    public string Name => "ingestion";

    public void RegisterServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddSettings<TmdbOptions>(configuration, TmdbOptions.Section);
        services.AddHttpClient<TmdbClient>((sp, http) =>
            {
                var options = sp.GetRequiredService<IOptions<TmdbOptions>>().Value;
                http.BaseAddress = options.BaseUrl;
                http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
                if (options.BearerToken is { } token)
                {
                    http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
                }
            })
            .TrackProviderHealth("tmdb", "TMDB", sp => sp.GetRequiredService<IOptions<TmdbOptions>>().Value.IsConfigured)
            .AddStandardResilienceHandler();
        services.AddScoped<TmdbImportManager>();
        services.AddScoped<ITitleImporter>(sp => sp.GetRequiredService<TmdbImportManager>());

        // Places (plan v3 §6): Google Places when GooglePlaces:ApiKey is set (user-secrets), otherwise an adapter that
        // returns nothing, so the UI says places aren't available instead of inventing any. Read at resolve time.
        services.TryAddSingleton(TimeProvider.System);
        services.AddSettings<GooglePlacesOptions>(configuration, GooglePlacesOptions.Section);
        services.AddHttpClient<GooglePlacesClient>((sp, http) =>
            {
                http.BaseAddress = sp.GetRequiredService<IOptions<GooglePlacesOptions>>().Value.BaseUrl;
                http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            })
            .TrackProviderHealth("google-places", "Google Places", sp => sp.GetRequiredService<IOptions<GooglePlacesOptions>>().Value.IsConfigured)
            .AddStandardResilienceHandler();
        services.AddSingleton<NotConfiguredPlacesClient>();
        services.AddScoped<IPlacesClient>(sp => sp.GetRequiredService<IOptions<GooglePlacesOptions>>().Value.IsConfigured
            ? sp.GetRequiredService<GooglePlacesClient>()
            : sp.GetRequiredService<NotConfiguredPlacesClient>());

        // Managers (the places contract is answered by the manager)
        services.AddScoped<IPlacesProvider, PlacesManager>();
        services.AddScoped<IWatchProviderFeed, WatchProvidersManager>();

        // Live data (events, showtimes, booking links, prices; provider integration spec v1.1): adapters register as
        // ILiveDataSource (none yet). Each needs credentials, LiveData:Providers:{id}:Countries and the flag
        // FeatureManagement:LiveData.{id} before the registry will use it.
        services.AddFeatureManagement();
        services.AddSettings<LiveDataOptions>(configuration, LiveDataOptions.Section)
            .Validate<IConfiguration>((o, config) => LiveDataOptions.Problems(o, config).Count == 0, LiveDataOptions.InvalidMessage);
        services.AddScoped<LiveDataRegistry>();
        services.AddScoped<ILiveDataCoverage>(sp => sp.GetRequiredService<LiveDataRegistry>());
        services.AddScoped<IShowtimeProvider, ShowtimesManager>();

        // MovieGlu showtimes and booking links (MovieGlu:Client + MovieGlu:Territories:{country}; Sandbox in development).
        // One retry at most: every request counts against MovieGlu's quota.
        services.AddMemoryCache();
        services.AddSettings<MovieGluOptions>(configuration, MovieGluOptions.Section);
        services.AddHttpClient<MovieGluClient>((sp, http) =>
            {
                http.BaseAddress = sp.GetRequiredService<IOptions<MovieGluOptions>>().Value.BaseUrl;
                http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            })
            .TrackProviderHealth("movieglu", "MovieGlu", sp => sp.GetRequiredService<IOptions<MovieGluOptions>>().Value is { } m && m.Territories.Keys.Any(c => m.CredentialsFor(c) is not null))
            .AddStandardResilienceHandler(o => o.Retry.MaxRetryAttempts = 1);
        services.AddScoped<ILiveDataSource>(sp => sp.GetRequiredService<MovieGluClient>());

        // HERE routing + time zones (Here:ApiKey) and WeatherAPI.com forecasts (WeatherApi:ApiKey), for the experience
        // composer. One retry at most (quotas); answers cached in memory only.
        services.AddScoped<IRoutingProvider, RoutingManager>();
        services.AddScoped<IWeatherProvider, WeatherManager>();
        services.AddSettings<HereOptions>(configuration, HereOptions.Section);
        services.AddHttpClient<HereClient>()
            .TrackProviderHealth("here", "HERE", sp => sp.GetRequiredService<IOptions<HereOptions>>().Value.IsConfigured)
            .AddStandardResilienceHandler(o => o.Retry.MaxRetryAttempts = 1);
        services.AddScoped<ILiveDataSource>(sp => sp.GetRequiredService<HereClient>());
        services.AddSettings<WeatherApiOptions>(configuration, WeatherApiOptions.Section);
        services.AddHttpClient<WeatherApiClient>()
            .TrackProviderHealth("weatherapi", "WeatherAPI", sp => sp.GetRequiredService<IOptions<WeatherApiOptions>>().Value.IsConfigured)
            .AddStandardResilienceHandler(o => o.Retry.MaxRetryAttempts = 1);
        services.AddScoped<ILiveDataSource>(sp => sp.GetRequiredService<WeatherApiClient>());

        // Flight fares and hotel prices for trips (Air Scraper on RapidAPI; AirScraper:ApiKey). No retries: every request
        // is billed against a small monthly allowance. Searches are slow and answers large, hence the longer timeouts.
        services.AddScoped<ITravelPriceProvider, TravelPricesManager>();
        services.AddSettings<AirScraperOptions>(configuration, AirScraperOptions.Section);
        services.AddHttpClient<AirScraperClient>((sp, http) =>
            {
                var options = sp.GetRequiredService<IOptions<AirScraperOptions>>().Value;
                http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
                http.DefaultRequestHeaders.Add("x-rapidapi-host", options.BaseUrl.Host);
                if (options.IsConfigured)
                {
                    http.DefaultRequestHeaders.Add("x-rapidapi-key", options.ApiKey!.Trim());
                }
            })
            .TrackProviderHealth(AirScraperClient.ProviderId, "Air Scraper", sp => sp.GetRequiredService<IOptions<AirScraperOptions>>().Value.IsConfigured)
            .AddStandardResilienceHandler(o =>
            {
                o.Retry.ShouldHandle = _ => ValueTask.FromResult(false);
                o.AttemptTimeout.Timeout = TimeSpan.FromSeconds(40);
                o.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(45);
                o.CircuitBreaker.SamplingDuration = TimeSpan.FromSeconds(90);
            });
        services.AddScoped<ILiveDataSource>(sp => sp.GetRequiredService<AirScraperClient>());
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapIngestionEndpoints();
    }
}
