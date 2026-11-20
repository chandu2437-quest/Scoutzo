using System.Net.Http.Headers;
using BingeRadar.BuildingBlocks.Modules;
using BingeRadar.Modules.Ingestion.Application;
using BingeRadar.Modules.Ingestion.Contracts;
using BingeRadar.Modules.Ingestion.Endpoints;
using BingeRadar.Modules.Ingestion.Infrastructure.Places;
using BingeRadar.Modules.Ingestion.Infrastructure.Tmdb;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace BingeRadar.Modules.Ingestion;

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
        services.AddScoped<TmdbImportService>();

        // Places: no licensed provider yet (plan v3 §6). Swap in a real adapter here; nothing else changes.
        services.AddSingleton<IPlacesProvider, NotConfiguredPlacesProvider>();
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapIngestionEndpoints();
    }
}
