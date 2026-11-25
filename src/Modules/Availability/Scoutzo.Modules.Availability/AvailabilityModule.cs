using Scoutzo.BuildingBlocks.Modules;
using Scoutzo.BuildingBlocks.Persistence;
using Scoutzo.Modules.Availability.Contracts;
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
        services.AddModuleDbContext<AvailabilityDbContext>(AvailabilityDbContext.Schema);

        // Repositories: SQL Server when a database is configured (offers with history); otherwise nothing is stored and
        // offers are shown live from the feed. There is no sample data: availability is never invented.
        services.AddSingleton<NoAvailabilityStore>();
        services.AddScoped<AvailabilityRepository>();
        services.AddScoped<IAvailabilityRepository>(sp => ModuleDatabase.IsConfigured(sp.GetRequiredService<IConfiguration>())
            ? sp.GetRequiredService<AvailabilityRepository>()
            : sp.GetRequiredService<NoAvailabilityStore>());

        // Managers
        services.AddScoped<AvailabilityManager>();
        services.AddScoped<IWatchOptions>(sp => sp.GetRequiredService<AvailabilityManager>());
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapAvailabilityEndpoints();
    }

    public Task InitializeAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        ModuleDatabase.MigrateModuleDatabaseAsync<AvailabilityDbContext>(services, cancellationToken);
}
