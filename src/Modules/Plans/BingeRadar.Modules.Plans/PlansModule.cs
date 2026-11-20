using BingeRadar.BuildingBlocks.Modules;
using BingeRadar.BuildingBlocks.Persistence;
using BingeRadar.Modules.Plans.Application;
using BingeRadar.Modules.Plans.Endpoints;
using BingeRadar.Modules.Plans.Infrastructure;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace BingeRadar.Modules.Plans;

/// <summary>Plans: dated, ordered lists of ideas, titles and custom items with local times, budget and status (draft, scheduled, completed, cancelled).</summary>
public sealed class PlansModule : IModule
{
    public string Name => "plans";

    public void RegisterServices(IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddModuleDbContext<PlansDbContext>(PlansDbContext.Schema);
        services.AddOptions<Limits>().Bind(configuration.GetSection("Plans:Limits"));
        services.AddScoped<PlansService>();
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPlansEndpoints();
    }

    public Task InitializeAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        ModuleDatabase.MigrateModuleDatabaseAsync<PlansDbContext>(services, cancellationToken);
}
