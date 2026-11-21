using Scoutzo.BuildingBlocks.Modules;
using Scoutzo.Modules.Discovery.Application;
using Scoutzo.Modules.Discovery.Endpoints;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Scoutzo.Modules.Discovery;

/// <summary>Recommendations (occasion → ranked ideas with reasons) and, later, search and natural-language search.</summary>
public sealed class DiscoveryModule : IModule
{
    public string Name => "discovery";

    public void RegisterServices(IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<RecommendationService>();
        services.AddScoped<NearbyPlacesService>();
        services.AddScoped<EveningPlanner>();
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapDiscoveryEndpoints();
    }
}
