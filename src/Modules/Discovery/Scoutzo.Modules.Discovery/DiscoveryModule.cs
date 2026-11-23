using Scoutzo.BuildingBlocks.Modules;
using Scoutzo.Modules.Discovery.BusinessObjects;
using Scoutzo.Modules.Discovery.Managers;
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
        // Managers (no repositories or external services of its own: Discovery works through other modules' contracts)
        services.AddScoped<SearchMemory>();
        services.AddScoped<HomePlacesManager>();
        services.AddScoped<BrowsePlacesManager>();
        services.AddScoped<LiveDataManager>();
        services.AddScoped<ShowtimesManager>();
        services.AddScoped<NowShowingManager>();
        services.AddScoped<CityPoints>();
        services.AddScoped<ExperienceContextManager>();
        services.AddScoped<WeatherNowManager>();
        services.AddScoped<TravelTimes>();
        services.AddScoped<ExperienceComposer>();
        services.AddMemoryCache();
        services.AddScoped<RecommendationManager>();
        services.AddScoped<NearbyPlacesManager>();
        services.AddScoped<EveningPlanManager>();
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapDiscoveryEndpoints();
    }
}
