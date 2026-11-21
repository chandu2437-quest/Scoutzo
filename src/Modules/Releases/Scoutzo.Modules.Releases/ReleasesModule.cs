using Scoutzo.BuildingBlocks.Modules;
using Scoutzo.BuildingBlocks.Persistence;
using Scoutzo.Modules.Releases.Contracts;
using Scoutzo.Modules.Releases.Endpoints;
using Scoutzo.Modules.Releases.Managers;
using Scoutzo.Modules.Releases.Repositories;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Scoutzo.Modules.Releases;

/// <summary>Theatrical and OTT release events per country; release calendars.</summary>
public sealed class ReleasesModule : IModule
{
    public string Name => "releases";

    public void RegisterServices(IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddModuleDbContext<ReleasesDbContext>(ReleasesDbContext.Schema);

        // Repositories: SQL Server when a database is configured, otherwise none (release dates are never invented).
        services.AddSingleton<EmptyReleasesRepository>();
        services.AddScoped<ReleasesRepository>();
        services.AddScoped<IReleasesRepository>(sp => ModuleDatabase.IsConfigured(sp.GetRequiredService<IConfiguration>())
            ? sp.GetRequiredService<ReleasesRepository>()
            : sp.GetRequiredService<EmptyReleasesRepository>());

        // Managers (the importer contract is the manager's import operation).
        services.AddScoped<ReleasesManager>();
        services.AddScoped<IReleaseImporter>(sp => sp.GetRequiredService<ReleasesManager>());
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapReleasesEndpoints();
    }

    public Task InitializeAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        ModuleDatabase.MigrateModuleDatabaseAsync<ReleasesDbContext>(services, cancellationToken);
}
