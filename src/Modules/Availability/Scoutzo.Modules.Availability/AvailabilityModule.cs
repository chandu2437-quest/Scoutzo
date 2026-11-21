using Scoutzo.BuildingBlocks.Modules;
using Scoutzo.Modules.Availability.Endpoints;
using Scoutzo.Modules.Availability.Managers;
using Scoutzo.Modules.Availability.Repositories;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Scoutzo.Modules.Availability;

/// <summary>Where a title can be watched: title x provider x country x access type over time, with change history.</summary>
public sealed class AvailabilityModule : IModule
{
    public string Name => "availability";

    public void RegisterServices(IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddSingleton(TimeProvider.System);
        // Repositories: labelled sample offers until a licensed availability provider is connected.
        services.AddSingleton<IAvailabilityRepository, SampleAvailabilityRepository>();

        // Managers
        services.AddScoped<AvailabilityManager>();
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapAvailabilityEndpoints();
    }
}
