using Scoutzo.BuildingBlocks.Modules;
using Scoutzo.Modules.Analytics.Endpoints;
using Scoutzo.Modules.Analytics.Managers;
using Scoutzo.Modules.Analytics.Repositories;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.FeatureManagement;

namespace Scoutzo.Modules.Analytics;

/// <summary>
/// Anonymous usage counts: funnel steps and outbound clicks. No user ids, addresses or IPs; counts in memory and one
/// log line per event (nothing is written to the database).
/// </summary>
public sealed class AnalyticsModule : IModule
{
    public string Name => "analytics";

    public void RegisterServices(IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddFeatureManagement();

        // Repositories (in memory: see InMemoryEventCounts)
        services.AddSingleton<IEventCounts, InMemoryEventCounts>();

        // Managers
        services.AddScoped<UsageManager>();
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapAnalyticsEndpoints();
    }
}
