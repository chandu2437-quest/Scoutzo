using BingeRadar.BuildingBlocks.Modules;
using BingeRadar.Modules.Availability.Application;
using BingeRadar.Modules.Availability.Endpoints;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace BingeRadar.Modules.Availability;

/// <summary>Where a title can be watched: title x provider x country x access type over time, with change history.</summary>
public sealed class AvailabilityModule : IModule
{
    public string Name => "availability";

    public void RegisterServices(IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddSingleton(TimeProvider.System);
        // Layer 2: in-memory stub. Layer 3 swaps this for the database-backed implementation.
        services.AddSingleton<IAvailabilityService, StubAvailabilityService>();
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapAvailabilityEndpoints();
    }
}
