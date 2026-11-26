using Scoutzo.BuildingBlocks.Modules;
using Scoutzo.BuildingBlocks.Persistence;
using Scoutzo.BuildingBlocks.Settings;
using Scoutzo.Modules.Collections.Contracts;
using Scoutzo.Modules.Collections.Endpoints;
using Scoutzo.Modules.Collections.Managers;
using Scoutzo.Modules.Collections.Repositories;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Scoutzo.Modules.Collections;

/// <summary>Saved items in named collections (a default Watchlist plus user collections) for titles and experiences.</summary>
public sealed class CollectionsModule : IModule
{
    public string Name => "collections";

    public void RegisterServices(IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddModuleDbContext<CollectionsDbContext>(CollectionsDbContext.Schema);

        // Repositories
        services.AddScoped<ICollectionsRepository, CollectionsRepository>();

        // Managers (the saved-items contract is answered by the manager)
        services.AddSettings<Limits>(configuration, Limits.Section);
        services.AddScoped<CollectionsManager>();
        services.AddScoped<ISavedItemsQueries>(sp => sp.GetRequiredService<CollectionsManager>());
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapCollectionsEndpoints();
    }

    public Task InitializeAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        ModuleDatabase.MigrateModuleDatabaseAsync<CollectionsDbContext>(services, cancellationToken);
}
