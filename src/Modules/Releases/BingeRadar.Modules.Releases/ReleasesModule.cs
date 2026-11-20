using BingeRadar.BuildingBlocks.Modules;
using BingeRadar.BuildingBlocks.Persistence;
using BingeRadar.Modules.Releases.Application;
using BingeRadar.Modules.Releases.Contracts;
using BingeRadar.Modules.Releases.Endpoints;
using BingeRadar.Modules.Releases.Infrastructure;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace BingeRadar.Modules.Releases;

/// <summary>Theatrical and OTT release events per country; release calendars.</summary>
public sealed class ReleasesModule : IModule
{
    public string Name => "releases";

    public void RegisterServices(IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddModuleDbContext<ReleasesDbContext>(ReleasesDbContext.Schema);

        // With a database: real release events. Without one: empty results (release dates are never invented).
        services.AddSingleton<EmptyReleasesService>();
        services.AddScoped<EfReleasesService>();
        services.AddScoped<IReleasesService>(sp => ModuleDatabase.IsConfigured(sp.GetRequiredService<IConfiguration>())
            ? sp.GetRequiredService<EfReleasesService>()
            : sp.GetRequiredService<EmptyReleasesService>());

        services.AddScoped<IReleaseImporter, ReleaseImporter>();
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapReleasesEndpoints();
    }

    public Task InitializeAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        ModuleDatabase.MigrateModuleDatabaseAsync<ReleasesDbContext>(services, cancellationToken);
}
