using System.Net.Http.Headers;
using Scoutzo.BuildingBlocks.Modules;
using Scoutzo.Modules.Ingestion.Contracts;
using Scoutzo.Modules.Ingestion.Endpoints;
using Scoutzo.Modules.Ingestion.ExternalServices;
using Scoutzo.Modules.Ingestion.ExternalServices.GooglePlaces;
using Scoutzo.Modules.Ingestion.ExternalServices.Tmdb;
using Scoutzo.Modules.Ingestion.Managers;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Scoutzo.Modules.Ingestion;

/// <summary>Adapters for external data providers (TMDB, Watchmode, ...). Writes to other modules only via their Contracts.</summary>
public sealed class IngestionModule : IModule
{
    public string Name => "ingestion";

    public void RegisterServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<TmdbOptions>().Bind(configuration.GetSection(TmdbOptions.Section));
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
            .AddStandardResilienceHandler();
        services.AddScoped<TmdbImportManager>();

        // Places (plan v3 §6): Google Places when GooglePlaces:ApiKey is set (user-secrets), otherwise an adapter that
        // returns nothing, so the UI says places aren't available instead of inventing any. Read at resolve time.
        services.TryAddSingleton(TimeProvider.System);
        services.AddOptions<GooglePlacesOptions>().Bind(configuration.GetSection(GooglePlacesOptions.Section));
        services.AddHttpClient<GooglePlacesClient>((sp, http) =>
            {
                http.BaseAddress = sp.GetRequiredService<IOptions<GooglePlacesOptions>>().Value.BaseUrl;
                http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            })
            .AddStandardResilienceHandler();
        services.AddSingleton<NotConfiguredPlacesClient>();
        services.AddScoped<IPlacesClient>(sp => sp.GetRequiredService<IOptions<GooglePlacesOptions>>().Value.IsConfigured
            ? sp.GetRequiredService<GooglePlacesClient>()
            : sp.GetRequiredService<NotConfiguredPlacesClient>());

        // Managers (the places contract is answered by the manager)
        services.AddScoped<IPlacesProvider, PlacesManager>();
        services.AddScoped<IWatchProviderFeed, WatchProvidersManager>();
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapIngestionEndpoints();
    }
}
